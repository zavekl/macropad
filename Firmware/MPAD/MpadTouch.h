#pragma once

#include <Arduino.h>

class MpadTouch {
 public:
  void begin() {
    // Drain ouvert. Les rappels du bus doivent aller vers 3,3 V cote ESP32.
    pinMode(sda, OUTPUT_OPEN_DRAIN);
    pinMode(scl, OUTPUT_OPEN_DRAIN);
    digitalWrite(sda, HIGH);
    digitalWrite(scl, HIGH);
    pinMode(reset, OUTPUT);
    digitalWrite(reset, LOW);
    delay(10);
    digitalWrite(reset, HIGH);
    delay(200);
  }

  void poll(uint32_t now) {
    if (now - lastRead < (online ? 30u : 500u)) return;
    lastRead = now;
    uint8_t data[5];
    const bool responding = readPoint(data);
    if (!reported || responding != online) {
      Serial.println(responding ? "Tactile : FT6336U repond a 0x38"
                                : "Tactile : aucune reponse sur SDA=0 SCL=1");
      reported = true;
    }
    online = responding;
    const bool wasDown = down;
    const uint16_t oldX = x, oldY = y;
    down = online && (data[0] & 0x0F) >= 1 && (data[0] & 0x0F) <= 2 &&
           (data[1] >> 6) != 1 && (data[1] >> 6) != 3;
    if (down) {
      x = ((data[1] & 0x0F) << 8) | data[2];
      y = ((data[3] & 0x0F) << 8) | data[4];
      if (!wasDown || ((x != oldX || y != oldY) && now - lastLog >= 150)) {
        Serial.printf("Tactile : X=%u Y=%u\n", unsigned(x), unsigned(y));
        lastLog = now;
      }
    }
  }

  bool online = false;
  bool down = false;
  uint16_t x = 0, y = 0;

 private:
  static constexpr uint8_t sda = 0, scl = 1, reset = 3;
  static constexpr uint8_t address = 0x38, pointStatus = 0x02;
  uint32_t lastRead = 0, lastLog = 0;
  bool reported = false;

  static void pause() { delayMicroseconds(5); }

  static bool raiseClock() {
    digitalWrite(scl, HIGH);
    const uint32_t started = micros();
    while (digitalRead(scl) == LOW) {
      if (micros() - started >= 100) return false;
    }
    pause();
    return true;
  }

  static bool start() {
    digitalWrite(sda, HIGH);
    pause();
    if (!raiseClock() || digitalRead(sda) == LOW) return false;
    digitalWrite(sda, LOW);
    pause();
    digitalWrite(scl, LOW);
    return true;
  }

  static void stop() {
    digitalWrite(scl, LOW);
    digitalWrite(sda, LOW);
    pause();
    raiseClock();
    digitalWrite(sda, HIGH);
    pause();
  }

  static bool writeBit(bool high) {
    digitalWrite(sda, high ? HIGH : LOW);
    pause();
    const bool ok = raiseClock();
    digitalWrite(scl, LOW);
    return ok;
  }

  static bool readBit(bool& high) {
    digitalWrite(sda, HIGH);
    pause();
    const bool ok = raiseClock();
    high = digitalRead(sda) == HIGH;
    digitalWrite(scl, LOW);
    return ok;
  }

  static bool writeByte(uint8_t value) {
    for (uint8_t mask = 0x80; mask; mask >>= 1) {
      if (!writeBit(value & mask)) return false;
    }
    bool nack;
    return readBit(nack) && !nack;
  }

  static bool readByte(uint8_t& value, bool last) {
    value = 0;
    for (uint8_t i = 0; i < 8; ++i) {
      bool high;
      if (!readBit(high)) return false;
      value = (value << 1) | high;
    }
    return writeBit(last);
  }

  static bool readPoint(uint8_t (&data)[5]) {
    bool ok = start() && writeByte(address << 1) && writeByte(pointStatus) &&
              start() && writeByte((address << 1) | 1);
    for (uint8_t i = 0; ok && i < sizeof(data); ++i) {
      ok = readByte(data[i], i == sizeof(data) - 1);
    }
    stop();
    return ok;
  }
};
