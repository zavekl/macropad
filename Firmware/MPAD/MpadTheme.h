#pragma once
#include <Arduino_GFX_Library.h>

// Couleurs Super Terre reprises du GIF, avec des fonds assombris pour les textes.
namespace MpadTheme {
  constexpr uint16_t bg=0x00A5;
  constexpr uint16_t surface=0x0907;
  constexpr uint16_t line=0x3333;
  constexpr uint16_t gold=0xFE81;
  constexpr uint16_t goldShadow=0xCC80;
  constexpr uint16_t white=0xFFBB;
  constexpr uint16_t muted=0x9E1C;
  constexpr uint16_t green=0x4F51;
  constexpr uint16_t cyan=0x759C;
  constexpr uint16_t steel=0x6497;
  constexpr uint16_t darkSteel=0x19CC;
  constexpr uint16_t corner=0x222E;
  constexpr uint16_t highlight=0x7DBC;
  constexpr uint16_t blue=0x09AC;
  constexpr uint16_t ink=0x0063;

  inline void bevel(Arduino_GFX& g,int x,int y,int w,int h,int cut,uint16_t ink) {
    const int right=x+w-1,bottom=y+h-1;
    g.drawFastHLine(x+cut,y,w-2*cut,ink);
    g.drawFastHLine(x+cut,bottom,w-2*cut,ink);
    g.drawFastVLine(x,y+cut,h-2*cut,ink);
    g.drawFastVLine(right,y+cut,h-2*cut,ink);
    g.drawLine(x,y+cut,x+cut,y,ink);
    g.drawLine(right-cut,y,right,y+cut,ink);
    g.drawLine(x,bottom-cut,x+cut,bottom,ink);
    g.drawLine(right,bottom-cut,right-cut,bottom,ink);
  }
  inline void rivet(Arduino_GFX& g,int x,int y) {
    g.fillCircle(x,y,3,bg);
    g.fillRect(x-1,y-1,2,2,steel);
  }
  inline void stripe(Arduino_GFX& g,int x,int y,int extent,int height,uint16_t ink) {
    const int slant=height;
    g.fillTriangle(x+slant,y,x+extent,y,x,y+height,ink);
    g.fillTriangle(x+extent,y,x+extent-slant,y+height,x,y+height,ink);
  }
  inline void frame(Arduino_GFX& g,int x,int y,int w,int h,bool accent) {
    const int right=x+w-1,bottom=y+h-1;
    g.fillTriangle(x+1,y+11,x+11,y+1,x+26,y+1,corner);
    g.fillTriangle(x+1,y+11,x+1,y+25,x+26,y+1,corner);
    g.fillTriangle(right-23,bottom-1,right-1,bottom-23,right-1,bottom-8,corner);
    g.fillTriangle(right-23,bottom-1,right-8,bottom-1,right-1,bottom-8,corner);
    bevel(g,x,y,w,h,8,steel);
    g.drawFastHLine(x+12,y+1,w-24,highlight);
    bevel(g,x+2,y+2,w-4,h-4,9,line);
    bevel(g,x+4,y+4,w-8,h-8,10,darkSteel);
    rivet(g,x+7,y+9);rivet(g,right-7,bottom-8);
    if (accent) {
      stripe(g,right-54,y+3,45,5,gold);
      stripe(g,right-63,y+3,9,5,goldShadow);
      stripe(g,x+7,bottom-5,37,4,gold);
      stripe(g,x+45,bottom-5,10,4,goldShadow);
    }
  }

  // Silhouette reprise du bandeau pixel art de terminal.rgb.
  constexpr uint64_t skullRows[]={
    0x0000003FC0000000ULL,0x0000007FF0000000ULL,0x000000FFF8000000ULL,
    0xFFFFF1FFF8FFFFF8ULL,0xFFFFF3FFFCFFFFF0ULL,0x7FFFF3FFFCFFFFE0ULL,
    0x000003FFFC000000ULL,0x0FBFF3FFFCFFF300ULL,0x07FFF38F0CFFFF00ULL,
    0x07FFF307047FFE00ULL,0x03FFF707063FFE00ULL,0x0000078F0E000000ULL,
    0x003FF7F9FE7FE000ULL,0x003FF1F8FC7FC000ULL,0x001FF0FFF8FFC000ULL,
    0x0000003FE0000000ULL,0x0000001FC0000000ULL,
  };

  inline void skull(Arduino_GFX& g,int center,int y) {
    for (unsigned row=0; row<sizeof(skullRows)/sizeof(*skullRows); ++row) {
      const auto pixels=skullRows[row];
      for (int x=0;x<64;) {
        if (!(pixels & (UINT64_C(1)<<(63-x)))) { ++x; continue; }
        int end=x+1;
        while (end<64 && (pixels & (UINT64_C(1)<<(63-end)))) ++end;
        g.drawFastHLine(center-32+x,y+row,end-x,row>=13?gold:white);
        x=end;
      }
    }
  }

  inline void heading(Arduino_GFX& g,int x,int y,int size,uint16_t color,const char* text) {
    g.setTextWrap(false);
    g.setTextSize(size);
    g.setTextColor(color);
    g.setCursor(x+1,y); g.print(text);
    g.setCursor(x,y); g.print(text);
  }
}
