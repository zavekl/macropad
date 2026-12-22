#pragma once
#include <Arduino.h>
#include <driver/rmt_tx.h>
#include <math.h>

class MpadLighting {
  enum Mode : uint8_t { off, fixed, rainbowMode, breathing };
 public:
  static constexpr uint8_t pin=6, maxLeds=144;
  struct Settings {
    uint8_t mode=0,count=1,brightness=20,red=255,green=180,blue=16;
  };

  void begin() {
    rmt_tx_channel_config_t tx{};
    tx.gpio_num=static_cast<gpio_num_t>(pin);
    tx.clk_src=RMT_CLK_SRC_DEFAULT;
    tx.resolution_hz=20000000;
    tx.mem_block_symbols=96;
    tx.trans_queue_depth=1;
    auto error=rmt_new_tx_channel(&tx,&channel);
    if (error==ESP_OK) {
      rmt_bytes_encoder_config_t bits{};
      bits.bit0.level0=bits.bit1.level0=1;
      // 50 ns ticks, 1.25 us per bit. The low idle period latches the frame.
      bits.bit0.duration0=7;bits.bit0.duration1=18;
      bits.bit1.duration0=13;bits.bit1.duration1=12;
      bits.flags.msb_first=1;
      error=rmt_new_bytes_encoder(&bits,&encoder);
      if (error==ESP_OK) error=rmt_enable(channel);
    }
    if (error!=ESP_OK) {
      if (encoder) rmt_del_encoder(encoder);
      if (channel) rmt_del_channel(channel);
      channel=nullptr;encoder=nullptr;
      Serial.printf("ARGB GPIO%u : %s\n",unsigned(pin),esp_err_to_name(error));
      return;
    }
    Serial.printf("ARGB GPIO%u : WS2812B pret\n",unsigned(pin));
  }

  bool set(const Settings& next,uint32_t now) {
    if (!channel || next.mode>breathing || !next.count || next.count>maxLeds || next.brightness>100) return false;
    if (next.mode==breathing && settings.mode!=breathing) breathStarted=now;
    settings=next;
    dirty=true;
    return true;
  }

  void update(uint32_t now) {
    const bool animated=settings.brightness && (settings.mode==rainbowMode || settings.mode==breathing);
    if (!channel || (!dirty && !animated) || now-lastFrame<40) return;
    if (inFlight && rmt_tx_wait_all_done(channel,0)!=ESP_OK) return;
    unsigned brightness=100u*min(settings.brightness,maxBrightness);
    if (settings.mode==breathing) {
      constexpr uint32_t period=8000;
      constexpr float turn=6.28318530718f;
      const float phase=((now-breathStarted)%period)*(turn/period);
      brightness=unsigned(lroundf(brightness*(0.5f-0.5f*cosf(phase))));
    }
    const uint8_t count=max(settings.count,previousCount);
    for (int i=0;i<count;++i) {
      uint8_t r=0,g=0,b=0;
      if (settings.mode!=off && i<settings.count) {
        if (settings.mode==rainbowMode) {
          rainbow(uint8_t(i*256/settings.count+now/30),r,g,b);
        } else {
          r=settings.red;g=settings.green;b=settings.blue;
        }
      }
      frame[i*3]=scale(g,brightness);
      frame[i*3+1]=scale(r,brightness);
      frame[i*3+2]=scale(b,brightness);
    }
    rmt_transmit_config_t tx{};
    tx.flags.queue_nonblocking=1;
    lastFrame=now;
    inFlight=rmt_transmit(channel,encoder,frame,count*3,&tx)==ESP_OK;
    if (inFlight) { previousCount=settings.count;dirty=false; }
  }

 private:
  static constexpr uint8_t maxBrightness=40;
  rmt_channel_handle_t channel=nullptr;
  rmt_encoder_handle_t encoder=nullptr;
  Settings settings{};
  uint8_t frame[maxLeds*3]{},previousCount=maxLeds;
  bool dirty=true,inFlight=false;
  uint32_t lastFrame=0,breathStarted=0;

  static uint8_t scale(uint8_t channel,unsigned brightness) {
    return (unsigned(channel)*brightness+5000)/10000;
  }
  static void rainbow(uint8_t hue,uint8_t& r,uint8_t& g,uint8_t& b) {
    const unsigned position=unsigned(hue)*3;
    const uint8_t up=position&255,down=255-up;
    switch (position>>8) {
      case 0:r=down;g=up;break;
      case 1:g=down;b=up;break;
      default:b=down;r=up;break;
    }
  }
};
