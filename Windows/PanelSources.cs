using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace MPAD;

sealed record MapWorld(int Id,string Name,string Sector,double X,double Y,byte Kind,byte Progress,byte Owner=0,byte Threat=0,uint Players=uint.MaxValue);
sealed record WarCard(string Kind, string Title, string Detail, string Footer, byte Progress=255, string Objectives="");
sealed record MediaCard(string Title="", string Artist="", uint Position=0, uint Duration=0, byte Controls=0, bool Playing=false);

sealed class PanelSources : IDisposable
{
    readonly HttpClient http = new() { BaseAddress = new("https://api.helldivers2.dev/"), Timeout = TimeSpan.FromSeconds(8) };
    readonly Dictionary<string, JsonElement> cache = new();
    DateTimeOffset retryAfter, lastSuccess;
    GlobalSystemMediaTransportControlsSessionManager? manager;
    GlobalSystemMediaTransportControlsSession? media;
    string mediaTitle="", mediaArtist="";
    public (int Id, string Name)[] Planets { get; private set; } = [];
    public string Network { get; private set; } = "Données en attente";

    public PanelSources() {
        http.DefaultRequestHeaders.AcceptLanguage.ParseAdd("fr-FR");
        http.DefaultRequestHeaders.Add("X-Super-Client","MPAD");
        http.DefaultRequestHeaders.Add("X-Super-Contact","MPAD desktop");
    }

    public async Task RefreshWar(CancellationToken ct) {
        if (DateTimeOffset.UtcNow < retryAfter) return;
        bool fresh=true;
        foreach (var endpoint in new[]{"assignments","planets","campaigns","dispatches"}) {
            try {
                using var response=await http.GetAsync("api/v1/"+endpoint,ct);
                if (response.StatusCode==HttpStatusCode.TooManyRequests) {
                    var retry=response.Headers.RetryAfter;
                    var minimum=DateTimeOffset.UtcNow.AddMinutes(1);
                    var until=retry?.Date ?? DateTimeOffset.UtcNow+(retry?.Delta ?? TimeSpan.FromMinutes(2));
                    retryAfter=until>minimum?until:minimum; fresh=false; break;
                }
                response.EnsureSuccessStatusCode();
                await using var stream=await response.Content.ReadAsStreamAsync(ct);
                using var document=await JsonDocument.ParseAsync(stream,cancellationToken:ct);
                if (document.RootElement.ValueKind!=JsonValueKind.Array) { fresh=false; continue; }
                cache[endpoint]=document.RootElement.Clone();
            } catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException or System.IO.IOException) {
                ct.ThrowIfCancellationRequested(); fresh=false;
                if (ex is HttpRequestException { StatusCode: null } or TaskCanceledException) break;
            }
        }
        if(fresh) lastSuccess=DateTimeOffset.Now;
        Network=fresh ? "Données à jour" : lastSuccess==default
            ? "API indisponible" : $"Cache {lastSuccess:HH:mm}";
        Planets=Items("planets").Select(p=>(Id:(int)Number(p,"index",-1),Name:Str(p,"name")))
            .Where(p=>p.Id>=0 && p.Name.Length>0).OrderBy(p=>p.Name).ToArray();
    }

    public WarCard[] Cards(int favorite) {
        var cards=new List<WarCard>();
        foreach(var item in Items("assignments")) {
            if (DateTimeOffset.TryParse(Str(item,"expiration"),out var expiry) && expiry<=DateTimeOffset.UtcNow) continue;
            string title=Str(item,"title"), briefing=Str(item,"briefing"), description=Str(item,"description");
            bool generic=title.Length==0 || title.Equals("Major Order",StringComparison.OrdinalIgnoreCase) ||
                title.Equals("Ordre principal",StringComparison.OrdinalIgnoreCase);
            if(generic) title="Ordre principal";
            var tasks=Array(Prop(item,"tasks")).ToArray();
            var progress=Array(Prop(item,"progress")).ToArray();
            string deadline=expiry==default ? Network : $"Fin {expiry.LocalDateTime:dd/MM HH:mm}";
            if(Network!="Données à jour") deadline=Network;
            string detail=briefing.Length>0?briefing:description;
            if(tasks.Length==0) cards.Add(new("Ordre",title,detail,deadline));
            else {
                int pages=(tasks.Length+2)/3;
                for(int offset=0;offset<tasks.Length;offset+=3) {
                    var rows=tasks.Skip(offset).Take(3).Select((task,i)=>
                        Objective(task,offset+i<progress.Length?progress[offset+i]:default,offset+i+1));
                    string heading=pages>1?$"Ordre principal {offset/3+1}/{pages}":title;
                    cards.Add(new("Ordre",heading,detail,deadline,Objectives:string.Join("|", rows)));
                }
            }
        }
        var planet=Items("planets").FirstOrDefault(p=>Number(p,"index",-1)==favorite);
        if(planet.ValueKind!=JsonValueKind.Undefined) cards.Add(Planet("Planète",planet));
        foreach(var campaign in Items("campaigns").Take(4)) {
            var world=Prop(campaign,"planet");
            if(world.ValueKind==JsonValueKind.Object) cards.Add(Planet("Campagne",world));
        }
        var news=Items("dispatches").OrderByDescending(d=>Str(d,"published")).FirstOrDefault();
        if(news.ValueKind!=JsonValueKind.Undefined) cards.Add(new("Transmission","Haut Commandement",Str(news,"message"),Network));
        return cards.ToArray();
    }

    public MapWorld[] MapWorlds(int favorite) {
        var objectives=Items("assignments")
            .Where(item=>!DateTimeOffset.TryParse(Str(item,"expiration"),out var expiry) || expiry>DateTimeOffset.UtcNow)
            .SelectMany(item=>Array(Prop(item,"tasks")))
            .Where(task=>Number(task,"type") is 11 or 12 or 13)
            .Select(task=>TaskValue(task,12)).Where(id=>id>=0).ToHashSet();
        var campaigns=Items("campaigns").Select(item=>Number(Prop(item,"planet"),"index",-1))
            .Where(id=>id>=0).ToHashSet();
        var worlds=new List<MapWorld>();
        foreach(var planet in Items("planets")) {
            int id=(int)Number(planet,"index",-1);
            string name=Str(planet,"name");
            var position=Prop(planet,"position");
            var x=Prop(position,"x");var y=Prop(position,"y");
            if(id is <0 or >=4096 || name.Length==0 || x.ValueKind!=JsonValueKind.Number ||
                y.ValueKind!=JsonValueKind.Number || !x.TryGetDouble(out double px) || !y.TryGetDouble(out double py) ||
                !double.IsFinite(px) || !double.IsFinite(py)) continue;
            byte kind=objectives.Contains(id)?(byte)1:campaigns.Contains(id)?(byte)2:(byte)0;
            byte owner=Faction(Str(planet,"currentOwner"));
            var invasion=Prop(planet,"event");
            byte threat=Faction(Str(invasion,"faction"));
            if(threat==0) threat=Faction(Str(invasion,"race"));
            long players=Number(Prop(planet,"statistics"),"playerCount",-1);
            worlds.Add(new(id,name,Str(planet,"sector"),px,py,kind,Planet("",planet).Progress,owner,threat,
                players is >=0 and <uint.MaxValue?(uint)players:uint.MaxValue));
        }
        return worlds.OrderBy(p=>p.Kind==1?0:p.Kind==2?1:p.Id==favorite?2:3)
            .ThenBy(p=>p.Sector,StringComparer.Ordinal).ThenBy(p=>p.Name,StringComparer.Ordinal).ToArray();
    }

    static byte Faction(string value) => value.Trim().ToLowerInvariant() switch {
        "human" or "humans" or "super earth" => 1,
        "terminid" or "terminids" => 2,
        "automaton" or "automatons" or "cyborg" or "cyborgs" => 3,
        "illuminate" or "illuminates" => 4,
        _ => 0
    };

    static long TaskValue(JsonElement task,int code) {
        var types=Array(Prop(task,"valueTypes")).ToArray();
        var values=Array(Prop(task,"values")).ToArray();
        for(int i=0;i<Math.Min(types.Length,values.Length);i++)
            if(types[i].ValueKind==JsonValueKind.Number && types[i].TryGetInt32(out int type) && type==code &&
                values[i].ValueKind==JsonValueKind.Number && values[i].TryGetInt64(out long value))
                return value;
        return -1;
    }

    string Objective(JsonElement task,JsonElement progress,int ordinal) {
        long target=Number(task,"target",TaskValue(task,3));
        long planet=TaskValue(task,12);
        string world=planet<0?"":Planets.FirstOrDefault(p=>p.Id==planet).Name??"";
        long done=progress.ValueKind==JsonValueKind.Number && progress.TryGetInt64(out var n)?n:-1;
        long type=Number(task,"type",-1);
        string objective=type switch {
            11 when world.Length>0 => $"Libérer {world}",
            12 when world.Length>0 => $"Défendre {world}",
            12 when target>0 => target==1?"Défendre 1 planète":$"Défendre {target} planètes",
            13 when world.Length>0 => $"Tenir {world}",
            3 when TaskValue(task,1)==2 => "Éliminer des Terminides",
            3 => "Éliminer des ennemis",
            _ => $"Objectif {ordinal} suivi"
        };
        string label=Str(task,"title");
        if(label.Length>0) objective=label.Replace('|',' ').Trim();
        if (target>0 && done>=0) {
            static string Short(long count) => count>=1_000_000_000?$"{count/1_000_000_000d:0.#}Md":
                count>=1_000_000?$"{count/1_000_000d:0.#}M":count>=10_000?$"{count/1_000d:0.#}k":count.ToString();
            objective+=$" {Short(done)}/{Short(target)}";
        }
        return objective.Length>31?objective[..28]+"...":objective;
    }

    WarCard Planet(string kind,JsonElement planet) {
        var stats=Prop(planet,"statistics");
        var defence=Prop(planet,"event");
        var target=defence.ValueKind==JsonValueKind.Object ? defence : planet;
        long total=Number(target,"maxHealth"), health=Number(target,"health",-1);
        byte progress=total>0 && health>=0 && (target.ValueKind==JsonValueKind.Object &&
            (defence.ValueKind==JsonValueKind.Object || !Str(planet,"currentOwner").Equals("Humans",StringComparison.OrdinalIgnoreCase)))
            ? (byte)Math.Clamp(Math.Round(100.0*(1.0-(double)health/total)),0,100) : (byte)255;
        long players=Number(stats,"playerCount",-1);
        string info=players>=0?$"{players:N0} joueurs":Str(planet,"sector");
        return new(kind,Str(planet,"name"),info,Network,progress);
    }

    public async Task<MediaCard> ReadMedia(bool spotify) {
        try {
            manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var selected=(spotify?manager.GetSessions().FirstOrDefault(s=>s.SourceAppUserModelId.Contains("Spotify",StringComparison.OrdinalIgnoreCase)):null)
                ?? manager.GetCurrentSession();
            if (selected==null) { media=null; return new(); }
            var track=await selected.TryGetMediaPropertiesAsync();
            media=selected; mediaTitle=track.Title;mediaArtist=track.Artist;
            var playback=selected.GetPlaybackInfo();
            var timeline=selected.GetTimelineProperties();
            var controls=playback.Controls;
            bool playing=playback.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            double duration=(timeline.EndTime-timeline.StartTime).TotalSeconds;
            double position=(timeline.Position-timeline.StartTime).TotalSeconds;
            if(playing && timeline.LastUpdatedTime!=default)
                position+=Math.Max(0,(DateTimeOffset.UtcNow-timeline.LastUpdatedTime).TotalSeconds)*(playback.PlaybackRate??1);
            uint end=Seconds(duration);
            return new(mediaTitle,mediaArtist,Math.Min(Seconds(position),end),end,
                (byte)((controls.IsPreviousEnabled?1:0)|(controls.IsPlayPauseToggleEnabled?2:0)|
                    (controls.IsNextEnabled?4:0)|(controls.IsPlaybackPositionEnabled&&end>0?8:0)),playing);
        } catch { media=null; return new(); }
    }

    public async Task<bool> MediaAction(byte action,ushort argument) {
        var selected=media;
        if(selected==null) return false;
        try {
            var c=selected.GetPlaybackInfo().Controls;
            var timeline=selected.GetTimelineProperties();
            return action switch {
                1 when c.IsPreviousEnabled => await selected.TrySkipPreviousAsync(),
                2 when c.IsPlayPauseToggleEnabled => await selected.TryTogglePlayPauseAsync(),
                3 when c.IsNextEnabled => await selected.TrySkipNextAsync(),
                4 when c.IsPlaybackPositionEnabled && argument<=1000 && timeline.EndTime>timeline.StartTime =>
                    await selected.TryChangePlaybackPositionAsync(timeline.StartTime.Ticks+(long)((timeline.EndTime-timeline.StartTime).Ticks*(argument/1000.0))),
                _ => false
            };
        } catch { return false; }
    }

    IEnumerable<JsonElement> Items(string key)=>cache.TryGetValue(key,out var value)?Array(value):[];
    static IEnumerable<JsonElement> Array(JsonElement value)=>value.ValueKind==JsonValueKind.Array?value.EnumerateArray():[];
    static JsonElement Prop(JsonElement value,string key)=>value.ValueKind==JsonValueKind.Object&&value.TryGetProperty(key,out var p)?p:default;
    static string Str(JsonElement value,string key) {
        var field=Prop(value,key);
        if (field.ValueKind==JsonValueKind.Object) {
            var french=Prop(field,"fr-FR");
            field=french.ValueKind==JsonValueKind.String?french:Prop(field,"en-US");
        }
        return field.ValueKind==JsonValueKind.String?field.GetString()??"":"";
    }
    static long Number(JsonElement value,string key,long fallback=0)=>Prop(value,key) is {ValueKind:JsonValueKind.Number} p&&p.TryGetInt64(out long n)?n:fallback;
    static uint Seconds(double seconds)=>double.IsFinite(seconds)?(uint)Math.Clamp(seconds,0,uint.MaxValue):0;
    public void Dispose()=>http.Dispose();
}
