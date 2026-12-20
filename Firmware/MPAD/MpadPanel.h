#pragma once
#include <Arduino_GFX_Library.h>
#include "MpadPanelLink.h"
#include "MpadHelldiver.h"
#include "MpadTheme.h"
#include "MpadBanner.h"
#include "MpadSdBanner.h"

class MpadPanel {
 public:
  void setCardMounted(bool mounted) { diver.setCardMounted(mounted); sdBanner.setCardMounted(mounted); }
  void update(Arduino_GFX& gfx, uint32_t now, bool connected,
              bool down, uint16_t x, uint16_t y) {
    if (connected != wasConnected) {
      wasConnected = connected;
      if (!connected) { valid = false; gesture = false; }
      dirty = all;
    }
    if (down && !wasDown) {
      gesture = valid && connected;
      if (gesture) {
        map(x,y);
        startX=endX=x; startY=endY=y; startTime=now; maxMove=0;
        if (state.flags & 32) send(9, rawX, rawY);
      }
    }
    if (gesture && down) {
      map(x,y); endX=x; endY=y;
      maxMove=max(maxMove,max(abs(endX-startX),abs(endY-startY)));
    }
    if (!down && wasDown && gesture) {
      gesture = false;
      if (!(state.flags & 32)) dispatch(now);
    }
    wasDown = down;
    if (diver.active()) {
      diver.setReportVisible(state.flags & 1);
      if (diver.reportActive() && !detail && !action && !(state.flags&32) && state.rotationSeconds &&
          now-lastRotation>=state.rotationSeconds*1000u) {
        lastRotation=now;
        send(5,1,0);
      }
      diver.render(gfx,now,dirty & war,[this](Arduino_GFX& g) { paintReport(g); });
      dirty&=~war;
      return;
    }
    const bool redrawBanner=dirty & layout;
    if (dirty) {
      if (dirty & layout) restartTitle=true;
      paint(gfx,dirty);
      if (dirty & (layout | player)) {shownPosition=UINT32_MAX;titleOffset=-1;}
      if (dirty & avatars && !(dirty & comms)) paintAvatars(gfx,avatarDirty,false);
      if ((dirty & mic) && !(dirty & comms) && valid && discord() && inVoice()) paintMic(gfx);
      avatarDirty=0;
      dirty=0;
    }
    if (valid && connected) {
      const bool onSD=sdBanner.update(gfx,now,redrawBanner);
      if (!onSD) banner.update(gfx,now,redrawBanner || bannerWasOnSD);
      bannerWasOnSD=onSD;
    }
    if (valid && connected && hasTrack()) paintTrackTitle(gfx,now);
    if (!valid || !connected || !hasTrack()) return;
    const uint32_t duration=state.duration;
    const auto position=uint32_t(min(uint64_t(duration),uint64_t(state.position)+
                         ((state.flags & 16) ? (now-syncTime)/1000u : 0u)));
    if (shownPosition == position && shownDuration == duration) return;
    shownPosition=position;
    shownDuration=duration;
    const int y0=musicTop();
    const int progress=duration ? int(uint64_t(position)*272/duration) : 0;
    paintMusicProgress(gfx,y0+125,progress);
    if (!duration) { gfx.fillRect(22,y0+140,276,9,black); return; }
    char time[40];
    snprintf(time,sizeof(time),"%lu:%02lu / %lu:%02lu",(unsigned long)(position/60),
             (unsigned long)(position%60),(unsigned long)(duration/60),(unsigned long)(duration%60));
    gfx.fillRect(22,y0+140,276,9,black);
    label(gfx,22,y0+140,1,steel,time);
  }

  void set(const MpadPanelLink::State& input, uint32_t now) {
    const uint8_t changed = state.flags ^ input.flags;
    if (!valid || (changed & 5)) dirty=all;
    else {
      if (state.progress!=input.progress || strcmp(state.card,input.card) ||
          strcmp(state.detail,input.detail) || strcmp(state.footer,input.footer) ||
          strcmp(state.objectives,input.objectives) || state.briefingId!=input.briefingId) dirty|=war;
      if (hasTrack()!=((input.flags & 10)==10)) dirty|=player;
      if (changed & 16) dirty|=playback|playControl;
      dirty|=uint16_t((state.capabilities^input.capabilities)&7)*previousControl;
      if (strcmp(state.artist,input.artist)) dirty|=artist;
      if (changed & 32) dirty|=notice;
    }
    if (strcmp(state.card,input.card) || state.briefingId!=input.briefingId) { detail=false; briefPage=briefNext=0; }
    if (state.briefingId!=input.briefingId) { loadedBrief=0; briefing[0]=0; }
    if (state.titleId!=input.titleId) { loadedTitle=0;fullTitle[0]=0; }
    if (state.titleId!=input.titleId || strcmp(state.title,input.title)) restartTitle=true;
    if (state.rotationSeconds != input.rotationSeconds || !valid) lastRotation=now;
    state=input; syncTime=now; valid=true;
  }
  void reset() {
    sdBanner.pause(); bannerWasOnSD=false;
    valid=false; dirty=all; gesture=false; action=0; detail=false; voice={};
    quoteId=quotePage=quoteNext=0; quoteText[0]=0; quoteAuthor=nullptr;
    loadedBrief=briefPage=briefNext=0;briefing[0]=0;loadedTitle=0;fullTitle[0]=0;restartTitle=true;diver.reset();
  }
  void setDiscord(const MpadPanelLink::Discord& update,uint16_t changed,MpadPanelLink& link) {
    if (memcmp(&voice,&update,sizeof(voice))) {
      const bool sameRoster=voice.generation==update.generation && voice.count==update.count && voice.size==update.size &&
        !memcmp(voice.initials,update.initials,sizeof(voice.initials));
      if (sameRoster && inVoice() && update.status>=2 && update.status<=4) dirty|=mic;
      else dirty|=comms;
    }
    if (changed) { avatarDirty|=changed; dirty|=avatars; }
    voice=update;
    avatarSource=&link;
  }
  void syncBriefing(MpadPanelLink& link) {
    if (state.briefingId && state.briefingId!=loadedBrief && link.copyBriefing(state.briefingId,briefing)) {
      loadedBrief=state.briefingId;
      if (detail) dirty|=war;
    }
  }
  void syncQuote(MpadPanelLink& link) {
    if (!link.copyQuote(quoteId,quoteText)) return;
    quoteAuthor=strchr(quoteText,'\n');
    if (quoteAuthor) *quoteAuthor++=0;
    quotePage=quoteNext=0;
    dirty|=notice;
  }
  void syncMediaTitle(MpadPanelLink& link) {
    if (state.titleId && loadedTitle!=state.titleId && link.copyMediaTitle(state.titleId,fullTitle)) {
      loadedTitle=state.titleId;
      restartTitle=true;
    }
  }
  bool take(uint8_t& kind, uint16_t& x, uint16_t& y) {
    if (!action) return false;
    kind=action; x=argX; y=argY; action=0;
    return true;
  }
  bool helldiverActive() const { return diver.active(); }
  bool helldiverButton(int slot,uint32_t now,uint16_t& planet) const {
    return valid && diver.button(slot,now,planet);
  }
  void syncGalaxy(MpadPanelLink& link) { diver.syncGalaxy(link); }
  void setHelldiver(const MpadPanelLink::Helldiver& update) { diver.set(update); }
  void confirm(uint8_t status, uint32_t now) {
    if (diver.active()) diver.feedback(status,now);
  }

 private:
  static constexpr uint16_t backdrop=MpadTheme::ink, black=MpadTheme::surface, gold=MpadTheme::gold;
  static constexpr uint16_t white=MpadTheme::white, steel=MpadTheme::muted, edge=MpadTheme::line;
  static constexpr uint16_t metal=MpadTheme::darkSteel, green=MpadTheme::green;
  static constexpr uint16_t reportBackground=MpadTheme::bg;
  MpadHelldiver diver;
  MpadBanner banner;
  MpadSdBanner sdBanner;
  bool bannerWasOnSD=false;
  MpadPanelLink::State state{};
  MpadPanelLink::Discord voice{};
  enum : uint16_t { layout=1, war=2, player=4, notice=8, comms=16, avatars=32, mic=64,
                   playback=128, artist=256, previousControl=512, playControl=1024, nextControl=2048,
                   allControls=previousControl|playControl|nextControl, all=31 };
  uint16_t dirty=all;
  MpadPanelLink* avatarSource=nullptr;
  uint16_t avatarDirty=0,loadedBrief=0,briefPage=0,briefNext=0;
  char briefing[MpadPanelLink::maxBriefing+1]{};
  static constexpr int titleWidth=270,titleHeight=16,trackTextSize=2;
  static constexpr uint16_t trackBackground=MpadTheme::bg;
  static constexpr int quoteTop=385;
  uint16_t quoteId=0,quotePage=0,quoteNext=0;
  char quoteText[MpadPanelLink::maxQuote+1]{};
  char* quoteAuthor=nullptr;
  Arduino_Canvas titleStrip{titleWidth,titleHeight,nullptr};
  bool restartTitle=true;
  int titleOffset=-1;
  uint16_t loadedTitle=0;
  char fullTitle[MpadPanelLink::maxMediaTitle+1]{};
  uint32_t titleStart=0,titleDrawnAt=0;
  uint16_t avatarTile[MpadPanelLink::largestAvatar*MpadPanelLink::largestAvatar];
  bool valid=false, detail=false, wasConnected=false, wasDown=false, gesture=false;
  uint32_t syncTime=0, shownPosition=UINT32_MAX, shownDuration=0, startTime=0, lastRotation=0;
  int shownProgress=0;
  int startX=0,startY=0,endX=0,endY=0,maxMove=0;
  uint16_t rawX=0,rawY=0,argX=0,argY=0;
  uint8_t action=0;
  bool discord() const { return state.flags & 4; }
  bool hasTrack() const { return (state.flags & 10)==10; }
  int musicTop() const { return discord()?213:91; }
  static constexpr int discordTop() { return 108; }

  void map(uint16_t& x,uint16_t& y) {
    rawX=x; rawY=y;
    int sx=state.transform&1 ? y : x, sy=state.transform&1 ? x : y;
    sx=constrain(sx,int(state.xMin),int(state.xMax));
    sy=constrain(sy,int(state.yMin),int(state.yMax));
    x=(sx-state.xMin)*319/(state.xMax-state.xMin);
    y=(sy-state.yMin)*479/(state.yMax-state.yMin);
    if (state.transform&2) x=319-x;
    if (state.transform&4) y=479-y;
  }
  void send(uint8_t kind,uint16_t x,uint16_t y) { action=kind; argX=x; argY=y; }
  bool inVoice() const { return voice.status>=2 && voice.status<=4; }
  int target(int x,int y) const {
    if (discord() && inVoice() && voice.shortcut && x>=246 && x<302 && y>=65 && y<105) return 7;
    if (!hasTrack() || x<22 || x>=298) return 0;
    const int row=y-musicTop();
    if (row>=81 && row<122) return 1+min((x-22)/92,2);
    if (row>=122 && row<139) return 4;
    return 0;
  }
  void dispatch(uint32_t now) {
    const uint32_t elapsed=now-startTime;
    if (diver.active()) {
      if (diver.reportActive() && startY>=64 && startY<444 && endY>=64 && endY<444) {
        if (abs(endX-startX)>=50 && abs(endY-startY)<40) {
          detail=false; briefPage=briefNext=0; lastRotation=now; dirty|=war;
          send(5,endX<startX?1:0,0);
        } else if (maxMove<=22 && elapsed<550) {
          if (detail && briefNext) briefPage=briefNext;
          else { detail=!detail; briefPage=0; }
          lastRotation=now; dirty|=war;
        }
        return;
      }
      diver.touch(startX,startY,endX,endY,maxMove,elapsed,now,action,argX,argY);
      if (!diver.active()) { dirty=all; detail=false; briefPage=briefNext=0; }
      return;
    }
    const auto entry=[](int x,int y) { return x>=0 && x<320 && y>=3 && y<54; };
    if (elapsed<450 && maxMove<=22 && entry(startX,startY) && entry(endX,endY)) {
      sdBanner.pause(); lastRotation=now; diver.begin(now); send(10,1,1); return;
    }
    if (elapsed<450 && maxMove<=22 && startY>=quoteTop && endY>=quoteTop && (quoteNext || quotePage)) {
      quotePage=quoteNext;
      dirty|=notice;
      return;
    }
    const int first=target(startX,startY), last=target(endX,endY);
    if (first==4 && last==4 && (state.capabilities&8) && elapsed<2500 && abs(endY-startY)<=18) {
      send(4,constrain(endX-22,0,275)*1000/275,0);
    } else if (first && first!=4 && first==last && elapsed<450 && maxMove<=22 &&
               (first==7 || (state.capabilities & (1u<<(first-1))))) {
      send(first,0,0);
    }
  }
  static void label(Arduino_GFX& g,int x,int y,int size,uint16_t ink,const char* s,uint16_t paper=black) {
    g.setTextWrap(false); g.setCursor(x,y); g.setTextSize(size); g.setTextColor(ink,paper); g.print(s);
  }
  static void bar(Arduino_GFX& g,int x,int y,int width,uint8_t percent) {
    g.drawRect(x,y,width,8,MpadTheme::steel);
    g.fillRect(x+1,y+1,width-2,6,backdrop);
    const int available=(width-4)*percent/100;
    for (int i=0;i<width-4;i+=14) {
      const int segment=min(12,width-4-i);
      g.fillRect(x+2+i,y+2,segment,4,metal);
      if (available>i) g.fillRect(x+2+i,y+2,min(available-i,segment),4,gold);
    }
  }
  void paintMusicProgress(Arduino_GFX& g,int y,int progress) {
    const int first=min(shownProgress,progress);
    const int last=max(shownProgress,progress);
    for (int i=first/14*14; i<last; i+=14) {
      const int left=max(i,first);
      const int right=min(i+12,last);
      if (right>left) g.fillRect(24+left,y+2,right-left,4,progress>shownProgress?gold:metal);
    }
    shownProgress=progress;
  }
  static void card(Arduino_GFX& g,int top,int height) {
    g.fillRect(14,top+6,292,height-12,black);
    g.fillRect(12,top+15,296,height-30,black);
    MpadTheme::frame(g,8,top,304,height,true);
  }
  static void sectionPlate(Arduino_GFX& g,int y,int width) {
    g.fillRect(21,y,width-14,26,MpadTheme::blue);
    g.fillTriangle(21+width-14,y,21+width,y,21+width-14,y+26,MpadTheme::blue);
    g.drawFastHLine(21,y+25,width-14,MpadTheme::steel);
    g.fillRect(21,y,3,26,gold);
  }
  static void boundedLabel(Arduino_GFX& g,int x,int y,int size,uint16_t color,const char* text,int maxChars,uint16_t paper=black) {
    char buffer[49];
    int i=0;
    while(i<maxChars && i<47 && text[i]) { buffer[i]=text[i]; ++i; }
    if(text[i] && i>=3) { buffer[i-3]='.';buffer[i-2]='.';buffer[i-1]='.'; }
    buffer[i]=0;
    label(g,x,y,size,color,buffer,paper);
  }
  void paintTrackTitle(Arduino_GFX& g,uint32_t now) {
    if (restartTitle) {restartTitle=false;titleStart=now;titleOffset=-1;}
    const char* text=fullTitle[0]?fullTitle:state.title;
    constexpr int charWidth=6*trackTextSize;
    const int excess=int(strlen(text))*charWidth-titleWidth;
    const int x=25,y=musicTop()+42;
    int offset=0;
    if (excess>0) {
      constexpr uint32_t pause=1200,pixelsPerSecond=20,frameInterval=100;
      const uint32_t travel=(uint32_t(excess)*1000+pixelsPerSecond-1)/pixelsPerSecond;
      const uint32_t phase=(now-titleStart)%(pause*2+travel);
      if (phase>pause) offset=min(excess,int((phase-pause)*pixelsPerSecond/1000));
      if (titleOffset>=0 && now-titleDrawnAt<frameInterval) return;
    }
    if (offset==titleOffset) return;
    titleOffset=offset;titleDrawnAt=now;
    if (!titleStrip.getFramebuffer() && !titleStrip.begin()) {
      g.fillRect(x,y,titleWidth,titleHeight,trackBackground);
      boundedLabel(g,x,y,trackTextSize,white,text,titleWidth/charWidth,trackBackground);
      if (excess>0) titleStart=now;
      return;
    }
    char visible[titleWidth/charWidth+3];
    const char* start=text+offset/charWidth;
    const size_t count=min(strlen(start),sizeof(visible)-1);
    memcpy(visible,start,count);visible[count]=0;
    titleStrip.fillScreen(trackBackground);
    label(titleStrip,-(offset%charWidth),0,trackTextSize,white,visible,trackBackground);
    g.draw16bitRGBBitmap(x,y,titleStrip.getFramebuffer(),titleWidth,titleHeight);
  }
  static void mediaGlyph(Arduino_GFX& g,int x,int y,int control,bool playing,uint16_t color) {
    if (control==1 && playing) {
      g.fillRect(x-9,y-9,6,18,color);
      g.fillRect(x+3,y-9,6,18,color);
    } else if (control==0) {
      g.fillRect(x-10,y-8,3,16,color);
      g.fillTriangle(x-6,y,x+8,y-8,x+8,y+8,color);
    } else {
      g.fillTriangle(x-8,y-8,x-8,y+8,x+6,y,color);
      if (control==2) g.fillRect(x+7,y-8,3,16,color);
    }
  }
  const char* voiceStatus() const {
    switch (voice.status) {
      case 1: return "HORS VOCAL";
      case 5: return "ACCES DISCORD REFUSE";
      case 6: return "DISCORD INDISPONIBLE";
      default: return "CONFIGURER DISCORD SUR LE PC";
    }
  }
  void paintDiscord(Arduino_GFX& g,bool show) {
    const int y=discordTop();
    g.fillRect(19,y,282,90,black);
    g.fillRect(250,68,48,37,black);
    if (!show || !inVoice()) {
      label(g,22,y+22,2,steel,show && voice.status==1?"HORS VOCAL":"DISCORD SUR LE PC");
      if(show && voice.status!=1) label(g,22,y+46,1,white,voiceStatus());
      return;
    }
    paintMic(g);

    if (!voice.count) {
      label(g,22,y+18,1,steel,"MEMBRES EN ATTENTE");
      return;
    }
    paintAvatars(g,0xFFFF,true);
  }
  void paintMic(Arduino_GFX& g) {
    const int cx=274,cy=85;
    g.fillRect(cx-18,cy-18,37,39,black);
    const uint16_t color=!voice.shortcut?edge:voice.status==2?green:0xF9A6;
    MpadTheme::bevel(g,cx-18,cy-18,37,39,5,color);
    g.fillRect(cx-4,cy-12,9,15,color);
    g.drawRoundRect(cx-8,cy-5,17,14,6,color);
    g.fillRect(cx-6,cy-6,2,4,black); g.fillRect(cx+5,cy-6,2,4,black);
    g.fillRect(cx,cy+8,2,7,color); g.fillRect(cx-5,cy+14,12,2,color);
    if (voice.status!=2) {
      g.drawLine(cx-12,cy-13,cx+12,cy+12,black);
      g.drawLine(cx-12,cy-12,cx+12,cy+13,color);
    }

  }
  void paintAvatars(Arduino_GFX& g,uint16_t mask,bool drawOverflow) {
    if (!discord() || !inVoice()) return;
    const int size=voice.size?voice.size:MpadPanelLink::avatarSize;
    const int count=min(int(voice.count),int(MpadPanelLink::avatarSlots));
    const int tile=size+2;
    for (int i=0;i<count;++i) {
      if (!(mask&(1u<<i))) continue;
      const int row=i/6, columns=min(6,count-row*6);
      const int gap=columns==1?0:min(8,(268-columns*tile)/(columns-1));
      const int width=columns*tile+(columns-1)*gap;
      const int x=(320-width)/2+(i%6)*(tile+gap);
      const int y=discordTop()+(count>6?row*(tile+6):(88-tile)/2);
      const uint16_t border=i==0?gold:steel;
      g.drawRect(x,y,tile,tile,border);
      g.drawFastHLine(x,y,min(6,tile),white);
      if (avatarSource && avatarSource->copyAvatar(voice.generation,i,size,avatarTile))
        g.draw16bitRGBBitmap(x+1,y+1,avatarTile,size,size);
      else {
        g.fillRect(x+1,y+1,size,size,metal);
        const char initial[]={voice.initials[i]?voice.initials[i]:'?',0};
        label(g,x+(tile-12)/2,y+(tile-16)/2,2,border,initial);
      }
    }
    if (voice.count>count && drawOverflow) {
      char more[8]; snprintf(more,sizeof(more),"+%u",unsigned(voice.count-count));
      label(g,294-int(strlen(more))*6,discordTop()+85,1,white,more);
    }
  }
  void paintReport(Arduino_GFX& g) {
    const int x=21;
    label(g,x,60,2,gold,detail?"BRIEFING":"GUERRE GALACTIQUE",reportBackground);
    if (!detail) {
      char heading[24]; snprintf(heading,sizeof(heading),"%.23s",state.card);
      label(g,x,99,2,white,heading,reportBackground);
      label(g,x,127,1,steel,state.footer,reportBackground);
      if (state.progress<=100) {
        bar(g,x,150,226,state.progress);
        char value[8]; snprintf(value,sizeof(value),"%u%%",unsigned(state.progress));
        label(g,258,150,1,gold,value,reportBackground);
      }
      const char* text=state.objectives;
      for (int row=0;*text && row<4;++row) {
        const size_t count=strcspn(text,"|");
        char line[43]; snprintf(line,sizeof(line),"%.*s",int(min(count,sizeof(line)-1)),text);
        g.fillRect(x,182+row*19,3,3,gold);
        label(g,x+9,179+row*19,1,white,line,reportBackground);
        text+=count;
        if (*text) ++text;
      }
      label(g,x,404,1,white,"TOUCHE POUR LIRE LE BRIEFING",reportBackground);
      label(g,x,424,1,steel,"< GLISSE POUR CHANGER DE RAPPORT >",reportBackground);
      return;
    }
    if (state.briefingId && state.briefingId!=loadedBrief) {
      label(g,x,99,1,steel,"CHARGEMENT DU BRIEFING...",reportBackground);
      return;
    }
    const char* start=briefing[0]?briefing:state.detail;
    if (!*start) start="BRIEFING INDISPONIBLE";
    const char* text=start+min(size_t(briefPage),strlen(start));
    for (int row=0;row<20 && *text;++row) {
      size_t count=min(strlen(text),size_t(45));
      if (text[count]) {
        size_t split=count;
        while (split && text[split]!=' ') --split;
        if (split) count=split;
      }
      char line[46]; memcpy(line,text,count); line[count]=0;
      label(g,x,96+row*15,1,white,line,reportBackground);
      text+=count;
      while (*text==' ') ++text;
    }
    briefNext=*text?text-start:0;
    label(g,x,424,1,gold,briefNext?"TOUCHE POUR LIRE LA SUITE >":"TOUCHE POUR REVENIR",reportBackground);
  }

  static void drawDiscordIcon(Arduino_GFX& g,int x,int y) {
    constexpr uint16_t blurple=0x6B1F;
    g.fillRoundRect(x,y,28,26,6,blurple);
    // Manette, deux yeux et deux poignées séparées par l'encoche centrale.
    g.fillRoundRect(x+5,y+7,18,12,4,white);
    g.fillTriangle(x+6,y+9,x+9,y+5,x+12,y+8,white);
    g.fillTriangle(x+22,y+9,x+19,y+5,x+16,y+8,white);
    g.fillEllipse(x+8,y+17,3,4,white);
    g.fillEllipse(x+20,y+17,3,4,white);
    g.fillEllipse(x+14,y+20,4,3,blurple);
    g.fillEllipse(x+10,y+13,2,2,blurple);
    g.fillEllipse(x+18,y+13,2,2,blurple);
  }

  static void drawMusicIcon(Arduino_GFX& g,int x,int y) {
    const int cx=x+13,cy=y+13;
    g.fillCircle(cx,cy,12,backdrop);
    g.drawCircle(cx,cy,12,gold);
    g.fillRect(x+13,y+6,3,12,gold);
    g.fillTriangle(x+15,y+6,x+20,y+9,x+15,y+11,gold);
    g.fillEllipse(x+11,y+17,4,3,gold);
  }

  void paint(Arduino_GFX& g,uint16_t changed) {
    if (changed & layout) {
      g.fillScreen(backdrop);
      g.fillRect(0,3,320,50,MpadTheme::blue);
      g.drawFastHLine(0,53,320,gold);
      if (valid && wasConnected) g.fillCircle(MpadBanner::statusX,MpadBanner::top+MpadBanner::statusY,3,green);
      if (discord()) {
        card(g,61,145);
        sectionPlate(g,70,193);
        drawDiscordIcon(g,27,71);
        MpadTheme::heading(g,65,76,2,white,"DISCORD");
      }
    }
    if (!valid || !wasConnected) return;
    if ((changed & comms) && discord()) paintDiscord(g,true);
    const int top=musicTop();
    if (changed & layout) {
      card(g,top,159);
      sectionPlate(g,top+9,186);
      drawMusicIcon(g,29,top+11);
      MpadTheme::heading(g,65,top+15,2,gold,"MUSIQUE");
    }
    if (changed & (layout|player)) {
      if (!(changed & layout)) g.fillRect(20,top+37,280,112,black);
      if (hasTrack()) {
        g.fillRect(20,top+37,280,41,trackBackground);
        g.drawFastVLine(20,top+42,16,MpadTheme::cyan);
        bar(g,22,top+125,276,0);
        shownProgress=0;
      } else label(g,22,top+66,2,steel,"AUCUNE LECTURE");
      changed|=playback|artist|allControls;
    }
    const bool playing=state.flags&16;
    if (changed & playback) {
      g.fillRect(234,top+19,60,8,black);
      if (hasTrack()) label(g,playing?234:246,top+19,1,steel,playing?"EN LECTURE":"EN PAUSE");
    }
    if (hasTrack()) {
      if (changed & artist) {
        g.fillRect(25,top+64,270,8,trackBackground);
        boundedLabel(g,25,top+64,1,steel,state.artist,45,trackBackground);
      }
      for (int i=0;i<3;++i) {
        if (!(changed & (previousControl<<i))) continue;
        const int center=68+i*92;
        const bool enabled=state.capabilities & (1<<i);
        const int x=center-37,y=top+82;
        g.fillRect(x,y,74,38,black);
        g.fillRect(x+5,y+4,64,30,i==1 && enabled?gold:MpadTheme::blue);
        MpadTheme::bevel(g,x,y,74,38,7,enabled?gold:edge);
        if (enabled) MpadTheme::stripe(g,x+55,y+32,11,3,i==1?backdrop:MpadTheme::steel);
        mediaGlyph(g,center,top+101,i,playing,enabled?(i==1?backdrop:white):edge);
      }
    }
    if (changed & notice) paintQuote(g);
  }

  void paintQuote(Arduino_GFX& g) {
    card(g,quoteTop,93);
    label(g,22,quoteTop+10,1,gold,"CITATION DU JOUR");
    quoteNext=0;
    if (state.flags&32) {
      label(g,22,quoteTop+36,1,steel,"CALIBRATION : VOIR LE PC");
      return;
    }
    if (!*quoteText) {
      label(g,22,quoteTop+36,1,steel,"CITATION EN ATTENTE");
      return;
    }
    const char* text=quoteText+quotePage;
    for (int row=0;row<3 && *text;++row) {
      size_t count=min(strlen(text),size_t(23));
      if (text[count] && text[count]!=' ') {
        size_t split=count;
        while (split && text[split]!=' ') --split;
        if (split) count=split;
      }
      char line[24]; memcpy(line,text,count); line[count]=0;
      label(g,22,quoteTop+22+row*16,2,white,line);
      text+=count;
      while (*text==' ') ++text;
    }
    if (*text) quoteNext=text-quoteText;
    if (quoteAuthor) boundedLabel(g,22,quoteTop+75,1,steel,quoteAuthor,31);
    if (quoteNext || quotePage) label(g,244,quoteTop+75,1,gold,quoteNext?"SUITE >":"DEBUT >");
  }
};
