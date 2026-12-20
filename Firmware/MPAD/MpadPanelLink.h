#pragma once
#include <Arduino.h>
#include <freertos/FreeRTOS.h>
#include "MpadLighting.h"

class MpadPanelLink {
 public:
  struct __attribute__((packed)) State {
    uint8_t flags, capabilities, transform, rotationSeconds;
    uint16_t xMin, xMax, yMin, yMax;
    uint32_t position, duration;
    uint8_t progress;
    char title[33], artist[29], card[33], detail[49], footer[29], objectives[96];
    uint16_t briefingId,titleId;
  };
  static_assert(offsetof(State, objectives) == 194, "Format BLE v1");
  static constexpr uint8_t avatarSlots=12, avatarSize=34, largestAvatar=68;
  static constexpr size_t avatarCapacity=avatarSlots*avatarSize*avatarSize, maxBriefing=2047, maxMediaTitle=255;
  static constexpr size_t maxQuote=512;
  static_assert(3*largestAvatar*largestAvatar<=avatarCapacity);
  struct __attribute__((packed)) Discord {
    uint8_t status, generation, shortcut, size;
    uint16_t count;
    char initials[avatarSlots];
  };

  struct __attribute__((packed)) LoadoutSlot { uint32_t code; uint8_t length; uint16_t catalogId; };
  struct __attribute__((packed)) MapPlanet {
    uint16_t id;
    uint8_t x,y,kind,progress;
    char name[21];
  };
  struct __attribute__((packed)) SelectedPlanet {
    uint8_t sector,kind,owner,threat,progress;
    uint32_t players;
    char sectorName[25];
  };
  struct __attribute__((packed)) Helldiver {
    uint8_t page,pages,count;
    uint16_t selected;
    char planet[25];
    LoadoutSlot slots[7];
    MapPlanet points[8];
    uint8_t sector;
    SelectedPlanet selectedPlanet;
    uint32_t players[8];
  };
  static_assert(sizeof(Helldiver)==362,"Format BLE Helldivers");

  static constexpr int sectorCapacity=80, galaxyGrid=48;
  struct __attribute__((packed)) GalaxySector {
    uint8_t x,y,owner,threat,count,humans,fronts,progress;
    char name[25];
  };
  struct __attribute__((packed)) RankedPlanet {
    uint16_t id;
    uint8_t sector;
    uint32_t players;
    char name[21];
  };
  struct __attribute__((packed)) Galaxy {
    uint8_t count;
    uint16_t factionTotals[3];
    GalaxySector sectors[sectorCapacity];
    uint8_t cells[galaxyGrid*galaxyGrid];
    RankedPlanet ranked[3];
  };
  static_assert(sizeof(Galaxy)==5035,"Format BLE Galaxie");

  struct Lighting { uint8_t sequence; MpadLighting::Settings settings; };

  void reset() {
    portENTER_CRITICAL(&lock);
    pending = false;
    lightingPending=false;
    confirmation = 0;
    discordPending = false;
    discord = {};
    avatarReady=avatarChanged=0;
    briefLength=briefReceived=0;
    titleLength=titleReceived=0;
    quoteLength=quoteReceived=0;
    diverPending=false; diverOffset=0;
    galaxyPending=false;galaxyOffset=0;
    next = 0;
    ++epoch;
    portEXIT_CRITICAL(&lock);
  }

  void receive(const uint8_t* bytes, size_t length, uint32_t now) {
    if (length==9 && bytes[0]==0xDE && bytes[1]==1) {
      Lighting value{bytes[2],{bytes[3],bytes[4],bytes[5],bytes[6],bytes[7],bytes[8]}};
      portENTER_CRITICAL(&lock);
      lighting=value;
      lightingPending=true;
      portEXIT_CRITICAL(&lock);
      return;
    }
    if (length==20 && bytes[0]==0xD6 && bytes[1]>=1 && bytes[1]<=4 && bytes[2]<=6) {
      Discord value{};
      value.status=bytes[2];
      if (bytes[1]>=2) {
        value.generation=bytes[3]; value.count=bytes[4]; value.shortcut=bytes[5]==1;
        if(bytes[1]==4) value.count|=uint16_t(bytes[18])<<8;
        value.size=bytes[1]==4?discordSize(value.count):avatarSize;
        const int slots=bytes[1]==2 ? 5 : avatarSlots;
        for (int i=0;i<slots;++i) {
          const char c=bytes[6+i*(bytes[1]==2?2:1)];
          if (c && (c<32 || c>126)) return;
          value.initials[i]=c;
        }
      }
      portENTER_CRITICAL(&lock);
      if (value.generation!=discord.generation || value.count!=discord.count || value.size!=discord.size ||
          memcmp(value.initials,discord.initials,sizeof(value.initials))) {
        avatarReady=avatarChanged=0;
        memset(avatarOffsets,0,sizeof(avatarOffsets));
      }
      discord=value;
      discordPending=true;
      portEXIT_CRITICAL(&lock);
      return;
    }
    if (length>7 && length<=244 && (bytes[0]==0xD8 || bytes[0]==0xD9 || bytes[0]==0xDA || bytes[0]==0xDC || bytes[0]==0xDD || bytes[0]==0xE0)) {
      const uint16_t id=bytes[1]|(uint16_t(bytes[2])<<8);
      const uint8_t slot=bytes[3];
      const size_t offset=bytes[4]|(size_t(bytes[5])<<8), end=offset+length-7;
      const bool final=bytes[6]==1;
      portENTER_CRITICAL(&lock);
      const size_t tilePixels=discord.size*discord.size, avatarBytes=tilePixels*2;
      if (bytes[0]==0xD8 && id==discord.generation && slot<avatarSlots &&
          slot<discord.count && (slot+1)*tilePixels<=avatarCapacity && end<=avatarBytes && final==(end==avatarBytes)) {
        const uint16_t bit=1u<<slot;
        if (offset==0) { avatarOffsets[slot]=0; avatarReady&=~bit; }
        if (offset==avatarOffsets[slot]) {
          memcpy(reinterpret_cast<uint8_t*>(avatarPixels+slot*tilePixels)+offset,bytes+7,length-7);
          avatarOffsets[slot]=end;
          if (final) { avatarReady|=bit; avatarChanged|=bit; discordPending=true; }
        }
      } else if (bytes[0]==0xD9 && id && end<=maxBriefing) {
        if (offset==0) { briefIncoming=id; briefReceived=0; briefLength=0; }
        if (id==briefIncoming && offset==briefReceived) {
          memcpy(briefText+offset,bytes+7,length-7);
          briefReceived=end;
          if (final) { briefText[end]=0; briefLength=end; }
        }
      } else if (bytes[0]==0xDD && id && end<=maxMediaTitle) {
        if (offset==0) { titleIncoming=id;titleReceived=0;titleLength=0; }
        if (id==titleIncoming && offset==titleReceived) {
          memcpy(titleText+offset,bytes+7,length-7);
          titleReceived=end;
          if (final) { titleText[end]=0;titleLength=end; }
        }
      } else if (bytes[0]==0xE0 && id && end<=maxQuote) {
        if (offset==0) { quoteIncoming=id; quoteReceived=0; quoteLength=0; }
        if (id==quoteIncoming && offset==quoteReceived) {
          memcpy(quoteText+offset,bytes+7,length-7);
          quoteReceived=end;
          if (final) { quoteText[end]=0; quoteLength=end; }
        }
      } else if (bytes[0]==0xDC && end<=sizeof(Galaxy) &&
                 (final ? end==sizeof(Galaxy) || end==offsetof(Galaxy,ranked) : end<sizeof(Galaxy))) {
        if (offset==0) { galaxyId=id;galaxyOffset=0;galaxyPending=false; }
        if (id==galaxyId && offset==galaxyOffset) {
          memcpy(reinterpret_cast<uint8_t*>(&galaxyAssembly)+offset,bytes+7,length-7);
          galaxyOffset=end;
          if (final) {
            if (end==offsetof(Galaxy,ranked)) memset(galaxyAssembly.ranked,0,sizeof(galaxyAssembly.ranked));
            galaxyPending=true;
          }
        }
      } else if (bytes[0]==0xDA && slot<=5) {
        const size_t total=slot==5?sizeof(Helldiver):slot==4?offsetof(Helldiver,players):slot==3?296:slot==2?295:slot==1?288:264;
        if (end<=total && final==(end==total)) {
          if (offset==0) { diverId=id; diverVersion=slot; diverOffset=0; }
          if (id==diverId && slot==diverVersion && offset==diverOffset) {
            memcpy(diverWire+offset,bytes+7,length-7);
            diverOffset=end;
            if (final) {
              diverComplete={};
              memset(diverComplete.players,0xFF,sizeof(diverComplete.players));
              diverComplete.selectedPlanet={255,0,0,0,255,UINT32_MAX,{}};
              if (slot>=2) {
                memcpy(&diverComplete,diverWire,total);
                if (slot==2) diverComplete.sector=255;
              }
              else {
                diverComplete.sector=255;
                diverComplete.page=diverWire[0];diverComplete.pages=diverWire[1];
                diverComplete.count=diverWire[2];diverComplete.selected=diverWire[3]|(uint16_t(diverWire[4])<<8);
                memcpy(diverComplete.planet,diverWire+5,sizeof(diverComplete.planet));
                if (slot==1) memcpy(diverComplete.slots,diverWire+30,6*sizeof(LoadoutSlot));
                else for (int i=0;i<6;++i) {
                  const uint8_t* src=diverWire+30+3*i;
                  diverComplete.slots[i]={uint32_t(src[0])|(uint32_t(src[1])<<8),src[2],0};
                }
                memcpy(diverComplete.points,diverWire+(slot==1?72:48),sizeof(diverComplete.points));
              }
              diverPending=true;
            }
          }
        }
      }
      portEXIT_CRITICAL(&lock);
      return;
    }
    if (length == 4 && bytes[0] == 0xD5 && bytes[1] == 1) {
      portENTER_CRITICAL(&lock);
      confirmation = bytes[2] == 1 ? 1 : 2;
      portEXIT_CRITICAL(&lock);
      return;
    }
    if (length < 5 || bytes[0] != 0xD4 || (bytes[1] < 1 || bytes[1] > 4)) return;
    const size_t total = bytes[1]==1?offsetof(State,objectives):bytes[1]==2?offsetof(State,briefingId):bytes[1]==3?offsetof(State,titleId):sizeof(State);
    const uint8_t count = (total + 14) / 15;
    const uint8_t id = bytes[2], index = bytes[3];
    if (bytes[4] != count || index >= count) return;
    const size_t offset = size_t(index) * 15;
    const size_t remaining = total - offset;
    if (length != 5 + (remaining < 15 ? remaining : 15)) return;
    portENTER_CRITICAL(&lock);
    if (index == 0) { receivingId = id; receivingVersion=bytes[1]; next = 0; assembly={}; }
    if (receivingId != id || receivingVersion != bytes[1] || next != index || (index && now - last > 2000)) {
      next = 0;
    } else {
      memcpy(reinterpret_cast<uint8_t*>(&assembly) + offset, bytes + 5, length - 5);
      last = now;
      if (++next == count) {
        complete = assembly;
        completeId = id;
        pending = true;
        next = 0;
      }
    }
    portEXIT_CRITICAL(&lock);
  }

  bool takeLighting(Lighting& value) {
    portENTER_CRITICAL(&lock);
    const bool ready=lightingPending;
    if (ready) {value=lighting;lightingPending=false;}
    portEXIT_CRITICAL(&lock);
    return ready;
  }

  uint8_t takeConfirmation() {
    portENTER_CRITICAL(&lock);
    uint8_t value=confirmation;
    confirmation=0;
    portEXIT_CRITICAL(&lock);
    return value;
  }

  bool takeDiscord(Discord& value,uint16_t& changed) {
    portENTER_CRITICAL(&lock);
    const bool available=discordPending;
    if (available) { value=discord; changed=avatarChanged; avatarChanged=0; discordPending=false; }
    portEXIT_CRITICAL(&lock);
    return available;
  }

  bool copyAvatar(uint8_t generation,uint8_t slot,uint8_t size,uint16_t* out) {
    portENTER_CRITICAL(&lock);
    const bool available=generation==discord.generation && size==discord.size && (avatarReady&(1u<<slot));
    const size_t tilePixels=size*size;
    if (available) memcpy(out,avatarPixels+slot*tilePixels,tilePixels*sizeof(uint16_t));
    portEXIT_CRITICAL(&lock);
    return available;
  }

  bool copyBriefing(uint16_t id,char* out) {
    portENTER_CRITICAL(&lock);
    const bool available=id && id==briefIncoming && briefLength;
    if (available) memcpy(out,briefText,briefLength+1);
    portEXIT_CRITICAL(&lock);
    return available;
  }

  bool copyMediaTitle(uint16_t id,char* out) {
    portENTER_CRITICAL(&lock);
    const bool available=id && id==titleIncoming && titleLength;
    if (available) memcpy(out,titleText,titleLength+1);
    portEXIT_CRITICAL(&lock);
    return available;
  }

  bool copyQuote(uint16_t& seen,char* out) {
    portENTER_CRITICAL(&lock);
    const bool ready=quoteLength && quoteIncoming!=seen;
    if (ready) { memcpy(out,quoteText,quoteLength+1); seen=quoteIncoming; }
    portEXIT_CRITICAL(&lock);
    return ready;
  }

  bool takeGalaxy(Galaxy& value) {
    portENTER_CRITICAL(&lock);
    const bool ready=galaxyPending;
    if (ready) { value=galaxyAssembly;galaxyPending=false; }
    portEXIT_CRITICAL(&lock);
    return ready;
  }

  bool takeHelldiver(Helldiver& value) {
    portENTER_CRITICAL(&lock);
    const bool ready=diverPending;
    if (ready) { value=diverComplete; diverPending=false; }
    portEXIT_CRITICAL(&lock);
    if (!ready || !value.pages || value.page>=value.pages || value.count>8 || !clean(value.planet)) return false;
    const auto& selected=value.selectedPlanet;
    if (!clean(selected.sectorName) || selected.kind>2 || selected.owner>4 || selected.threat>4 ||
        (selected.progress>100 && selected.progress!=255)) return false;
    for (const auto& slot:value.slots) if (slot.length>9) return false;
    for (int i=0;i<value.count;++i) {
      const auto& point=value.points[i];
      if (!clean(point.name) || (point.kind&3)>2 || (point.kind>>2)>4 || (point.progress>100 && point.progress!=255)) return false;
    }
    return true;
  }

  bool take(State& state, uint8_t& id, uint32_t& generation) {
    portENTER_CRITICAL(&lock);
    const bool available = pending;
    generation = epoch;
    if (available) { state = complete; id = completeId; pending = false; }
    portEXIT_CRITICAL(&lock);
    return available;
  }

  static bool valid(const State& s) {
    return s.transform < 8 && s.xMax > s.xMin && s.yMax > s.yMin &&
      s.xMax <= 4095 && s.yMax <= 4095 && s.xMax - s.xMin >= 20 && s.yMax - s.yMin >= 20 &&
      (s.progress <= 100 || s.progress == 255) && clean(s.title) && clean(s.artist) &&
      clean(s.card) && clean(s.detail) && clean(s.footer) && clean(s.objectives);
  }

 private:
  static uint8_t discordSize(uint16_t count) {
    return count<=3?largestAvatar:count==4?54:count==5?42:avatarSize;
  }
  template<size_t N> static bool clean(const char (&value)[N]) {
    for (char c : value) {
      if (!c) return true;
      if (c < 32 || c > 126) return false;
    }
    return false;
  }
  Lighting lighting{};
  bool lightingPending=false;
  portMUX_TYPE lock = portMUX_INITIALIZER_UNLOCKED;
  State assembly{}, complete{};
  uint32_t epoch = 0, last = 0;
  uint8_t receivingId = 0, receivingVersion = 0, completeId = 0, next = 0, confirmation = 0;
  bool pending = false;
  Discord discord{};
  uint8_t diverWire[sizeof(Helldiver)],diverVersion=0;
  Helldiver diverComplete{};
  Galaxy galaxyAssembly{};
  uint16_t galaxyId=0,galaxyOffset=0;
  bool galaxyPending=false;
  uint16_t diverId=0,diverOffset=0;
  bool diverPending=false;
  bool discordPending = false;
  uint16_t avatarReady=0,avatarChanged=0,avatarOffsets[avatarSlots]{};
  uint16_t avatarPixels[avatarCapacity];
  char quoteText[maxQuote+1];
  uint16_t quoteIncoming=0,quoteReceived=0,quoteLength=0;
  char titleText[maxMediaTitle+1];
  uint16_t titleIncoming=0,titleLength=0,titleReceived=0;
  char briefText[maxBriefing+1];
  uint16_t briefIncoming=0,briefLength=0,briefReceived=0;
};
