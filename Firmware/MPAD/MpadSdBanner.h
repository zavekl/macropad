#pragma once
#include <Arduino_GFX_Library.h>
#include <SD.h>
#include <esp_random.h>
#include "MpadBanner.h"

// Les fichiers MPB1 ont une durée fixe. MPB2 indexe la durée et les images de chaque clip.
class MpadSdBanner {
 public:
  static constexpr char path[]="/animations/helldiver.mpa";

  void setCardMounted(bool ready) {
    mounted=ready;
    pause();
    unavailable=false;
  }

  void pause() {
    if (file) {
      digitalWrite(lcdCs,HIGH);
      file.close();
      digitalWrite(sdCs,HIGH);
    }
    row=height;
  }

  bool update(Arduino_GFX& display, uint32_t now, bool redraw) {
    if (!mounted || unavailable || (!file && !open(now))) return false;
    if (redraw) {
      if (!seek(offset+sizeof(palette)+uint32_t(frame)*frameBytes())) return fail();
      row=0;
      fullFrame=true;
    }
    if (row==height) {
      if (uint32_t(now-nextFrame)>=0x80000000u) return true;
      if (++frame==frames && !selectScene((scene+1)%count)) return fail();
      nextFrame=now+interval;
      row=0;
    }

    const size_t bandBytes=sourceWidth*bandRows/2;
    if (!read(packed,bandBytes)) return fail();
    uint8_t* old=previous+row*sourceWidth/2;
    if (fullFrame || memcmp(packed,old,bandBytes)) {
      for (int line=0;line<bandRows;++line) {
        for (int x=0;x<width;++x) {
          const int sx=sourceWidth==width?x:x*sourceWidth/width;
          const uint8_t nibble=packed[(line*sourceWidth+sx)/2];
          const int dx=x-MpadBanner::statusX,dy=row+line-MpadBanner::statusY;
          const int distance=dx*dx+dy*dy;
          pixels[line*width+x]=distance<=9?MpadTheme::green:distance<=20?MpadTheme::ink:
                              palette[sx&1?nibble&15:nibble>>4];
        }
      }
      display.draw16bitRGBBitmap(MpadBanner::left,MpadBanner::top+row,pixels,width,bandRows);
      memcpy(old,packed,bandBytes);
    }
    row+=bandRows;
    if (row==height) fullFrame=false;
    return true;
  }

 private:
  static constexpr int width=MpadBanner::width,height=MpadBanner::height,bandRows=4;
  static constexpr uint8_t lcdCs=21,sdCs=11;
  static constexpr uint32_t headerSize=16,indexSize=8;
  File file;
  bool mounted=false,unavailable=false,fullFrame=false,indexed=false;
  uint16_t sourceWidth=0,frames=0,interval=0,count=0,frame=0,scene=0;
  uint32_t offset=0;
  int row=height;
  uint32_t nextFrame=0;
  uint8_t packed[width*bandRows/2],previous[width*height/2];
  uint16_t palette[16],pixels[width*bandRows];

  static uint16_t le16(const uint8_t* bytes) {
    return bytes[0] | (uint16_t(bytes[1])<<8);
  }

  uint32_t frameBytes() const { return uint32_t(sourceWidth)*height/2; }

  bool read(uint8_t* buffer,size_t size) {
    digitalWrite(lcdCs,HIGH);
    const auto amount=file.read(buffer,size);
    digitalWrite(sdCs,HIGH);
    return amount==size;
  }

  bool seek(uint32_t position) {
    digitalWrite(lcdCs,HIGH);
    const bool ready=file.seek(position);
    digitalWrite(sdCs,HIGH);
    return ready;
  }

  bool open(uint32_t now) {
    digitalWrite(lcdCs,HIGH);
    file=SD.open(path,FILE_READ);
    digitalWrite(sdCs,HIGH);
    uint8_t header[headerSize];
    if (!file || !read(header,sizeof(header))) return fail();
    indexed=!memcmp(header,"MPB2",4);
    if (!indexed && memcmp(header,"MPB1",4)) return fail();
    sourceWidth=le16(header+4);
    if (sourceWidth!=(indexed?width:240) || le16(header+6)!=height) return fail();
    frames=le16(header+8);
    interval=le16(header+10);
    count=le16(header+12);
    if (!count || count>1024) return fail();
    if (indexed) {
      if (file.size()<headerSize+uint32_t(count)*indexSize) return fail();
    } else if (!validTiming() ||
               file.size()!=headerSize+uint64_t(count)*(sizeof(palette)+uint64_t(frames)*frameBytes())) {
      return fail();
    }
    if (!selectScene(esp_random()%count)) return fail();
    nextFrame=now+interval;
    Serial.printf("Bandeau microSD : %u scenes\n",unsigned(count));
    return true;
  }

  bool validTiming() const {
    return frames && frames<=96 && interval>=60 && interval<=500;
  }

  bool selectScene(uint16_t index) {
    if (indexed) {
      uint8_t entry[indexSize];
      const uint32_t dataOffset=headerSize+uint32_t(count)*indexSize;
      if (!seek(headerSize+uint32_t(index)*indexSize) || !read(entry,sizeof(entry))) return false;
      offset=le16(entry) | (uint32_t(le16(entry+2))<<16);
      frames=le16(entry+4);
      interval=le16(entry+6);
      if (!validTiming() || offset<dataOffset ||
          uint64_t(offset)+sizeof(palette)+uint64_t(frames)*frameBytes()>file.size()) return false;
    } else {
      offset=headerSize+uint32_t(index)*(sizeof(palette)+uint32_t(frames)*frameBytes());
    }
    uint8_t colors[sizeof(palette)];
    if (!seek(offset) || !read(colors,sizeof(colors))) return false;
    for (size_t i=0;i<16;++i) palette[i]=le16(colors+i*2);
    frame=0;
    scene=index;
    row=0;
    fullFrame=true;
    return true;
  }

  bool fail() {
    pause();
    unavailable=true;
    return false;
  }
};
