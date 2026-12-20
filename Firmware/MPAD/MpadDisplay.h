#pragma once

#include <Arduino_GFX_Library.h>
#include <SD.h>
#include <SPI.h>
#include "MpadBootAnimation.h"
#include "MpadSpiBus.h"
#include "MpadPanel.h"

class MpadDisplay {
 public:
  MpadPanel panel;

  void setTouch(bool online, bool down, uint16_t x, uint16_t y) {
    touchOnline = online;
    touchDown = down;
    touchX = x;
    touchY = y;
  }

  void begin() {
    pinMode(lcdCs, OUTPUT);
    pinMode(sdCs, OUTPUT);
    digitalWrite(lcdCs, HIGH);
    digitalWrite(sdCs, HIGH);
    Serial.printf("TFT : ST7796 SPI %lu Hz, CS=21 DC=22 RST=23 SCK=18 MOSI=19 MISO=20\n",
                  (unsigned long)tftSpiHz);
    ready = display.begin(tftSpiHz);
    if (!ready) {
      Serial.println("TFT : initialisation impossible");
      return;
    }

    // DISPOFF conserve la RAM du TFT, sans le delai SLPIN/SLPOUT.
    bus.sendCommand(ST7796_DISPOFF);
    display.fillScreen(0);
    bus.sendCommand(ST7796_DISPON);
  }

  void showMcpError() {
    if (!ready) return;
    display.fillRect(16, 406, 288, 22, background);
    label(16, 407, 2, white, "MCP23017 introuvable");
  }

  void mountCard() {
    digitalWrite(lcdCs, HIGH);
    Serial.println("microSD : test sur GPIO11");
    // Broches explicites meme si l'initialisation du TFT a echoue.
    SPI.begin(sck, miso, mosi);
    cardMounted = SD.begin(sdCs, SPI, 4000000);
    digitalWrite(sdCs, HIGH);
    panel.setCardMounted(cardMounted);
    Serial.println(cardMounted ? "microSD OK" : "microSD indisponible");
  }

  void update(uint32_t now, bool connected) {
    if (!ready) return;
    bootAnimation.requestMainWhenConnected(connected);
    if (bootState == BootState::Main && !connected) {
      panel.reset();
      // Apres une perte BLE, relancer le GIF sans imposer 8 secondes
      // supplementaires si le PC se reconnecte rapidement.
      bootState = BootState::WaitingForBle;
      if (cardMounted && bootAnimation.start(false)) {
        bootState = BootState::Playing;
        return;
      }
      bus.sendCommand(ST7796_DISPOFF);
      showWaiting();
      bus.sendCommand(ST7796_DISPON);
      return;
    }
    if (bootState == BootState::Start) {
      // L'annonce BLE est deja demarree dans setup(). Le GIF accompagne
      // maintenant l'attente de connexion, sans la retarder.
      if (cardMounted) {
        if (bootAnimation.start()) {
          bootState = BootState::Playing;
          return;
        }
      }
      bootState = BootState::WaitingForBle;
      if (!connected) showWaiting();
    }
    if (bootState == BootState::WaitingForBle) {
      if (!connected) return;
      bootState = BootState::Main;
    }
    if (bootState == BootState::Playing) {
      // La tache GIF possede seule le TFT et la SD jusqu'a finished().
      if (!bootAnimation.finished()) return;
      // Une carte retiree ou un GIF invalide laisse l'attente BLE fonctionner.
      if (!connected) {
        bootState = BootState::WaitingForBle;
        bus.sendCommand(ST7796_DISPOFF);
        showWaiting();
        bus.sendCommand(ST7796_DISPON);
        return;
      }
      bootState = BootState::Main;
    }
    panel.update(display,now,connected,touchOnline && touchDown,touchX,touchY);
  }

 private:
  static constexpr int lcdCs = 21, lcdDc = 22, lcdRst = 23;
  static constexpr int sck = 18, mosi = 19, miso = 20, sdCs = 11;
  static constexpr uint16_t background = 0x08A3, card = 0x1926, border = 0x3A6B;
  static constexpr uint16_t white = 0xFFFF, muted = 0x9CF3, accent = 0xFE45;
  // 0 = portrait. Utiliser 2 si le haut et le bas sont inverses.
  static constexpr uint8_t rotation = 0;
  // Reglage modere. Revenir a 8000000 si le module/cablage produit des artefacts.
  static constexpr uint32_t tftSpiHz = 12000000;
  static constexpr bool panelIps = true;
  MpadSpiBus bus{lcdDc, lcdCs, sck, mosi, miso, SPI};
  // Le module est IPS : le pilote doit utiliser INVON pour son etat normal.
  // Le mode non-IPS donnait des couleurs complementaires sur ce type de dalle.
  Arduino_ST7796 display{&bus, lcdRst, rotation, panelIps};
  MpadBootAnimation bootAnimation{display, lcdCs, sdCs};
  enum class BootState { Start, Playing, WaitingForBle, Main };
  BootState bootState = BootState::Start;
  bool cardMounted = false;
  bool ready = false;
  bool touchOnline = false, touchDown = false;
  uint16_t touchX = 0, touchY = 0;

  void showWaiting() {
    digitalWrite(sdCs, HIGH);
    display.fillScreen(background);
    display.fillRect(0, 0, 320, 5, accent);
    label(16, 20, 3, white, "M'PAD");
    label(16, 206, 2, accent, "ATTENTE BLUETOOTH");
    label(16, 242, 1, muted, "Ouvrir M'PAD sur le PC");
    label(16, 262, 1, muted, "Connexion BLE en attente...");
  }

  void label(int x, int y, int size, uint16_t color, const char* text,
             uint16_t textBackground = background) {
    display.setCursor(x, y);
    display.setTextSize(size);
    // Le fond explicite active le chemin rapide Arduino_TFT::drawChar :
    // une fenetre par caractere, au lieu de commandes pour chaque point.
    display.setTextColor(color, textBackground);
    display.print(text);
  }
};
