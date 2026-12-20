#pragma once

#include <Arduino_GFX_Library.h>
#include <SPI.h>

// Conserver les transactions/CS d'Arduino_HWSPI et le meme objet SPI que SD.
// L'API ESP32 envoie directement les RGB565 par le FIFO materiel, avec inversion
// des octets, plutot que reconvertir chaque paquet de 32 pixels dans Arduino_GFX.
class MpadSpiBus : public Arduino_HWSPI {
 public:
  MpadSpiBus(int dc, int cs, int sck, int mosi, int miso, SPIClass& spi)
      : Arduino_HWSPI(dc, cs, sck, mosi, miso, &spi, true), spi(spi) {}

  void writePixels(uint16_t* data, uint32_t count) override {
    while (count) {
      const uint32_t amount = count < pixelsPerChunk ? count : pixelsPerChunk;
      // L'API ESP32 lit des mots de 32 bits : alignement et deux pixels de
      // garde evitent une lecture hors limites sur un nombre impair de pixels.
      memcpy(pixels, data, amount * sizeof(uint16_t));
      spi.writePixels(pixels, amount * sizeof(uint16_t));
      data += amount;
      count -= amount;
    }
  }

  void writeRepeat(uint16_t color, uint32_t count) override {
    const uint32_t amount = count < pixelsPerChunk ? count : pixelsPerChunk;
    for (uint32_t i = 0; i < amount; ++i) pixels[i] = color;
    while (count) {
      const uint32_t part = count < amount ? count : amount;
      spi.writePixels(pixels, part * sizeof(uint16_t));
      count -= part;
    }
  }

 private:
  static constexpr uint32_t pixelsPerChunk = 256;
  SPIClass& spi;
  alignas(4) uint16_t pixels[pixelsPerChunk + 2]{};
};
