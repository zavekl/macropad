> **Plan de conception à quatre encodeurs.** Le firmware livré cible trois encodeurs et un brochage différent. Voir [le brochage du firmware](prototype.md) avant montage.

# Connexions exactes — MacroPad

Pour le dessin visuel, ouvrir [schema_macropad_grande_planche.svg](schema_macropad_grande_planche.svg).

## Comptage des GPIO ESP32

| GPIO ESP32 | Connexion exacte | Type |
|---:|---|---|
| GPIO0 | U1 ↔ ENC1_A | Entrée numérique, 0 / 3,3 V |
| GPIO1 | U1 ↔ ENC1_B | Entrée numérique, 0 / 3,3 V |
| GPIO2 | U1 ↔ ENC2_A | Entrée numérique, 0 / 3,3 V |
| GPIO3 | U1 ↔ ENC2_B | Entrée numérique, 0 / 3,3 V |
| GPIO6 | U1 → R3 330 Ω → LED1 DIN | sortie directe 3,3 V, optionnel |
| GPIO10 | U1 → LCD1 pin 8 LED | sortie/PWM, à vérifier |
| GPIO11 | U1 → LCD1 pin 14 SD_CS | sortie, actif LOW |
| GPIO16 | U1 ↔ U2 SDA | I²C bidirectionnel |
| GPIO17 | U1 → U2 SCL | I²C open-drain |
| GPIO18 | U1 → LCD1 pin 7 SCK | SPI horloge |
| GPIO19 | U1 → LCD1 pin 6 MOSI | SPI sortie |
| GPIO20 | LCD1 pin 9 MISO → U1 | SPI entrée |
| GPIO21 | U1 → LCD1 pin 3 LCD_CS | sortie, actif LOW |
| GPIO22 | U1 → LCD1 pin 5 LCD_RS/DC | sortie |
| GPIO23 | U1 → LCD1 pin 4 LCD_RST | sortie, actif LOW |

**Total :** 14 GPIO sans ruban LED, 15 GPIO avec `GPIO6` pour le WS2812B. Les interruptions `INTA/INTB` du MCP sont optionnelles et ajoutent 0 ou 2 GPIO.

## MCP23017 U2 → switches

| U2 MCP23017 | Composant | Autre contact |
|---|---|---|
| GPA0 | SW1 Gateron | GND |
| GPA1 | SW2 Gateron | GND |
| GPA2 | SW3 Gateron | GND |
| GPA3 | SW4 Gateron | GND |
| GPA4 | SW5 Gateron | GND |
| GPA5 | SW6 Gateron | GND |

Configurer ces six broches en `INPUT_PULLUP` : relâché = environ 3,3 V, appuyé = 0 V. L'ergot central de chaque Gateron est mécanique et reste non connecté.

## Alimentation et I²C

```text
J1 USB-C VBUS ── F1 ── +5V_SYS ── U1 5V
                              ├──── LCD1 pin 1 VCC
                              └──── LED1 +5V si présent

U1 3V3 ───────────────────── U2 VCC
                              └──── pull-up I²C 4,7 kΩ si absentes du module

U1 GPIO16 ────────────────── U2 SDA
U1 GPIO17 ────────────────── U2 SCL
U2 A0, A1, A2 ────────────── GND → adresse 0x20

Toutes les broches GND ───── masse commune 0 V
```

## LCD1 TFT ST7796U + MicroSD

| Pin LCD1 | Nom | Va vers |
|---:|---|---|
| 1 | VCC | `+5V_SYS` |
| 2 | GND | `GND` |
| 3 | LCD_CS | U1 GPIO21 |
| 4 | LCD_RST | U1 GPIO23 |
| 5 | LCD_RS/DC | U1 GPIO22 |
| 6 | SDI/MOSI | U1 GPIO19 |
| 7 | SCK | U1 GPIO18 |
| 8 | LED | U1 GPIO10, après vérification du module |
| 9 | SDO/MISO | U1 GPIO20 |
| 10–13 | CTP | non connectées |
| 14 | SD_CS | U1 GPIO11 |

## Quatre EC11 avec poussoir

| EC11 | A | B | C | SW1 (appui) | SW2 |
|---|---|---|---|---|---|
| ENC1 | U1 GPIO0 | U1 GPIO1 | GND | U2 GPA6 | GND |
| ENC2 | U1 GPIO2 | U1 GPIO3 | GND | U2 GPB0 | GND |
| ENC3 | U2 GPB3 | U2 GPB4 | GND | U2 GPB1 | GND |
| ENC4 | U2 GPB5 | U2 GPB6 | GND | U2 GPB2 | GND |

Configurer A, B et SW1 en entrées numériques avec rappel à 3,3 V. C et SW2 vont à la masse. Le modèle mécanique nu utilise cinq contacts et aucune alimentation. Repérer les contacts avant de souder.

Lire régulièrement le port B pour décoder ENC3 et ENC4. Les 14 entrées utilisables du MCP23017 sont occupées. GPA7 et GPB7 restent disponibles en sortie. [Note Microchip](https://support.microchip.com/s/article/GPA7---GPB7-Cannot-Be-Used-as-Inputs-In-MCP23017)

## WS2812B optionnel

```text
U1 GPIO6 ── R3 = 330 Ω ── LED1 DIN
LED1 +5V ───────────────── +5V puissance
LED1 GND ───────────────── GND commun
LED1 DOUT ──────────────── DIN du segment suivant
```

Le montage utilise volontairement le GPIO 3,3 V directement, sans convertisseur externe. Tester avec le ruban réel avant la soudure définitive.
