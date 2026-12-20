#pragma once
#include <Arduino_GFX_Library.h>
#include <SD.h>
#include "MpadPanelLink.h"
#include "MpadHelldiverArt.h"
#include "MpadTheme.h"
#include "MpadStratagemCatalog.h"

class MpadHelldiver {
 public:
  static constexpr uint32_t transitionMs=700;
  static bool skullHit(int x,int y) { return x>=118 && x<=201 && y>=0 && y<52; }
  bool active() const { return showing; }
  void setCardMounted(bool mounted) { cardMounted=mounted; }
  bool button(int slot,uint32_t now,uint16_t& planet) const {
    planet=snapshot.selected;
    return showing && !exitConfirm && editor<0 && now-started>=transitionMs &&
      (slot<6 || planet!=none) && snapshot.slots[slot].length;
  }
  void reset() { showing=false; snapshot={}; snapshot.selected=none; snapshot.sector=255; galaxy.count=0;view=galactic;exitConfirm=false;locatingPlanet=none;editor=-1;focused=pendingPlanet=none;message=nullptr; }
  void begin(uint32_t now) {
    if (!snapshot.pages) snapshot.selected=none;
    snapshot.slots[4]={};
    snapshot.slots[5]={};
    showing=true;view=galactic;exitConfirm=false;locatingPlanet=none;editor=-1;focused=pendingPlanet=none;redraw=true;
    started=now; sweep=-1;
  }
  void set(const MpadPanelLink::Helldiver& update) {
    if (memcmp(&snapshot,&update,sizeof(snapshot))) redraw=true;
    if (snapshot.page!=update.page || snapshot.sector!=update.sector) focused=none;
    snapshot=update;
    if (locatingPlanet!=none && view==sectorView && snapshot.sector==sector) {
      for (int i=0;i<snapshot.count;++i) if (snapshot.points[i].id==locatingPlanet) {
        focused=locatingPlanet;locatingPlanet=none;redraw=true;break;
      }
    }
    if (pendingPlanet!=none && snapshot.selected==pendingPlanet) {
      pendingPlanet=none;
      if (view==sectorView && !exitConfirm) { view=planetView;redraw=true; }
    }
  }
  void syncGalaxy(MpadPanelLink& link) {
    if (link.takeGalaxy(galaxy)) {
      if (galaxy.count>MpadPanelLink::sectorCapacity) galaxy.count=0;
      if (view==sectorView && sector>=galaxy.count) view=galactic;
      redraw=true;
    }
  }
  void feedback(bool success,uint32_t now) {
    if (!success) pendingPlanet=none;
    message=success?"COMMANDE TRANSMISE":"ACTION INDISPONIBLE";
    messageAt=now; feedbackChanged=true;
  }
  bool reportActive() const { return showing && view==reportView && !exitConfirm && editor<0; }
  void setReportVisible(bool enabled) {
    if (showReportTab==enabled) return;
    showReportTab=enabled;
    if (!enabled && view==reportView) view=galactic;
    redraw=true;
  }
  template<class Report>
  void render(Arduino_GFX& g,uint32_t now,bool reportChanged,Report paintReport) {
    const uint32_t elapsed=now-started;
    if (elapsed<transitionMs) {
      if (sweep<0) {
        g.fillScreen(bg);
        paintHeader(g);
        MpadTheme::frame(g,14,137,292,166,true);
        MpadHelldiverArt::draw(g,128,171,64,18,MpadHelldiverArt::ship,bg);
        label(g,94,213,2,white,"DEPLOIEMENT");
        box(g,37,258,246,20,gold);
        sweep=0;
      }
      const int width=min(238,int(elapsed*238/transitionMs));
      if (width>sweep) {
        g.fillRect(41+sweep,262,width-sweep,12,gold);
        sweep=width;
      }
      return;
    }
    if (message && now-messageAt>=1800) { message=nullptr; feedbackChanged=true; }
    if (!redraw && !(reportActive() && reportChanged)) {
      if (feedbackChanged && !exitConfirm && editor<0 && view==slotsView) paintFeedback(g);
      feedbackChanged=false;
      return;
    }
    redraw=feedbackChanged=false;
    if (sweep<0) paintHeader(g);
    g.fillRect(0,36,320,444,bg);
    if (exitConfirm) { paintExit(g);return; }
    if (editor>=0 || view==slotsView) {
      if (editor>=0) MpadTheme::frame(g,2,38,316,441,true);
      File icons=openIcons();
      if (editor>=0) paintCatalog(g,icons);
      else paintMission(g,icons);
      if (icons) icons.close();
      digitalWrite(11,HIGH);
    } else {
      MpadTheme::frame(g,2,38,316,441,true);
      if (view==galactic) paintGalaxy(g);
      else if (view==sectorView) paintSector(g);
      else if (view==planetView) paintPlanet(g);
      else paintReport(g);
    }
    if (editor<0) paintTabs(g);
  }
  void touch(int x,int y,int endX,int endY,int move,uint32_t elapsed,uint32_t now,
             uint8_t& action,uint16_t& a,uint16_t& b) {
    if (now-started<transitionMs) return;
    if (editor>=0 && filter && y>=96 && y<398 && abs(endY-y)<35 && abs(endX-x)>=50) {
      changePage(endX<x?1:-1);
      return;
    }
    if (move>20) return;
    const bool back=backHit(x,y) && backHit(endX,endY) && elapsed<550;
    if (exitConfirm) {
      if (elapsed<550 && x>=167 && x<285 && y>=261 && y<307 &&
          endX>=167 && endX<285 && endY>=261 && endY<307) {
        showing=false;exitConfirm=false;message=nullptr;action=10;a=0;b=0;
      } else if (back || (elapsed<550 && x>=35 && x<153 && y>=261 && y<307 &&
                 endX>=35 && endX<153 && endY>=261 && endY<307)) {
        exitConfirm=false;redraw=true;
      }
      return;
    }
    if (back) {
      if (editor>=0 && filter) filter=0;
      else if (editor>=0) editor=-1;
      else if (view==sectorView && !skullHit(x,y)) { view=galactic;locatingPlanet=none;focused=pendingPlanet=none; }
      else exitConfirm=true;
      redraw=true;
      return;
    }
    if (editor>=0) {
      if (elapsed<550) catalogTouch(endX,endY,action,a,b);
      return;
    }
    if (elapsed<550 && y>=449 && y<474 && endY>=449 && endY<474 && endX>=18 && endX<302) {
      const int width=showReportTab?72:96;
      if ((x-18)/width!=(endX-18)/width) return;
      const int tab=(endX-18)/width;
      view=tab==0?galactic:tab==1?planetView:tab==2?slotsView:reportView;
      locatingPlanet=none;focused=pendingPlanet=none;redraw=true;
      return;
    }
    if (view==reportView) return;
    if (view==planetView) {
      if (elapsed<550 && endX>=55 && endX<265 && endY>=364 && endY<406) {
        if (snapshot.selected!=none && snapshot.selectedPlanet.sector<galaxy.count) {
          sector=snapshot.selectedPlanet.sector;view=sectorView;focused=snapshot.selected;locatingPlanet=snapshot.selected;action=81;a=sector;
        } else view=galactic;
        redraw=true;
      }
      return;
    }
    if (view==galactic || view==sectorView) {
      if (elapsed<550) mapTouch(endX,endY,action,a,b);
      return;
    }
    const int slot=slotAt(x,y);
    if (slot>=0 && slot==slotAt(endX,endY)) {
      if (slot==6 && snapshot.selected==none) {
        message="CHOISIR UNE PLANETE"; messageAt=now; feedbackChanged=true;
      } else if (elapsed>=650) {
        editor=slot;
        selectedCatalog=findItem(snapshot.slots[slot]);
        filter=0;catalogPage=0;redraw=true;
      } else if (elapsed<450 && snapshot.slots[slot].length) {
        action=12; a=slot; b=snapshot.selected;
      }
      return;
    }
    if (elapsed<550 && x>=17 && x<303 && endX>=17 && endX<303 &&
        y>=43 && y<247 && endY>=43 && endY<247) {
      view=galactic;focused=none;redraw=true;
    }
  }

 private:
  static constexpr uint16_t none=0xFFFF,bg=MpadTheme::bg,surface=MpadTheme::surface,line=MpadTheme::line;
  static constexpr uint16_t gold=MpadTheme::gold,white=MpadTheme::white,muted=MpadTheme::muted;
  static constexpr uint16_t green=MpadTheme::green,cyan=MpadTheme::cyan,steel=MpadTheme::steel;
  static constexpr uint16_t darkSteel=MpadTheme::darkSteel,corner=MpadTheme::corner;
  MpadPanelLink::Helldiver snapshot{};
  MpadPanelLink::Galaxy galaxy{};
  enum View : uint8_t { galactic,sectorView,planetView,slotsView,reportView };
  View view=galactic;
  uint8_t sector=255;
  uint16_t pendingPlanet=none;
  bool exitConfirm=false;
  uint16_t locatingPlanet=none;
  bool showReportTab=false;
  static bool backHit(int x,int y) { return skullHit(x,y) || (x>=10 && x<97 && y>=0 && y<36); }
  bool showing=false,redraw=false,feedbackChanged=false;
  static constexpr int pageSize=6;
  static constexpr int itemCount=sizeof(MpadStratagemCatalog::items)/sizeof(*MpadStratagemCatalog::items);
  bool cardMounted=false;
  int selectedCatalog=-1,filter=0,catalogPage=0;
  uint16_t iconTile[MpadStratagemCatalog::size*MpadStratagemCatalog::size];

  static int findItem(const MpadPanelLink::LoadoutSlot& slot) {
    if (!slot.length) return -1;
    int match=-1;
    for (int i=0;i<itemCount;++i) {
      const auto& item=MpadStratagemCatalog::items[i];
      if (slot.catalogId) {
        if (item.id==slot.catalogId) return i;
      } else if (item.length==slot.length && item.code==slot.code) {
        if (match>=0) return -1;
        match=i;
      }
    }
    return match;
  }
  File openIcons() const {
    if (!cardMounted) return {};
    using namespace MpadStratagemCatalog;
    digitalWrite(21,HIGH);
    File file=SD.open("/ui/stratagems.rgb",FILE_READ);
    uint8_t actual[sizeof(signature)];
    if (!file || file.isDirectory() || file.size()!=sizeof(signature)+itemCount*tileBytes ||
        file.read(actual,sizeof(actual))!=sizeof(actual) || memcmp(actual,signature,sizeof(actual))) {
      if (file) file.close();
      digitalWrite(11,HIGH);
      return {};
    }
    digitalWrite(11,HIGH);
    return file;
  }
  void paintIcon(Arduino_GFX& g,File& file,int x,int y,int index) {
    using namespace MpadStratagemCatalog;
    uint8_t data[tileBytes];
    digitalWrite(21,HIGH);
    const bool ready=file && file.seek(sizeof(signature)+index*tileBytes) &&
      file.read(data,sizeof(data))==sizeof(data);
    digitalWrite(11,HIGH);
    if (!ready) {
      const auto& item=items[index];
      g.fillRect(x,y,size,size,bg);
      g.drawRect(x,y,size,size,corner);
      g.drawRect(x+4,y+4,size-8,size-8,darkSteel);
      const uint16_t color=categoryColor(item.category);
      g.fillCircle(x+size/2,y+size/2,5,color);
      return;
    }
    uint16_t palette[16];
    for (int i=0;i<16;++i) palette[i]=data[i*2]|(uint16_t(data[i*2+1])<<8);
    for (int i=0;i<size*size/2;++i) {
      const uint8_t pair=data[32+i];
      iconTile[2*i]=palette[pair>>4];iconTile[2*i+1]=palette[pair&15];
    }
    g.draw16bitRGBBitmap(x,y,iconTile,size,size);
  }
  static void nameLines(Arduino_GFX& g,int x,int y,const char* name,int width,uint16_t ink,int spacing=11,int rows=2) {
    char line[39];
    for (int row=0;row<rows && *name;++row) {
      int count=min(width,int(strlen(name)));
      if (row+1<rows && name[count]) {
        int split=count;
        while (split>0 && name[split]!=' ') --split;
        if (split>0) count=split;
      }
      memcpy(line,name,count);line[count]=0;
      if (row+1==rows && name[count] && count>=3) memcpy(line+count-3,"...",3);
      label(g,x,y+spacing*row,1,ink,line);
      name+=count;while (*name==' ') ++name;
    }
  }
  static constexpr const char* categoryNames[]={
    "", "ARMES D'APPUI", "SACS ET MATERIEL", "VEHICULES", "FRAPPES EAGLE",
    "FRAPPES ORBITALES", "TOURELLES", "DEFENSES FIXES", "MISSION"
  };
  static constexpr int categoryCount=sizeof(categoryNames)/sizeof(*categoryNames)-1;
  static uint16_t categoryColor(int category) {
    if (category<=3) return cyan;
    if (category<=5) return gold;
    if (category<=7) return green;
    return white;
  }
  int categoryAt(int row) const {
    // Planetary bonus slots put mission equipment at the top.
    return editor>=4?(row+categoryCount-1)%categoryCount+1:row+1;
  }
  static int countItems(int category) {
    int count=0;
    for (const auto& item:MpadStratagemCatalog::items) if (item.category==category) ++count;
    return count;
  }
  bool inFilter(int index) const {
    return MpadStratagemCatalog::items[index].category==filter;
  }
  int pages() const {
    return max(1,(countItems(filter)+pageSize-1)/pageSize);
  }
  int itemAt(int row) const {
    int target=catalogPage*pageSize+row;
    for (int i=0;i<itemCount;++i) if (inFilter(i) && target--==0) return i;
    return -1;
  }
  void changePage(int delta) {
    const int next=constrain(catalogPage+delta,0,pages()-1);
    if (next!=catalogPage) { catalogPage=next;redraw=true; }
  }
  int sweep=-1,editor=-1;
  uint16_t focused=none;
  uint32_t started=0,messageAt=0;
  const char* message=nullptr;

  static void label(Arduino_GFX& g,int x,int y,int size,uint16_t color,const char* text) {
    g.setTextWrap(false);g.setTextColor(color);g.setTextSize(size);g.setCursor(x,y);g.print(text);
  }
  static void paintHeader(Arduino_GFX& g) {
    g.fillRect(0,0,320,36,MpadTheme::ink);
    g.fillRect(7,4,306,27,surface);
    MpadTheme::frame(g,3,1,314,34,true);
    MpadTheme::skull(g,160,8);
    g.fillTriangle(31,17,40,12,40,22,white);
    label(g,44,14,1,muted,"RETOUR");
    label(g,214,14,1,white,"HELLDIVERS");
    g.fillCircle(296,11,3,green);
  }
  static void box(Arduino_GFX& g,int x,int y,int w,int h,uint16_t accent) {
    g.fillRect(x+4,y+4,w-8,h-8,surface);
    MpadTheme::bevel(g,x,y,w,h,6,darkSteel);
    MpadTheme::bevel(g,x+2,y+2,w-4,h-4,5,line);
    g.drawFastHLine(x+7,y+2,w-16,steel);
    MpadTheme::stripe(g,x+w-26,y+3,19,3,accent==line?steel:accent);
  }
  static int sectorX(uint8_t x) { return 27+int(x)*266/255; }
  static int sectorY(uint8_t y) { return 128+int(y)*218/255; }
  static uint16_t factionColor(uint8_t faction) {
    switch (faction) {
      case 2: return gold;
      case 3: return 0xFB2B;
      case 4: return 0xCB3F;
      case 1: return MpadTheme::cyan;
      default:return steel;
    }
  }
  static uint16_t zoneColor(uint8_t faction) {
    switch (faction) {
      case 2: return 0x9A80;
      case 3: return 0xA166;
      case 4: return 0x7110;
      default:return MpadTheme::blue;
    }
  }
  uint16_t cellColor(uint8_t id) const {
    if(id>=galaxy.count) return bg;
    const auto& cell=galaxy.sectors[id];
    return zoneColor(cell.owner>=2?cell.owner:cell.threat);
  }
  void paintGalaxyGrid(Arduino_GFX& g,int px,int py,int step) {
    constexpr int grid=MpadPanelLink::galaxyGrid;
    if (!galaxy.count) {
      label(g,px+12,py+20,1,muted,"CARTE EN ATTENTE");
      return;
    }
    for (int y=0;y<grid;++y) {
      for (int x=0;x<grid;) {
        const auto id=galaxy.cells[y*grid+x];
        int end=x+1;
        while (end<grid && id==galaxy.cells[y*grid+end]) ++end;
        if (id<galaxy.count) {
          g.fillRect(px+x*step,py+y*step,(end-x)*step,step,cellColor(id));
          if (step>=4) g.drawFastVLine(px+x*step,py+y*step,step,darkSteel);
        }
        x=end;
      }
    }
    if (step>=4) {
      for (int y=1;y<grid;++y) for (int x=0;x<grid;++x) {
        const auto id=galaxy.cells[y*grid+x];
        if (id<galaxy.count && id!=galaxy.cells[(y-1)*grid+x])
          g.drawFastHLine(px+x*step,py+y*step,step,darkSteel);
      }
    }
    const int centerX=px+grid*step/2,centerY=py+grid*step/2;
    g.fillCircle(centerX,centerY,step>=4?5:3,white);
    if (step>=4) {
      g.drawCircle(centerX,centerY,8,gold);
      g.fillRect(centerX-35,centerY+13,70,10,bg);
      label(g,centerX-33,centerY+14,1,white,"SUPER-TERRE");
    }
  }
  static constexpr int rankTop=387, rankHeight=19;
  static void compactCount(char* out,size_t size,uint32_t count) {
    if(count<1000) snprintf(out,size,"%lu",(unsigned long)count);
    else {
      const uint32_t tenths=(count+50)/100;
      if (tenths>=1000) snprintf(out,size,"%lu k",(unsigned long)((count+500)/1000));
      else snprintf(out,size,"%lu,%lu k",(unsigned long)(tenths/10),(unsigned long)(tenths%10));
    }
  }
  void paintRankings(Arduino_GFX& g) {
    label(g,19,375,1,gold,"PLANETES LES PLUS PEUPLEES");
    bool hasRanks=false;
    for (int i=0;i<3;++i) {
      const auto& p=galaxy.ranked[i];
      if (!p.players || p.players==UINT32_MAX || p.sector>=galaxy.count) continue;
      hasRanks=true;
      const int y=rankTop+i*rankHeight;
      g.fillRect(18,y,284,rankHeight-1,i%2?surface:MpadTheme::blue);
      g.drawFastHLine(18,y,284,line);
      char number[16];
      snprintf(number,sizeof(number),"%d",i+1);
      label(g,22,y+6,1,gold,number);
      char name[21]; snprintf(name,sizeof(name),"%.20s",p.name);
      label(g,41,y+6,1,white,name);
      compactCount(number,sizeof(number),p.players);
      label(g,279-int(strlen(number))*6,y+6,1,white,number);
      label(g,291,y+6,1,gold,">");
    }
    if (!hasRanks) label(g,19,400,1,muted,"AUCUNE DONNEE D'AFFLUENCE");
  }

  void paintGalaxy(Arduino_GFX& g) {
    MpadTheme::heading(g,19,53,2,white,"GALAXIE");
    label(g,19,72,1,muted,"CONTROLE DE SUPER-TERRE PAR SECTEUR (%)");
    paintGalaxyGrid(g,16,85,6);
    int markedX[18],markedY[18],marked=0;
    for (int i=0;i<galaxy.count && marked<18;++i) {
      const auto& cell=galaxy.sectors[i];
      if (!cell.fronts || !cell.count) continue;
      const int x=16+int(cell.x)*287/255,y=85+int(cell.y)*287/255;
      if (abs(x-160)<46 && abs(y-238)<22) continue;
      bool fits=x>=31 && x<290 && y>=94 && y<366;
      for (int j=0;j<marked;++j) if (abs(markedX[j]-x)<29 && abs(markedY[j]-y)<13) fits=false;
      if (!fits) continue;
      char number[8];snprintf(number,sizeof(number),"%u%%",unsigned(cell.humans)*100u/cell.count);
      g.fillRect(x-13,y-4,27,9,bg);
      label(g,x-int(strlen(number))*3,y-3,1,white,number);
      markedX[marked]=x;markedY[marked++]=y;
    }
    paintRankings(g);
  }
  void paintSector(Arduino_GFX& g) {
    if (sector>=galaxy.count) return;
    const auto& cell=galaxy.sectors[sector];
    char heading[24];snprintf(heading,sizeof(heading),"%.23s",cell.name);
    MpadTheme::heading(g,19,53,2,white,heading);
    char summary[48];
    snprintf(summary,sizeof(summary),"SUPER-TERRE %u/%u  |  %u FRONTS",cell.humans,cell.count,cell.fronts);
    label(g,19,77,1,gold,summary);
    if (cell.progress<=100) {
      snprintf(summary,sizeof(summary),"AVANCEMENT MOY. DES FRONTS : %u%%",cell.progress);
      label(g,19,92,1,muted,summary);
    }
    box(g,17,110,286,254,line);
    g.fillRect(22,116,276,242,bg);
    for (int i=0;i<73;++i) g.drawPixel(24+(i*79+19)%272,119+(i*43+11)%236,corner);
    if (snapshot.sector!=sector) {
      label(g,78,217,1,muted,"CHARGEMENT DES PLANETES");
      return;
    }
    const MpadPanelLink::MapPlanet* inspected=nullptr;
    uint32_t inspectedPlayers=UINT32_MAX;
    for (int i=0;i<snapshot.count;++i) {
      const auto& p=snapshot.points[i];
      const int x=sectorX(p.x),y=sectorY(p.y);
      const uint32_t players=snapshot.players[i];
      if(p.id==focused) { inspected=&p; inspectedPlayers=players; }
      const int radius=players==UINT32_MAX || players<100?4:players<1000?6:players<5000?8:10;
      g.fillCircle(x,y,radius,factionColor(p.kind>>2));
      if ((p.kind&3) || p.id==focused || p.id==snapshot.selected)
        g.drawCircle(x,y,radius+2,p.id==snapshot.selected?green:p.id==focused?white:gold);
    }
    if (inspected) {
      label(g,19,376,2,white,inspected->name);
      if (inspectedPlayers!=UINT32_MAX) {
        snprintf(summary,sizeof(summary),"%lu JOUEURS",(unsigned long)inspectedPlayers);
        label(g,19,399,1,white,summary);
      }
      if (inspected->progress<=100) {
        snprintf(summary,sizeof(summary),"%u%%",inspected->progress);
        label(g,131,399,1,gold,summary);
      }
      if (inspected->id==snapshot.selected) label(g,190,399,1,green,"PLANETE ACTIVE");
      else { box(g,93,416,134,27,gold);label(g,121,426,1,gold,"SELECTIONNER"); }
    } else label(g,19,380,1,muted,snapshot.count?"TOUCHE UNE PLANETE":"AUCUNE PLANETE REPERTORIEE");
    if (snapshot.page>0) {box(g,18,416,48,27,line);label(g,39,426,1,white,"<");}
    if (snapshot.page+1<snapshot.pages) {box(g,254,416,48,27,line);label(g,275,426,1,white,">");}
  }
  void mapTouch(int x,int y,uint8_t& action,uint16_t& a,uint16_t& b) {
    if (view==galactic && x>=18 && x<302 && y>=rankTop && y<rankTop+3*rankHeight) {
      const auto& p=galaxy.ranked[(y-rankTop)/rankHeight];
      if (!p.players || p.players==UINT32_MAX || p.sector>=galaxy.count) return;
      sector=p.sector;view=sectorView;focused=none;locatingPlanet=p.id;
      action=82;a=sector;b=p.id;redraw=true;
      return;
    }
    if (view==galactic && x>=16 && x<304 && y>=85 && y<373) {
      constexpr int grid=MpadPanelLink::galaxyGrid;
      const auto id=galaxy.cells[((y-85)/6)*grid+(x-16)/6];
      if (id<galaxy.count) { sector=id;view=sectorView;focused=none;locatingPlanet=none;action=80;a=id;redraw=true; }
      return;
    }
    if (view!=sectorView || snapshot.sector!=sector) return;
    if (y>=416 && y<443) {
      if (x>=18 && x<66 && snapshot.page>0) {action=13;a=0;}
      else if (x>=254 && x<302 && snapshot.page+1<snapshot.pages) {action=13;a=1;}
      else if (x>=93 && x<227 && focused!=none && focused!=snapshot.selected) {action=11;a=focused;pendingPlanet=focused;}
    } else if (x>=17 && x<303 && y>=110 && y<364) {
      int distance=23*23+1,otherDistance=12*12+1;
      uint16_t nearest=none,other=none;
      for (int i=0;i<snapshot.count;++i) {
        const auto& p=snapshot.points[i];
        const int dx=x-sectorX(p.x),dy=y-sectorY(p.y),d=dx*dx+dy*dy;
        if (d<distance) {distance=d;nearest=p.id;}
        if (p.id!=focused && d<otherDistance) {otherDistance=d;other=p.id;}
      }
      focused=nearest==focused && other!=none?other:nearest;
      redraw=true;
    }
  }

  void paintTabs(Arduino_GFX& g) {
    const char* names[]={"GALAXIE","PLANETE","SLOTS","RAPPORT"};
    const int activeTab=view==reportView?3:view==planetView?1:view==slotsView?2:0;
    const int width=showReportTab?72:96;
    for (int i=0;i<(showReportTab?4:3);++i) {
      const int x=18+width*i;
      box(g,x,449,width-4,24,i==activeTab?gold:line);
      if (i==activeTab) g.fillRect(x+8,469,width-20,2,gold);
      label(g,x+(width-4)/2-int(strlen(names[i]))*3,458,1,i==activeTab?gold:white,names[i]);
    }
  }
  static const char* factionName(uint8_t faction) {
    const char* names[]={"INCONNU","SUPER-TERRE","TERMINIDES","AUTOMATONS","ILLUMINISTES"};
    return names[faction<=4?faction:0];
  }
  void paintPlanet(Arduino_GFX& g) {
    MpadTheme::heading(g,19,53,2,white,"PLANETE ACTIVE");
    if (snapshot.selected==none) {
      MpadHelldiverArt::draw(g,130,128,61,44,MpadHelldiverArt::world,bg);
      label(g,74,208,2,white,"AUCUNE PLANETE");
      label(g,37,248,1,muted,"Choisis une planete dans la galaxie.");
      box(g,55,364,210,42,gold);label(g,110,382,1,gold,"OUVRIR LA GALAXIE");
      return;
    }
    const auto& p=snapshot.selectedPlanet;
    label(g,19,85,2,white,snapshot.planet);
    char info[45];
    if (p.sectorName[0]) {
      snprintf(info,sizeof(info),"SECTEUR %s",p.sectorName);
      label(g,19,114,1,muted,info);
    }
    MpadHelldiverArt::draw(g,226,122,61,44,MpadHelldiverArt::world,bg);
    box(g,18,168,284,50,line);
    label(g,31,179,1,muted,"CONTROLE");
    label(g,31,196,2,factionColor(p.owner),factionName(p.owner));
    if (p.threat>=2) {
      snprintf(info,sizeof(info),"ATTAQUE : %s",factionName(p.threat));
      label(g,25,228,1,factionColor(p.threat),info);
    }
    box(g,18,247,284,61,p.progress<=100?gold:line);
    label(g,31,259,1,muted,p.threat>=2?"DEFENSE":p.owner>=2?"LIBERATION":"CAMPAGNE");
    if (p.progress<=100) {
      snprintf(info,sizeof(info),"%u%%",unsigned(p.progress));
      label(g,243,258,1,gold,info);
      g.drawRect(31,281,256,11,steel);
      if (p.progress) g.fillRect(33,283,252*int(p.progress)/100,7,gold);
    } else label(g,31,282,1,white,"AVANCEMENT INDISPONIBLE");
    if (p.players!=UINT32_MAX) {
      snprintf(info,sizeof(info),"%lu HELLDIVERS SUR PLACE",(unsigned long)p.players);
      label(g,25,325,1,white,info);
    }
    box(g,55,364,210,42,gold);
    label(g,97,382,1,gold,p.sector<galaxy.count?"VOIR DANS LA GALAXIE":"OUVRIR LA GALAXIE");
  }
  void paintExit(Arduino_GFX& g) {
    MpadTheme::frame(g,12,146,296,187,true);
    label(g,36,173,2,white,"QUITTER HELLDIVERS ?");
    label(g,36,215,1,muted,"Revenir a l'ecran principal du M'PAD.");
    box(g,35,261,118,46,line);label(g,74,280,1,white,"RESTER");
    box(g,167,261,118,46,gold);label(g,204,280,1,gold,"QUITTER");
  }
  static int slotX(int index) {
    return index<4?18+(index%2)*147:18+(index-4)*96;
  }
  static int slotY(int index) { return 274+(index<4?index/2:2)*58; }
  static int slotWidth(int index) { return index<4?137:92; }
  static int slotAt(int x,int y) {
    for (int index=0;index<7;++index)
      if (x>=slotX(index) && x<slotX(index)+slotWidth(index) &&
          y>=slotY(index) && y<slotY(index)+52) return index;
    return -1;
  }
  void paintMission(Arduino_GFX& g,File& icons) {
    MpadTheme::frame(g,2,38,316,212,true);
    MpadTheme::frame(g,2,253,316,225,true);
    MpadHelldiverArt::draw(g,19,45,55,43,MpadHelldiverArt::earth,bg);
    MpadHelldiverArt::draw(g,245,45,61,44,MpadHelldiverArt::world,bg);
    label(g,85,49,2,white,"CARTE");
    label(g,85,65,2,white,"GALACTIQUE");
    label(g,85,83,1,gold,snapshot.selected==none?"CHOISIR UNE PLANETE":snapshot.planet);
    box(g,17,93,286,150,line);
    paintGalaxyGrid(g,27,101,2);
    label(g,139,112,1,gold,"FRONTS GALACTIQUES");
    const char* names[]={"TERMINIDES","AUTOMATONS","ILLUMINISTES"};
    for (int i=0;i<3;++i) {
      char total[25];snprintf(total,sizeof(total),"%s  %u",names[i],unsigned(galaxy.factionTotals[i]));
      label(g,139,136+i*19,1,factionColor(i+2),total);
    }
    box(g,76,210,168,24,gold);label(g,105,219,1,gold,"OUVRIR LA CARTE  >");
    g.fillRect(20,257,105,14,gold);
    g.fillTriangle(125,257,137,257,125,270,gold);
    label(g,27,260,1,bg,"STRATAGEMES");
    for (int i=0;i<7;++i) {
      const int x=slotX(i),y=slotY(i),w=slotWidth(i);
      const bool bonus=i>=4;
      const auto& slot=snapshot.slots[i];
      box(g,x,y,w,52,bonus?gold:line);
      char title[19];
      snprintf(title,sizeof(title),bonus?"BONUS %d":"EQUIPEMENT %d",bonus?i-3:i+1);
      const int item=findItem(slot);
      if (item>=0) {
        const auto* name=MpadStratagemCatalog::items[item].name;
        if (bonus) {
          paintIcon(g,icons,x+(w-32)/2,y+4,item);
          nameLines(g,x+5,y+35,name,13,gold,8);
        } else {
          paintIcon(g,icons,x+8,y+10,item);
          nameLines(g,x+46,y+15,name,14,white);
        }
      } else {
        label(g,x+8,y+12,1,bonus?gold:white,title);
        label(g,x+8,y+30,1,muted,slot.length?"PERSONNALISE":"APPUI LONG");
      }
    }
    paintFeedback(g);
  }
  void paintFeedback(Arduino_GFX& g) {
    g.fillRect(16,235,288,11,bg);
    label(g,18,237,1,message?gold:muted,message?message:"APPUI LONG POUR MODIFIER UN SLOT");
  }
  void paintCatalog(Arduino_GFX& g,File& icons) {
    label(g,20,50,2,white,editor<4?"EQUIPEMENT":"BONUS PLANETE");
    if (!filter) {
      label(g,22,76,1,muted,"CHOISIS UNE CATEGORIE");
      for (int row=0;row<categoryCount;++row) {
        const int group=categoryAt(row),y=93+row*42;
        const int quantity=countItems(group);
        const uint16_t accent=categoryColor(group);
        box(g,18,y,284,38,accent);
        g.fillRect(29,y+13,4,12,accent);
        label(g,43,y+15,1,quantity?white:muted,categoryNames[group]);
        char count[8];snprintf(count,sizeof(count),"%d",quantity);
        label(g,258-int(strlen(count))*6,y+15,1,muted,count);
        if (quantity) label(g,278,y+15,1,accent,">");
      }
      paintClearSlot(g);
      return;
    }
    const auto* name=categoryNames[filter];
    box(g,18,71,284,22,categoryColor(filter));
    label(g,30,78,1,muted,"< CATEGORIES");
    label(g,288-int(strlen(name))*6,78,1,categoryColor(filter),name);
    for (int row=0;row<pageSize;++row) {
      const int index=itemAt(row);
      if (index<0) break;
      const auto& item=MpadStratagemCatalog::items[index];
      const int y=98+row*50;
      box(g,18,y,284,46,index==selectedCatalog?gold:line);
      paintIcon(g,icons,29,y+7,index);
      nameLines(g,74,y+13,item.name,35,white);
    }
    if (catalogPage>0) {box(g,18,404,58,27,line);label(g,43,414,1,white,"<");}
    if (catalogPage+1<pages()) {box(g,244,404,58,27,line);label(g,269,414,1,white,">");}
    char page[20];snprintf(page,sizeof(page),"PAGE %d / %d",catalogPage+1,pages());
    label(g,160-int(strlen(page))*3,414,1,muted,page);
    paintClearSlot(g);
  }
  void paintClearSlot(Arduino_GFX& g) {
    if (snapshot.slots[editor].length) {
      box(g,29,443,262,25,line);label(g,121,452,1,white,"VIDER LE SLOT");
    }
  }
  void catalogTouch(int x,int y,uint8_t& action,uint16_t& a,uint16_t& b) {
    if (!filter && x>=18 && x<302 && y>=93 && y<93+categoryCount*42 && (y-93)%42<38) {
      const int group=categoryAt((y-93)/42);
      if (countItems(group)) {filter=group;catalogPage=0;redraw=true;}
    } else if (filter && x>=18 && x<302 && y>=71 && y<93) {
      filter=0;redraw=true;
    } else if (filter && y>=404 && y<431) {
      if (x>=18 && x<76) changePage(-1);
      if (x>=244 && x<302) changePage(1);
    } else {
      const uint16_t planet=editor>=4?snapshot.selected:0;
      if (planet==none) return;
      if (x>=29 && x<291 && y>=443 && y<468 && snapshot.slots[editor].length) {
        action=64+editor;a=0;b=planet;
      } else if (filter && x>=18 && x<302 && y>=98 && y<398 && (y-98)%50<46) {
        const int index=itemAt((y-98)/50);
        if (index<0) return;
        action=30+editor;a=MpadStratagemCatalog::items[index].id;b=planet;
      } else return;
      editor=-1;redraw=true;
    }
  }
};
