#pragma once
#include <Arduino_GFX_Library.h>
#include <esp_random.h>
#include "MpadTheme.h"

class MpadBanner {
 public:
  static constexpr int left=0, top=4, width=320, height=48;
  static constexpr int statusX=306,statusY=10;

  void update(Arduino_GFX& display, uint32_t now, bool redraw) {
    if (!initialized) {
      canvas.begin();
      scene=esp_random()%sceneCount;
      started=now;
      initialized=true;
    }
    if (!canvas.getFramebuffer()) return;
    const uint32_t age=now-started;
    if (age>=sceneDuration) {
      // Un pas premier avec 10 fait jouer chaque scène avant de revenir au début.
      scene=(scene+3*(age/sceneDuration))%sceneCount;
      started+=age/sceneDuration*sceneDuration;
    }
    const int frame=(now-started)/frameDuration;
    if (!redraw && frame==previousFrame && scene==previousScene) return;
    const bool fullFrame=redraw || previousFrame<0;
    previousFrame=frame;
    previousScene=scene;
    render(frame);
    canvas.fillCircle(statusX/2,statusY/2,2,MpadTheme::ink);
    canvas.fillCircle(statusX/2,statusY/2,1,MpadTheme::green);
    present(display,fullFrame);
  }

 private:
  static constexpr int columns=width/2, rows=height/2, ground=22;
  static constexpr uint32_t frameDuration=110, sceneDuration=32*frameDuration;
  static constexpr uint16_t sky=0x092D, haze=0x19D1, ridge=0x1190, soil=0x190B;
  static constexpr uint16_t outline=0x0842, armor=0x630C, armorLight=0x9CCF;
  static constexpr uint16_t visor=0x85BE, bugShell=0xA368, bugLight=0xE56C, bugLimb=0x6A03;
  enum Scene : uint8_t {
    patrol, sprint, firstShot, ambush, leap, retreat, relief, heavy, crossfire, surprise, sceneCount
  };
  enum Pose : uint8_t { walk, jog, fire, airborne, fallen };
  Arduino_Canvas canvas{columns,rows,nullptr};
  uint16_t strip[width*4];
  uint16_t previous[columns*rows];
  uint32_t started=0;
  bool initialized=false;
  int previousFrame=-1;
  int previousScene=-1;
  uint8_t scene=patrol;

  void render(int frame) {
    landscape(frame);
    switch (scene) {
      case patrol:
        marine(5+3*frame,ground,walk,frame);
        break;
      case sprint:
        marine(4+4*frame,ground,jog,frame);
        break;
      case firstShot:
        marine(min(28,5+2*frame),ground,frame>=13?fire:walk,frame);
        terminid(max(67,108-3*frame),ground,frame,false,frame>=19);
        if (frame==14 || frame==17) shot(43,max(67,108-3*frame),ground-13);
        break;
      case ambush:
        marine(min(46,8+3*frame),ground,frame>=17?fallen:walk,frame);
        terminid(max(52,115-4*frame),ground-(frame>=13 && frame<17?3:0),frame);
        break;
      case leap: {
        const int lift=frame>=11 && frame<=19?8-abs(15-frame)*2:0;
        marine(5+3*frame,ground-lift,lift?airborne:jog,frame);
        terminid(111-4*frame,ground,frame);
        break;
      }
      case retreat:
        marine(frame<10?18+3*frame:68-2*frame,ground,jog,frame,frame<10?1:-1);
        terminid(112-3*frame,ground,frame);
        break;
      case relief:
        marine(5+2*frame,ground,walk,frame);
        marine(28+2*frame,ground,jog,frame+2);
        break;
      case heavy:
        marine(min(37,6+3*frame),ground,frame>=12?fire:walk,frame);
        terminid(frame<18?118-3*frame:64+max(0,frame-24)*2,ground,frame,true,frame>=24);
        if (frame==17 || frame==22) shot(52,frame>=22?64:67,ground-13);
        break;
      case crossfire:
        marine(min(26,3+3*frame),ground,frame>=12?fire:walk,frame);
        marine(min(44,14+3*frame),ground,frame>=15?fire:walk,frame+1);
        terminid(max(67,117-3*frame),ground,frame,false,frame>=20);
        if (frame==14 || frame==18) shot(59,max(67,117-3*frame),ground-13);
        break;
      case surprise:
        marine(min(72,10+3*frame),ground,frame>=22?fallen:walk,frame);
        terminid(min(65,5+5*max(0,frame-10)),ground-(frame>=19 && frame<22?4:0),frame,false,false,-1);
        break;
    }
  }

  void landscape(int frame) {
    canvas.fillScreen(sky);
    canvas.fillRect(0,12,columns,9,haze);
    canvas.fillCircle(126,5,4,0xF5C9);
    canvas.fillTriangle(0,19,12,9,38,19,ridge);
    canvas.fillTriangle(20,19,43,11,65,19,ridge);
    canvas.fillTriangle(49,19,76,8,105,19,ridge);
    canvas.fillTriangle(90,19,112,12,140,19,ridge);
    canvas.fillTriangle(126,19,146,11,159,19,ridge);
    canvas.fillRect(0,ground,columns,2,soil);
    canvas.drawFastHLine(0,ground,columns,0x52CA);
    for (int i=0;i<6;++i) {
      const int x=(i*23+4+columns-frame)%columns;
      canvas.drawPixel(x,23,0x9BCB);
    }
  }

  void marine(int x,int feet,Pose pose,int frame,int direction=1) {
    const auto at=[x,direction](int offset,int size=1) {
      return direction>0?x+offset:x-offset-size+1;
    };
    if (pose==fallen) {
      canvas.fillRect(x-7,feet-4,17,4,outline);
      canvas.drawFastHLine(x-6,feet-4,14,armorLight);
      canvas.fillRect(x+8,feet-5,5,4,visor);
      canvas.drawFastHLine(x-2,feet-2,6,MpadTheme::gold);
      return;
    }
    const bool running=pose==jog;
    const bool moving=pose==walk || running;
    const int cadence=running?frame:frame/2;
    constexpr int steps[]={-3,-1,2,3,1,-2};
    const int stride=moving?steps[cadence%6]:pose==airborne?3:1;
    const int head=feet-21+(moving && cadence%3==1?1:0);
    const int hip=head+13;
    canvas.fillTriangle(at(-3),head+7,at(-1),hip,at(running?-11:-8),feet-2,outline);
    canvas.drawLine(at(-3),head+8,at(running?-10:-7),feet-3,0x6A46);

    canvas.drawLine(at(1),hip,at(-stride),feet-2,outline);
    canvas.drawLine(at(3),hip,at(stride+3),feet-2,armorLight);
    canvas.drawFastHLine(at(-stride-1,4),feet-1,4,outline);
    canvas.drawFastHLine(at(stride+2,4),feet-1,4,armor);

    canvas.fillRoundRect(at(-3,10),head+6,10,9,2,outline);
    canvas.fillRect(at(-1,6),head+7,6,6,armor);
    canvas.drawFastHLine(at(-2,6),head+7,6,armorLight);
    canvas.drawFastHLine(at(-1,5),head+12,5,MpadTheme::gold);
    canvas.fillRoundRect(at(-1,8),head,8,7,2,outline);
    canvas.fillRect(at(0,5),head+1,5,2,armorLight);
    canvas.drawFastHLine(at(0,3),head,3,MpadTheme::gold);
    canvas.fillRect(at(3,4),head+3,4,2,visor);
    canvas.fillRect(at(2,7),head+9,7,3,armorLight);
    canvas.drawFastHLine(at(6,10),head+8,10,outline);
    canvas.drawFastHLine(at(7,8),head+9,8,0xBDF2);
    canvas.drawPixel(at(14),head+9,MpadTheme::gold);
  }

  void terminid(int x,int feet,int frame,bool large=false,bool down=false,int direction=1) {
    const auto at=[x,direction](int offset,int size=1) {
      return direction>0?x+offset:x-offset-size+1;
    };
    const int body=large?15:11;
    const int shellY=feet-(down?4:large?13:9);
    const int gait=down?0:frame%3-1;
    if (!down) {
      for (int i=0;i<3;++i) {
        const int base=2+i*4;
        const int foot=base+(i-1)*3+gait*(i==1?-2:2);
        canvas.drawLine(at(base),shellY+4,at(foot),feet-2,bugLight);
        canvas.drawLine(at(foot),feet-2,at(foot+2),feet-1,bugLimb);
      }
    }
    canvas.fillRoundRect(at(0,body),shellY,body,down?4:7,2,bugShell);
    canvas.drawFastHLine(at(2,body-4),shellY,body-4,bugLight);
    if (!down) {
      canvas.fillTriangle(at(-4),shellY-1,at(0),shellY+2,at(-1),shellY+5,bugLight);
      canvas.drawPixel(at(-1),shellY+3,0xF9A4);
      canvas.drawLine(at(1),shellY+4,at(-5),shellY+7,bugLimb);
      canvas.drawLine(at(-5),shellY+7,at(-8),shellY+5,bugLight);
    }
  }

  void shot(int from,int to,int y) {
    canvas.drawFastHLine(from+1,y,max(2,to-from),MpadTheme::gold);
    canvas.drawFastVLine(from,y-2,5,MpadTheme::white);
    canvas.drawPixel(to,y+2,bugLight);
  }

  void present(Arduino_GFX& display,bool fullFrame) {
    const uint16_t* pixels=canvas.getFramebuffer();
    for (int y=0;y<rows;y+=2) {
      const auto* band=pixels+y*columns;
      auto* old=previous+y*columns;
      int first=0,last=columns-1;
      if (!fullFrame) {
        while (first<columns && band[first]==old[first] &&
               band[columns+first]==old[columns+first]) ++first;
        if (first==columns) continue;
        while (last>first && band[last]==old[last] &&
               band[columns+last]==old[columns+last]) --last;
      }
      const int span=(last-first+1)*2;
      for (int line=0;line<2;++line) {
        uint16_t* expanded=strip+line*span*2;
        for (int x=first;x<=last;++x) {
          const uint16_t color=band[line*columns+x];
          const int offset=2*(x-first);
          expanded[offset]=expanded[offset+1]=color;
        }
        memcpy(expanded+span,expanded,span*sizeof(uint16_t));
      }
      display.draw16bitRGBBitmap(left+2*first,top+2*y,strip,span,4);
      memcpy(old,band,2*columns*sizeof(uint16_t));
    }
  }
};
