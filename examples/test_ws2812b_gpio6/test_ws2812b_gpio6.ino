#include <Arduino.h>
#include <esp32-hal-rgb-led.h>

constexpr uint8_t dataPin = 6;
constexpr uint8_t level = 24; // Environ 9 % sur un seul canal de la première LED.

struct Step {
  const char* name;
  uint8_t red, green, blue;
};

constexpr Step steps[] = {
  {"Eteint", 0, 0, 0},
  {"Rouge", level, 0, 0},
  {"Vert", 0, level, 0},
  {"Bleu", 0, 0, level},
};

void setup() {
  Serial.begin(115200);
  pinMode(dataPin, OUTPUT);
  digitalWrite(dataPin, LOW);
  delay(500);
  Serial.println("Test WS2812B sur GPIO6 : une LED, pilote Arduino.");
}

void loop() {
  for (const Step& step : steps) {
    Serial.println(step.name);
    rgbLedWriteOrdered(dataPin, LED_COLOR_ORDER_GRB, step.red, step.green, step.blue);
    delay(1500);
  }
}
