using System;
using System.Net;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MPAD;

sealed class DiscordVoice : IDisposable
{
    public const int AvatarSlots = 12;
    static int AvatarSize(int count) => count<=3?68:count==4?54:count==5?42:34;
    public sealed record Member(string Id, string Name, byte[]? Pixels);
    public sealed record Snapshot(byte State = 0, Member[]? Members = null, int Count = 0)
    {
        public string Description => State switch
        {
            1 => "Hors vocal", 2 => "Micro actif", 3 => "Micro coupé", 4 => "Son coupé",
            5 => "Accès Discord refusé", 6 => "Discord indisponible", _ => "Discord à configurer"
        };
    }

    readonly HttpClient http = new() { BaseAddress = new("https://discord.com/api/v10/"), Timeout = TimeSpan.FromSeconds(6) };
    DateTimeOffset retryAfter;
    readonly HttpClient cdn = new() { BaseAddress = new("https://cdn.discordapp.com/"), Timeout = TimeSpan.FromSeconds(5) };
    readonly Dictionary<string, (Task<Member?> Request, DateTimeOffset Started)> avatars = new();
    DiscordRoster? roster;
    public string Token { private get; set; } = "";

    public async Task<Snapshot> Read(string guild, string user, CancellationToken cancellation)
    {
        var token = Token;
        if (token.Length == 0 || !ulong.TryParse(guild,out var guildId) || guildId==0 ||
            !ulong.TryParse(user,out var userId) || userId==0) return new();
        if (roster == null || roster.Guild != guildId.ToString() || roster.Token != token)
        {
            roster?.Dispose();
            avatars.Clear();
            roster = new(token, guildId.ToString());
            roster.Start();
        }
        var session = roster;
        if (DateTimeOffset.UtcNow < retryAfter) return new(6);
        try
        {
            using var response = await Get($"guilds/{guildId}/voice-states/{userId}",token,cancellation);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) return new(5);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                retryAfter = response.Headers.RetryAfter?.Date ?? DateTimeOffset.UtcNow +
                    (response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(30));
                return new(6);
            }
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                using var error = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellation));
                return error.RootElement.TryGetProperty("code",out var code) &&
                    code.TryGetInt32(out var number) && number==10065 ? new(1) : new(5);
            }
            if (!response.IsSuccessStatusCode) return new(6);
            using var data = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellation));
            var voice = data.RootElement;
            if (!voice.TryGetProperty("channel_id",out var channel) ||
                channel.ValueKind != JsonValueKind.String || !ulong.TryParse(channel.GetString(),out var id))
                return new(1);
            byte state = IsTrue(voice,"self_deaf") || IsTrue(voice,"deaf") ? (byte)4 :
                IsTrue(voice,"self_mute") || IsTrue(voice,"mute") || IsTrue(voice,"suppress") ? (byte)3 : (byte)2;
            if (session != roster || cancellation.IsCancellationRequested) return new();
            var entries = session.InChannel(id.ToString(), userId.ToString());
            if (avatars.Count > 64) avatars.Clear();
            int size=AvatarSize(entries.Length);
            var occupants = entries.Take(AvatarSlots).Select(entry =>
            {
                string key = entry.Id + ":" + entry.Avatar + ":" + entry.Name + ":" + size;
                if (!avatars.TryGetValue(key, out var avatar) ||
                    (DateTimeOffset.UtcNow-avatar.Started>TimeSpan.FromMinutes(2) &&
                     avatar.Request.IsCompletedSuccessfully && avatar.Request.Result?.Pixels==null))
                    avatars[key] = avatar = (LoadAvatar(entry, size, token, cancellation), DateTimeOffset.UtcNow);
                return avatar.Request.IsCompletedSuccessfully && avatar.Request.Result is { } member
                    ? member : new(entry.Id, entry.Name, null);
            }).ToArray();
            return new(state, occupants, entries.Length);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException or FormatException or ArgumentException)
        {
            return new(6);
        }
    }

    async Task<Member?> LoadAvatar(DiscordRoster.Entry entry, int size, string token, CancellationToken ct)
    {
        string path = entry.Avatar, name = entry.Name;
        try
        {
            if (path.Length == 0)
            {
                using var userResponse = await Get($"users/{entry.Id}", token, ct);
                if (!userResponse.IsSuccessStatusCode) return null;
                using var data = JsonDocument.Parse(await userResponse.Content.ReadAsStringAsync(ct));
                name = DiscordRoster.Get(data.RootElement, "username");
                path = DiscordRoster.AvatarPath(data.RootElement, entry.Id);
            }
            byte[] image = await cdn.GetByteArrayAsync(path, ct);
            byte[] pixels = await Task.Run(() =>
            {
                using var stream = new MemoryStream(image);
                var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                var scaled = new TransformedBitmap(frame,
                    new ScaleTransform((double)size/frame.PixelWidth,(double)size/frame.PixelHeight));
                var source = new FormatConvertedBitmap(scaled, PixelFormats.Bgra32, null, 0);
                var rgba = new byte[source.PixelWidth * source.PixelHeight * 4];
                source.CopyPixels(rgba, source.PixelWidth * 4, 0);
                var tile = new byte[size*size*2];
                for (int y = 0; y < size; ++y)
                    for (int x = 0; x < size; ++x)
                    {
                        int i = ((y * source.PixelHeight / size) * source.PixelWidth +
                            x * source.PixelWidth / size) * 4;
                        int color = ((rgba[i+2] & 0xF8) << 8) | ((rgba[i+1] & 0xFC) << 3) | (rgba[i] >> 3);
                        int output = (y*size+x)*2;
                        tile[output]=(byte)color;
                        tile[output+1]=(byte)(color>>8);
                    }
                return tile;
            }, ct);
            return new(entry.Id, name, pixels);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException or IOException or ArgumentException or NotSupportedException or InvalidOperationException)
        {
            return new(entry.Id, name, null);
        }
    }

    public void StopRoster()
    {
        roster?.Dispose();
        roster = null;
        avatars.Clear();
    }

    async Task<HttpResponseMessage> Get(string path,string token,CancellationToken cancellation)
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,path);
        request.Headers.Authorization=new AuthenticationHeaderValue("Bot",token);
        return await http.SendAsync(request,cancellation);
    }

    static bool IsTrue(JsonElement voice,string key) =>
        voice.TryGetProperty(key,out var value) && value.ValueKind==JsonValueKind.True;
    public void Dispose() { StopRoster(); http.Dispose(); cdn.Dispose(); }
}
