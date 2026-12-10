// Test d'un switch sur GPA0 d'un MCP23017 avec ESP32-C6.
// Cablage : GPIO6 -> SDA, GPIO7 -> SCL, 3V3 -> VCC, GND -> GND.
// Switch : GPA0 -> contact 1, GND -> contact 2.
// USB natif : activer "USB CDC On Boot" ; port USB-UART : le desactiver.

#include <Wire.h>

constexpr int SDA_PIN = 6;
constexpr int SCL_PIN = 7;
constexpr uint8_t IODIRA = 0x00;
constexpr uint8_t GPPUA = 0x0C;
constexpr uint8_t GPIOA = 0x12;

uint8_t mcpAddress = 0;
bool lastRaw = false;
bool stablePressed = false;
unsigned long lastChangeMs = 0;
unsigned long lastStatusMs = 0;

bool readRegister(uint8_t reg, uint8_t &value) {
  Wire.beginTransmission(mcpAddress);
  Wire.write(reg);
  if (Wire.endTransmission(false) != 0) return false;
  if (Wire.requestFrom(mcpAddress, static_cast<uint8_t>(1)) != 1) return false;
  value = Wire.read();
  return true;
}

bool writeRegister(uint8_t reg, uint8_t value) {
  Wire.beginTransmission(mcpAddress);
  Wire.write(reg);
  Wire.write(value);
  return Wire.endTransmission() == 0;
}

void setup() {
  Serial.begin(115200);
  delay(1000);
  Serial.println("Test MCP23017 + switch GPA0");

  if (!Wire.begin(SDA_PIN, SCL_PIN)) {
    Serial.println("ERREUR : initialisation I2C impossible.");
    return;
  }
  Wire.setClock(100000);

  // A2/A1/A0 determinent une adresse dans cette plage.
  for (uint8_t address = 0x20; address <= 0x27; ++address) {
    Wire.beginTransmission(address);
    if (Wire.endTransmission() == 0) {
      mcpAddress = address;
      break;
    }
  }
  if (mcpAddress == 0) {
    Serial.println("ERREUR : aucun MCP23017 detecte (0x20 a 0x27).");
    return;
  }
  Serial.print("Peripherique I2C trouve a 0x");
  Serial.println(mcpAddress, HEX);

  // Conserve la configuration des autres broches ; GPA0 devient une entree
  // avec resistance de rappel interne vers VCC.
  uint8_t value;
  if (!readRegister(IODIRA, value) || !writeRegister(IODIRA, value | 0x01) ||
      !readRegister(GPPUA, value) || !writeRegister(GPPUA, value | 0x01) ||
      !readRegister(GPIOA, value)) {
    Serial.println("ERREUR : lecture/ecriture des registres MCP23017.");
    mcpAddress = 0;
    return;
  }

  stablePressed = (value & 0x01) == 0;
  lastRaw = stablePressed;
  Serial.println(stablePressed ? "Etat initial : APPUYE" : "Etat initial : RELACHE");
  Serial.println("Appuie sur le switch, puis relache-le.");
}

void loop() {
  if (mcpAddress == 0) {
    if (millis() - lastStatusMs >= 2000) {
      lastStatusMs = millis();
      Serial.println("Programme actif, mais MCP23017 non detecte. Verifie VCC, GND, SDA et SCL.");
    }
    delay(1000);
    return;
  }

  uint8_t value;
  if (!readRegister(GPIOA, value)) {
    Serial.println("ERREUR : lecture de GPA0 impossible.");
    delay(500);
    return;
  }

  const bool pressed = (value & 0x01) == 0; // Pull-up : LOW = appuye.
  if (pressed != lastRaw) {
    lastRaw = pressed;
    lastChangeMs = millis();
  }
  if (pressed != stablePressed && millis() - lastChangeMs >= 30) {
    stablePressed = pressed;
    Serial.println(stablePressed ? "APPUYE" : "RELACHE");
  }
  if (millis() - lastStatusMs >= 2000) {
    lastStatusMs = millis();
    Serial.print("MCP 0x");
    Serial.print(mcpAddress, HEX);
    Serial.println(stablePressed ? " | GPA0 = APPUYE" : " | GPA0 = RELACHE");
  }
  delay(5);
}
