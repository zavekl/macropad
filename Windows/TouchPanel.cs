using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MPAD;

sealed class TouchPanel : IDisposable
{
    sealed record Preferences(bool War=true,bool Music=true,bool Discord=true,bool Spotify=true,
        bool HideIdle=true,int Mode=0,int Favorite=-1,int Rotation=0,int Transform=0,
        ushort XMin=0,ushort XMax=319,ushort YMin=0,ushort YMax=479,bool Progress=true,bool Footer=true,
        string DiscordGuild="",string DiscordUser="",string MicrophoneId="");
    static readonly string Pathname=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MPAD","touch-panel.json");
    readonly Ble ble;
    readonly ArgbLighting lighting;
    readonly Action openSettings;
    readonly Func<bool> macrosEnabled;
    readonly PanelSources sources=new();
    readonly DiscordVoice discord=new();
    readonly DailyQuote quotes=new();
    DailyQuote.Entry? sentQuote;
    ushort quoteTransfer;
    bool updatingQuote;
    readonly HelldiverLoadout helldiver=new();
    bool helldiverMode, sendingHelldiver, sendingStratagem;
    uint helldiverGeneration;
    ushort helldiverTransfer;
    int mapPage;
    MapWorld[] mapWorlds=[];
    GalacticMap? galaxy;
    byte[]? sentGalaxy;
    bool sendingGalaxy, populationMap;
    ushort galaxyTransfer;
    string mapSector="";
    byte[]? sentHelldiver;
    DiscordVoice.Snapshot voice=new();
    string? sentRoster;
    DateTimeOffset nextDiscord, sentVoiceAt, lastMute;
    byte rosterGeneration, sentDiscordState;
    bool sentMicAvailable;
    bool? micMuted;
    bool InDiscordVoice => voice.State is >=2 and <=4;
    readonly byte[]?[] sentAvatars=new byte[DiscordVoice.AvatarSlots][];
    string briefingText="";
    ushort briefingId, sentBriefing;
    bool sendingBriefing;
    string fullMediaTitle="";
    byte[] mediaTitleBytes=[];
    ushort mediaTitleId,sentMediaTitle;
    bool sendingMediaTitle;
    bool readingDiscord, sendingDiscord;
    int discordVersion;
    readonly CancellationTokenSource stop=new();
    readonly DispatcherTimer timer=new() { Interval=TimeSpan.FromSeconds(1) };
    Task? warRefresh;
    Preferences prefs=Load();
    MediaCard media=new();
    WarCard displayCard=new("","Données en attente","","");
    byte[]? sent;
    DateTimeOffset sentAt, nextWar;
    bool updating, sending, connected, command, refreshingWar;
    int cardIndex, calibration=-1, connectionVersion;
    readonly (ushort X,ushort Y)[] corners=new (ushort,ushort)[4];
    TextBlock? preview, status;

    public TouchPanel(Window owner, Ble ble,Action openSettings,Func<bool> macrosEnabled) {
        this.openSettings=openSettings;this.ble=ble;this.macrosEnabled=macrosEnabled;
        lighting=new(ble);
        timer.Tick+=async (_,_)=>await Update();
        ble.Touch+=(type,x,y)=>owner.Dispatcher.BeginInvoke(new Action(async ()=>await Receive(type,x,y)));
        timer.Start();
    }

    public void Connection(bool value) {
        if(value==connected) return;
        lighting.Connection(value);
        ++connectionVersion;connected=value;sent=null;sentRoster=null;sentBriefing=0;sentMediaTitle=0;sentQuote=null;
        if(!value) {calibration=-1;helldiverMode=false;sentGalaxy=null;InvalidateHelldiver();}
    }

    async Task Update() {
        if (updating || stop.IsCancellationRequested) return;
        updating=true;
        try {
            if(prefs.Discord && !readingDiscord && DateTimeOffset.UtcNow>=nextDiscord) {
                nextDiscord=DateTimeOffset.UtcNow.AddSeconds(5);
                _=RefreshDiscord();
            }
            if((prefs.War || helldiverMode) && DateTimeOffset.UtcNow>=nextWar) {
                nextWar=DateTimeOffset.UtcNow.AddSeconds(60);
                _=RefreshWar();
            }
            media=prefs.Music ? await sources.ReadMedia(prefs.Spotify) : new();
            await Sync();
            _=SyncDiscord();
            _=SyncBriefing();
            _=SyncMediaTitle();
            _=SyncQuote();
            _=SyncHelldiver();
            _=SyncGalaxy();
        } finally { updating=false; }
    }

    async Task RefreshDiscord() {
        readingDiscord=true;
        int version=discordVersion;
        try {
            var state=await discord.Read(prefs.DiscordGuild,prefs.DiscordUser,stop.Token);
            if (version==discordVersion && prefs.Discord && !stop.IsCancellationRequested) {
                voice=state;
                RefreshPreview();
            }
        } finally { readingDiscord=false; }
    }

    async Task SyncDiscord() {
        if (!prefs.Discord || !connected || !ble.PanelAvailable) return;
        var currentMute=InDiscordVoice ? AudioOutputs.MicrophoneMute(prefs.MicrophoneId) : null;
        if(micMuted!=currentMute) {micMuted=currentMute;RefreshPreview();}
        if(sendingDiscord) return;
        var state=voice;
        var members=state.Members ?? [];
        bool available=currentMute.HasValue;
        byte iconState=currentMute switch { true=>3,false=>2,_=>state.State };
        var key=$"{state.Count}:"+string.Join("|",members.Select(m=>$"{m.Id}:{m.Name}"));
        int version=connectionVersion, settingsVersion=discordVersion;
        bool Current()=>connected && version==connectionVersion && settingsVersion==discordVersion;
        sendingDiscord=true;
        try {
            bool sameRoster=key==sentRoster;
            if(!sameRoster || sentDiscordState!=iconState || sentMicAvailable!=available ||
                DateTimeOffset.UtcNow-sentVoiceAt>=TimeSpan.FromSeconds(15)) {
                if(!sameRoster) ++rosterGeneration;
                var packet=new byte[20];
                packet[0]=0xD6;packet[1]=4;packet[2]=iconState;
                packet[3]=rosterGeneration;
                int count=Math.Min(ushort.MaxValue,state.Count);
                packet[4]=(byte)count;packet[18]=(byte)(count>>8);
                packet[5]=available?(byte)1:(byte)0;
                for(int i=0;i<members.Length;++i)
                    Copy(packet,6+i,1,members[i].Name.ToUpperInvariant());
                if(!await ble.SendDiscord(packet) || !Current()) return;
                if(!sameRoster) Array.Clear(sentAvatars);
                sentRoster=key;sentDiscordState=iconState;sentMicAvailable=available;
                sentVoiceAt=DateTimeOffset.UtcNow;
            }
            for(int slot=0;slot<members.Length;++slot) {
                var pixels=members[slot].Pixels;
                if(pixels==null || pixels==sentAvatars[slot]) continue;
                if(!await ble.SendPanelData(0xD8,rosterGeneration,(byte)slot,pixels,Current) || !Current()) break;
                sentAvatars[slot]=pixels;
                if(voice!=state || micMuted!=currentMute) break;
            }
        }
        finally { sendingDiscord=false; }
    }

    async Task SyncQuote() {
        if(!connected || !ble.PanelAvailable || updatingQuote) return;
        updatingQuote=true;
        try {
            await quotes.Refresh(stop.Token);
            var quote=quotes.Current;
            if(!connected || stop.IsCancellationRequested || quote==null || quote==sentQuote) return;
            var buffer=new byte[512];
            int length=Copy(buffer,0,440,quote.Text.Replace('’','\'').Replace('“','"').Replace('”','"'));
            if(length==440) "..."u8.CopyTo(buffer.AsSpan(length-3));
            buffer[length++]=(byte)'\n';
            length+=Copy(buffer,length,buffer.Length-length,quote.Author);
            int version=connectionVersion;
            bool Current()=>connected && !stop.IsCancellationRequested && version==connectionVersion;
            if(++quoteTransfer==0) ++quoteTransfer;
            if(await ble.SendPanelData(0xE0,quoteTransfer,0,buffer[..length],Current) && Current()) {
                sentQuote=quote;
                RefreshPreview();
            }
        } finally {updatingQuote=false;}
    }

    async Task SyncMediaTitle() {
        if(!connected || sendingMediaTitle || mediaTitleBytes.Length==0 || sentMediaTitle==mediaTitleId) return;
        int version=connectionVersion;
        ushort id=mediaTitleId;
        bool Current()=>connected && version==connectionVersion && id==mediaTitleId;
        sendingMediaTitle=true;
        try {
            if(await ble.SendPanelData(0xDD,id,0,mediaTitleBytes,Current) && Current()) sentMediaTitle=id;
        } finally {sendingMediaTitle=false;}
    }

    async Task SyncBriefing() {
        if(!connected || sendingBriefing || briefingText.Length==0 || sentBriefing==briefingId) return;
        ushort id=briefingId;
        int version=connectionVersion;
        bool Current()=>connected && version==connectionVersion && id==briefingId;
        byte[] buffer=new byte[2047];
        int length=Copy(buffer,0,buffer.Length,briefingText);
        if(briefingText.Length>buffer.Length && length==buffer.Length)
            "..."u8.CopyTo(buffer.AsSpan(length-3));
        if(length==0) return;
        sendingBriefing=true;
        try {
            if(await ble.SendPanelData(0xD9,id,0,buffer[..length],Current) && Current()) sentBriefing=id;
        } finally { sendingBriefing=false; }
    }

    Task RefreshWar() => warRefresh is { IsCompleted: false } ? warRefresh : warRefresh=FetchWar();

    async Task FetchWar() {
        if(refreshingWar) return;
        refreshingWar=true;
        try {
            await sources.RefreshWar(stop.Token);
            RefreshGalaxy();
            InvalidateHelldiver();
            await Sync();
            _=SyncHelldiver();
            _=SyncGalaxy();
        }
        catch(OperationCanceledException) { }
        finally { refreshingWar=false; }
    }

    WarCard SelectCard() {
        var cards=sources.Cards(prefs.Favorite);
        if(prefs.Mode!=0) {
            string kind=new[]{"","Ordre","Planète","Campagne","Transmission"}[Math.Clamp(prefs.Mode,0,4)];
            cards=cards.Where(c=>c.Kind==kind).ToArray();
        }
        if(cards.Length==0) return new("","Aucune carte disponible","Aucun ordre ou flux disponible",sources.Network);
        return cards[((cardIndex%cards.Length)+cards.Length)%cards.Length];
    }

    async Task Sync() {
        if (stop.IsCancellationRequested) return;
        displayCard=SelectCard();
        string title=prefs.Music ? media.Title.Trim() : "";
        if(title!=fullMediaTitle) {
            fullMediaTitle=title;
            if(++mediaTitleId==0) ++mediaTitleId;
            sentMediaTitle=0;
            byte[] buffer=new byte[255];
            int length=Copy(buffer,0,buffer.Length,title);
            if(title.Length>buffer.Length && length==buffer.Length) "..."u8.CopyTo(buffer.AsSpan(length-3));
            mediaTitleBytes=length>32?buffer[..length]:[];
        }
        string text=prefs.War?displayCard.Detail.Trim():"";
        if(text!=briefingText) {
            briefingText=text;
            if(++briefingId==0) ++briefingId;
            sentBriefing=0;
        }
        RefreshPreview();
        if (!connected || !ble.PanelAvailable || sending) return;
        var payload=Encode();
        var prior=sent;
        var now=DateTimeOffset.UtcNow;
        var elapsed=Math.Max(0,(now-sentAt).TotalSeconds);
        if(prior!=null && payload.AsSpan(0,12).SequenceEqual(prior.AsSpan(0,12)) &&
            payload.AsSpan(16).SequenceEqual(prior.AsSpan(16)) &&
            elapsed<15) {
            // Le M'PAD avance deja la barre localement. Un instantane complet
            // ne sert qu'a corriger un saut, une derive ou un changement d'etat.
            double expected=BinaryPrimitives.ReadUInt32LittleEndian(prior.AsSpan(12));
            if(media.Playing) expected=Math.Min(media.Duration,expected+elapsed);
            if(Math.Abs(media.Position-expected)<2) return;
        }
        sending=true;
        int version=connectionVersion;
        try {
            if(await ble.SendPanel(payload) && version==connectionVersion) {sent=payload;sentAt=now;}
        } finally {sending=false;}
        RefreshPreview();
    }

    byte[] Encode() {
        byte[] bytes=new byte[294];
        bool hasTrack=media.Title.Length>0;
        bytes[0]=(byte)((prefs.War?1:0)|(prefs.Music&&(hasTrack||!prefs.HideIdle)?2:0)|
            (prefs.Discord?4:0)|(hasTrack?8:0)|(media.Playing?16:0)|(calibration>=0?32:0));
        bytes[1]=media.Controls;bytes[2]=(byte)prefs.Transform;bytes[3]=(byte)prefs.Rotation;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(4),prefs.XMin);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(6),prefs.XMax);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8),prefs.YMin);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(10),prefs.YMax);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12),media.Position);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16),media.Duration);
        bytes[20]=prefs.Progress?displayCard.Progress:(byte)255;
        Copy(bytes,21,32,hasTrack?fullMediaTitle:"Aucune session média");
        Copy(bytes,54,28,media.Artist);
        Copy(bytes,83,32,displayCard.Title);
        Copy(bytes,116,48,displayCard.Detail);
        Copy(bytes,165,28,prefs.Footer?displayCard.Footer:"");
        Copy(bytes,194,95,displayCard.Objectives);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(290),briefingText.Length==0?(ushort)0:briefingId);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(292),mediaTitleBytes.Length==0?(ushort)0:mediaTitleId);
        return bytes;
    }

    static int Copy(byte[] bytes,int offset,int width,string value) {
        int written=0;
        foreach(char c in value.Normalize(NormalizationForm.FormD)) {
            if(CharUnicodeInfo.GetUnicodeCategory(c)==UnicodeCategory.NonSpacingMark) continue;
            if(written==width) break;
            bytes[offset+written++]=(byte)(c is >= ' ' and <= '~'?c:char.IsWhiteSpace(c)?' ':'?');
        }
        return written;
    }

    void InvalidateHelldiver() { ++helldiverGeneration; sentHelldiver=null; }

    void RefreshGalaxy() {
        mapWorlds=sources.MapWorlds(prefs.Favorite);
        galaxy=new GalacticMap(mapWorlds,(p,o,w,n)=>Copy(p,o,w,n));
    }

    async Task SyncGalaxy() {
        if(!connected || !helldiverMode || sendingGalaxy || galaxy is not { } current) return;
        byte[] packet=populationMap?current.Packet:current.Packet[..GalacticMap.BasePacketSize];
        if(sentGalaxy!=null && packet.AsSpan().SequenceEqual(sentGalaxy)) return;
        int version=connectionVersion;
        bool Current()=>connected && helldiverMode && version==connectionVersion && current==galaxy;
        sendingGalaxy=true;
        try {
            if(await ble.SendPanelData(0xDC,++galaxyTransfer,0,packet,Current) && Current())
                sentGalaxy=packet;
        } finally {sendingGalaxy=false;}
    }

    async Task SyncHelldiver() {
        if(!connected || !helldiverMode || sendingHelldiver || sentHelldiver!=null) return;
        int index=galaxy==null?-1:Array.FindIndex(galaxy.Sectors,name=>name.Equals(mapSector,StringComparison.OrdinalIgnoreCase));
        var worlds=index<0?mapWorlds:mapWorlds.Where(p=>p.Sector.Equals(mapSector,StringComparison.OrdinalIgnoreCase)).ToArray();
        var selected=mapWorlds.FirstOrDefault(p=>p.Id==helldiver.Planet);
        int selectedSector=galaxy==null || selected==null?-1:
            Array.FindIndex(galaxy.Sectors,name=>name.Equals(selected.Sector,StringComparison.OrdinalIgnoreCase));
        byte[] bytes=helldiver.Encode(worlds,ref mapPage,(p,o,w,n)=>Copy(p,o,w,n),index<0?byte.MaxValue:(byte)index,
            selected,selectedSector<0?byte.MaxValue:(byte)selectedSector);
        if(!populationMap) bytes=bytes[..330];
        uint generation=helldiverGeneration;
        bool Current()=>connected && helldiverMode && generation==helldiverGeneration;
        sendingHelldiver=true;
        try {
            if(await ble.SendPanelData(0xDA,++helldiverTransfer,populationMap?(byte)5:(byte)4,bytes,Current) && Current()) sentHelldiver=bytes;
        } finally {sendingHelldiver=false;}
    }

    async Task PlayStratagem(int index,int planet) {
        if(!helldiverMode || sendingStratagem || index is <0 or >6 ||
            (index==6 && helldiver.Planet!=planet)) return;
        int version=connectionVersion;
        bool Current()=>connected && helldiverMode && connectionVersion==version && macrosEnabled();
        var slot=helldiver.Get(index);
        sendingStratagem=true;
        try {
            bool accepted=false;
            try { accepted=await Actions.SendStratagem(slot.Code,slot.Length,Current); }
            catch(Exception ex) when(ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            if(connected && helldiverMode && connectionVersion==version) await ble.ConfirmTouch(accepted);
        } finally {sendingStratagem=false;}
    }

    async Task ReceiveHelldiver(byte type,ushort x,ushort y) {
        if(type==10) {
            helldiverMode=x==1;
            populationMap=helldiverMode && y==1;
            RefreshPreview();
            mapPage=0;mapSector="";sentGalaxy=null;
            InvalidateHelldiver();
            if(helldiverMode) {
                helldiver.BeginMission();
                RefreshGalaxy();
                _=SyncGalaxy();
                if(DateTimeOffset.UtcNow>=nextWar) {
                    nextWar=DateTimeOffset.UtcNow.AddSeconds(60);
                    _=RefreshWar();
                }
                await SyncHelldiver();
            }
            return;
        }
        if(!helldiverMode) return;
        if(type is 80 or 81 or 82) {
            if(galaxy==null || x>=galaxy.Sectors.Length) return;
            mapSector=galaxy.Sectors[x];mapPage=0;
            if(type is 81 or 82) {
                var planets=mapWorlds.Where(p=>p.Sector.Equals(mapSector,StringComparison.OrdinalIgnoreCase)).ToArray();
                int target=type==81?helldiver.Planet:y;
                int selectedIndex=Array.FindIndex(planets,p=>p.Id==target);
                if(selectedIndex>=0) mapPage=selectedIndex/8;
            }
            InvalidateHelldiver();
            await SyncHelldiver();
            return;
        }
        if(type==12) {
            await PlayStratagem(x,y==ushort.MaxValue?-1:y);
            return;
        }
        bool success=false;
        try {
            if(type==11 && mapWorlds.FirstOrDefault(p=>p.Id==x) is { } planet) {
                helldiver.Select(planet);
                success=true;
            } else if(type==13) {
                mapPage+=x==0?-1:1;
                InvalidateHelldiver();
                await SyncHelldiver();
                return;
            } else if(type is >=20 and <=25) success=helldiver.Set(type-20,x,y>>12,y&4095);
            else if(type is >=30 and <=36) {
                var item=HelldiverCatalog.Get(x);
                success=item.Length>0 && helldiver.Set(type-30,item.Code,item.Length,y,x);
            } else if(type is >=40 and <=63 && y>>12==9) {
                int offset=type-40;
                success=helldiver.Set(offset%6,(uint)x|((uint)(offset/6)<<16),9,y&4095);
            } else if(type is >=64 and <=70) success=helldiver.Set(type-64,0,0,y);
        } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { }
        if(!connected || !helldiverMode) return;
        if(success) { InvalidateHelldiver(); await SyncHelldiver(); }
        await ble.ConfirmTouch(success);
    }

    async Task Receive(byte type,ushort x,ushort y) {
        if(!connected) return;
        if(type is >=10 and <=13 or >=20 and <=25 or >=30 and <=36 or >=40 and <=70 or 80 or 81 or 82) {await ReceiveHelldiver(type,x,y);return;}
        if(type==9 && calibration>=0) {
            corners[calibration++]=(x,y);
            if(calibration==4) {
                var (tl,tr,br,bl)=(corners[0],corners[1],corners[2],corners[3]);
                bool swap=Math.Abs(tr.Y-tl.Y)>Math.Abs(tr.X-tl.X);
                int X((ushort X,ushort Y) p)=>swap?p.Y:p.X;
                int Y((ushort X,ushort Y) p)=>swap?p.X:p.Y;
                int left=(X(tl)+X(bl))/2,right=(X(tr)+X(br))/2;
                int top=(Y(tl)+Y(tr))/2,bottom=(Y(bl)+Y(br))/2;
                calibration=-1;
                if(Math.Abs(right-left)>=80 && Math.Abs(bottom-top)>=100) {
                    prefs=prefs with {Transform=(swap?1:0)|(left>right?2:0)|(top>bottom?4:0),
                        XMin=(ushort)Math.Min(left,right),XMax=(ushort)Math.Max(left,right),
                        YMin=(ushort)Math.Min(top,bottom),YMax=(ushort)Math.Max(top,bottom)};
                    Save();
                    if(status!=null) status.Text="Calibration enregistrée";
                } else if(status!=null) status.Text="Coins trop rapprochés. Recommence la calibration.";
            }
            await Sync();return;
        }
        if(type==5) {cardIndex+=x==0?-1:1;await Sync();return;}
        if(type==6) {openSettings();return;}
        if(type==7) {
            if(!prefs.Discord || !InDiscordVoice ||
                DateTimeOffset.UtcNow-lastMute<TimeSpan.FromMilliseconds(300)) return;
            lastMute=DateTimeOffset.UtcNow;
            micMuted=AudioOutputs.MicrophoneMute(prefs.MicrophoneId,toggle:true);
            RefreshPreview();
            if(!micMuted.HasValue) await ble.ConfirmTouch(false);
            await SyncDiscord();
            return;
        }
        if(type is <1 or >4 || command) return;
        command=true;
        int version=connectionVersion;
        try {
            bool accepted=await sources.MediaAction(type,x);
            if(version!=connectionVersion) return;
            await ble.ConfirmTouch(accepted);
            media=await sources.ReadMedia(prefs.Spotify);
            await Sync();
        } finally {command=false;}
    }

    public IReadOnlyList<(string Title,UIElement View)> BuildSettings() {
        var tactile=new StackPanel();
        var war=new StackPanel();
        var music=new StackPanel();
        var community=new StackPanel();
        var options=war;
        void Check(string title,bool initial,Action<bool> apply) {
            var check=new CheckBox {Content=title,IsChecked=initial,Foreground=Brushes.White,Margin=new Thickness(0,4,0,6)};
            check.Checked+=(_,_)=>{apply(true);Changed();};check.Unchecked+=(_,_)=>{apply(false);Changed();};
            options.Children.Add(check);
        }
        void Selector(string title,string[] items,int selected,Action<int> apply) {
            options.Children.Add(Studio.Label(title,13,Brushes.White));
            var box=new ComboBox {ItemsSource=items,SelectedIndex=selected,Margin=new Thickness(0,4,0,8)};
            box.SelectionChanged+=(_,_)=>{if(box.SelectedIndex>=0){apply(box.SelectedIndex);Changed();}};
            options.Children.Add(box);
        }
        Check("Rapport dans le mode Helldiver",prefs.War,v=>prefs=prefs with {War=v});
        Selector("Mode de carte",["Automatique","Ordre principal","Planète favorite","Campagne","Transmission"],prefs.Mode,i=>prefs=prefs with {Mode=i});
        var planets=sources.Planets;
        var planetMenu=new ComboBox {Margin=new Thickness(0,4,0,8)};
        void FillPlanets() {
            planets=sources.Planets;
            planetMenu.ItemsSource=new[]{"Aucune planète favorite"}.Concat(planets.Select(p=>p.Name)).ToArray();
            planetMenu.SelectedIndex=Array.FindIndex(planets,p=>p.Id==prefs.Favorite)+1;
        }
        FillPlanets();
        planetMenu.SelectionChanged+=(_,_)=>{
            if(planetMenu.SelectedIndex<0) return;
            prefs=prefs with {Favorite=planetMenu.SelectedIndex==0?-1:planets[planetMenu.SelectedIndex-1].Id};Changed();
        };
        options.Children.Add(planetMenu);
        options.Children.Add(Studio.Button("Charger la liste des planètes",async ()=>{await RefreshWar();FillPlanets();}));
        Selector("Rotation des cartes",["Désactivée","15 secondes","30 secondes"],prefs.Rotation/15,i=>prefs=prefs with {Rotation=i*15});
        Check("Afficher la progression Helldivers",prefs.Progress,v=>prefs=prefs with {Progress=v});
        Check("Afficher l’échéance ou la fraîcheur",prefs.Footer,v=>prefs=prefs with {Footer=v});
        options=music;
        Check("Musique Windows",prefs.Music,v=>prefs=prefs with {Music=v});
        Check("Privilégier Spotify",prefs.Spotify,v=>prefs=prefs with {Spotify=v});
        Check("Masquer la musique au repos",prefs.HideIdle,v=>prefs=prefs with {HideIdle=v});
        options=community;
        var showDiscord=new CheckBox { Content="Afficher Discord",IsChecked=prefs.Discord,Foreground=Studio.Text,Margin=new Thickness(0,4,0,10) };
        options.Children.Add(showDiscord);
        void ToggleDiscord(bool v) {
            prefs=prefs with {Discord=v};
            ++discordVersion;
            sentRoster=null;voice=new();nextDiscord=default;
            if(!v) discord.StopRoster();
            Changed();
        }
        showDiscord.Checked+=(_,_)=>ToggleDiscord(true);
        showDiscord.Unchecked+=(_,_)=>ToggleDiscord(false);
        options.Children.Add(Studio.Label("ID du serveur Discord",12,Brushes.LightGray));
        var guild=new TextBox {Text=prefs.DiscordGuild,MaxLength=20};
        options.Children.Add(guild);
        options.Children.Add(Studio.Label("Ton ID utilisateur Discord",12,Brushes.LightGray));
        var discordUser=new TextBox {Text=prefs.DiscordUser,MaxLength=20};
        options.Children.Add(discordUser);
        options.Children.Add(Studio.Label("Jeton du bot (session Windows uniquement)",12,Brushes.LightGray));
        var token=new PasswordBox {MaxLength=256};
        options.Children.Add(token);
        options.Children.Add(Studio.Label("Microphone Windows",13,Studio.Text));
        var inputMenu=new ComboBox {DisplayMemberPath="Name",SelectedValuePath="Id",Margin=new Thickness(0,5,0,8)};
        bool refreshingInputs=false;
        void RefreshInputs() {
            refreshingInputs=true;
            var choices=AudioOutputs.ListInputs().Prepend(new AudioOutputs.Input("","Micro de communication Windows (par défaut)")).ToList();
            if(prefs.MicrophoneId.Length>0 && !choices.Any(input=>input.Id==prefs.MicrophoneId))
                choices.Add(new(prefs.MicrophoneId,"Micro sélectionné (débranché)"));
            inputMenu.ItemsSource=choices;
            inputMenu.SelectedValue=prefs.MicrophoneId;
            refreshingInputs=false;
        }
        RefreshInputs();
        inputMenu.SelectionChanged+=(_,_)=>{
            if(refreshingInputs || inputMenu.SelectedValue is not string id) return;
            prefs=prefs with {MicrophoneId=id};
            Save();
            _=SyncDiscord();
        };
        options.Children.Add(inputMenu);
        options.Children.Add(Studio.Button("Actualiser les micros",RefreshInputs));
        var micHelp=Studio.Label("Choisis la même entrée que dans Discord. Le bouton tactile coupe cette entrée dans Windows.",13,Studio.Pale);
        micHelp.TextWrapping=TextWrapping.Wrap;
        micHelp.Margin=new Thickness(0,8,0,10);
        options.Children.Add(micHelp);
        options.Children.Add(Studio.Button("Enregistrer / connecter Discord",()=>{
            if(token.Password.Length>0) discord.Token=token.Password.Trim();
            token.Clear();
            prefs=prefs with {Discord=true,DiscordGuild=guild.Text.Trim(),DiscordUser=discordUser.Text.Trim()};
            ++discordVersion;voice=new();sentRoster=null;nextDiscord=default;
            showDiscord.IsChecked=true;Changed();
        }));
        var discordStatus=Studio.Label("",13,Studio.Pale);
        discordStatus.Margin=new Thickness(0,12,0,0);
        community.Children.Add(discordStatus);
        voiceStatus=discordStatus;
        options=tactile;
        options.Children.Add(Studio.Label("Calibrer les zones tactiles après un changement d’écran.",14,Studio.Pale));
        var calibrate=Studio.Button("Calibrer les quatre coins",()=>{if(connected&&ble.PanelAvailable){calibration=0;_=Sync();}});
        calibrate.Margin=new Thickness(0,10,0,0);
        calibrate.HorizontalAlignment=HorizontalAlignment.Left;
        options.Children.Add(calibrate);
        status=Studio.Label("",13,Studio.BlueLight);
        status.TextWrapping=TextWrapping.Wrap;
        status.Margin=new Thickness(0,12,0,0);
        options.Children.Add(status);
        preview=new TextBlock {Margin=new Thickness(16),TextWrapping=TextWrapping.Wrap,FontSize=14,
            FontFamily=new FontFamily("Consolas"),Foreground=Brushes.Gold};
        options.Children.Add(new Border {MaxWidth=320,MinHeight=265,BorderBrush=Studio.Edge,BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(10), Background=Brushes.Black,Child=preview,Margin=new Thickness(0,16,0,0),
            HorizontalAlignment=HorizontalAlignment.Left});
        var quoteCredit=new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run("Citations fournies par ZenQuotes"))
            {NavigateUri=new Uri("https://zenquotes.io/")};
        quoteCredit.RequestNavigate+=(_,e)=>System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo(e.Uri.AbsoluteUri) {UseShellExecute=true});
        options.Children.Add(new TextBlock(quoteCredit) {Margin=new Thickness(0,8,0,0)});
        RefreshPreview();
        return [("Écran tactile",tactile),("Helldivers",war),("Musique",music),("Discord",community),("Éclairage",lighting.BuildSettings())];
    }

    TextBlock? voiceStatus;
    public void LeaveSettings() {
        if(calibration>=0){ calibration=-1;_=Sync(); }
    }

    void RefreshPreview() {
        if(voiceStatus!=null) {
            string microphone=micMuted switch {true=>"Micro Windows coupé",false=>"Micro Windows ouvert",_=>"Micro Windows indisponible"};
            voiceStatus.Text=InDiscordVoice?$"{voice.Count} en vocal · {microphone}":voice.Description;
        }
        if(preview==null) return;
        preview.Text="M’PAD  /  APERÇU 320 × 480\n"+(connected?"PC connecté":"PC déconnecté")+"\n"+
            (helldiverMode?"\nMODE HELLDIVER\n":"")+
            (!helldiverMode&&prefs.Discord?$"\nDISCORD\n{(voice.State is >=2 and <=4?$"{voice.Count} en vocal":voice.Description)}\n":"")+
            (helldiverMode&&prefs.War?$"\nGUERRE GALACTIQUE\n{displayCard.Title}\n{displayCard.Objectives.Replace("|","\n")}\n{(prefs.Progress&&displayCard.Progress<=100?$"{displayCard.Progress} %\n":"")}{(prefs.Footer?displayCard.Footer+"\n":"")}":"")+
            (!helldiverMode&&prefs.Music&&(!prefs.HideIdle||media.Title.Length>0)?$"\nMUSIQUE\n{media.Title}\n{media.Artist}\n◀    {(media.Playing?"Ⅱ":"▶")}    ▶":"");
        if(!helldiverMode && quotes.Current is { } citation)
            preview.Text+=$"\n\nCITATION DU JOUR\n{citation.Text}\n— {citation.Author}";
        if(status!=null) {
            if(calibration>=0) status.Text="Touche le coin "+new[]{"haut gauche","haut droit","bas droit","bas gauche"}[calibration];
            else if(status.Text.Length==0 || status.Text.StartsWith("Touche le coin",StringComparison.Ordinal))
                status.Text=connected?(ble.PanelAvailable?"Canal tactile disponible":"Firmware tactile requis"):"En attente du MacroPad";
        }
    }

    void Changed() {cardIndex=0;Save();_=Update();}
    void Save() {
        try {Directory.CreateDirectory(Path.GetDirectoryName(Pathname)!);File.WriteAllText(Pathname,JsonSerializer.Serialize(prefs));}
        catch(IOException) {if(status!=null) status.Text="Impossible d’enregistrer les réglages";}
        catch(UnauthorizedAccessException) {if(status!=null) status.Text="Accès refusé aux réglages";}
    }
    static Preferences Load() {
        try {return JsonSerializer.Deserialize<Preferences>(File.ReadAllText(Pathname))??new();}
        catch {return new();}
    }
    public void Dispose() {timer.Stop();stop.Cancel();quotes.Dispose();sources.Dispose();discord.Dispose();}
}
