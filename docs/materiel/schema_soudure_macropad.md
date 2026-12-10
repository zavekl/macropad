> **Plan de conception à quatre encodeurs.** Le firmware livré cible trois encodeurs et un brochage différent. Voir [le brochage du firmware](prototype.md) avant montage.

# Plan de câblage pour soudure — MacroPad

Ce document est prévu pour un montage sur plaque à pastilles, plaque perforée ou câblage volant. Il ne suppose pas l'utilisation de KiCad.

## 1. Nomenclature des composants

| Repère | Composant à reconnaître | Rôle |
|---|---|---|
| `J1` | Connecteur femelle USB-C ou breakout USB-C | entrée 5 V |
| `F1` | Polyfusible réarmable, valeur selon le courant total | protection du 5 V |
| `R1`, `R2` | 2 résistances de `5,1 kΩ` | résistances USB-C `CC1` et `CC2` |
| `C1` | Condensateur céramique `100 nF` | découplage haute fréquence |
| `C2` | Condensateur électrolytique `470 à 1000 µF` | réserve sur le 5 V |
| `U1` | Carte de développement ESP32-C6-N16 | microcontrôleur |
| `U2` | Module d'extension GPIO MCP23017 | 16 E/S numériques pour les commandes |
| `LCD1` | Écran TFT ST7796U + MicroSD | affichage et stockage |
| `SW1` à `SW6` | Switches mécaniques Gateron G Pro 3.0 | six boutons |
| `ENC1` à `ENC4` | Encodeurs mécaniques EC11 avec bouton poussoir | rotation et appui |
| `R3` | Résistance série `330 Ω` | protection de `DIN` WS2812B |
| `C3` | Condensateur électrolytique `470 à 1000 µF`, optionnel | réserve du ruban LED |
| `LED1` | Ruban WS2812B, optionnel | éclairage adressable |


## 2. Vue globale avec les noms des composants

```mermaid
flowchart LR
    J1["J1 — USB-C femelle\nVBUS / GND / CC1 / CC2"]
    F1["F1 — Polyfusible\n+5 V protégé"]
    R1["R1 — 5,1 kΩ\nCC1 → GND"]
    R2["R2 — 5,1 kΩ\nCC2 → GND"]
    C1["C1 — 100 nF\n+5 V ↔ GND"]
    C2["C2 — 470–1000 µF\n+5 V ↔ GND"]
    U1["U1 — ESP32-C6-N16\nlogique 3,3 V"]
    U2["U2 — Module MCP23017\nVCC / GND / SDA / SCL\nGPA0…GPB7"]
    LCD1["LCD1 — TFT ST7796U\nconnecteur 14 broches"]
    SW["SW1…SW6 — Gateron\n2 contacts + 1 ergot mécanique"]
    ENC["ENC1 à ENC4 · EC11 avec poussoir"]
    R3["R3 — 330 Ω\nligne DATA"]
    LED1["LED1 — Ruban WS2812B\n+5 V / DIN / GND"]
    GND["Barre GND commune\n0 V"]
    V5["Barre +5V_SYS\n5 V"]
    V3["Barre +3V3\n3,3 V"]

    J1 -->|"VBUS 5 V"| F1 --> V5
    J1 -->|"GND"| GND
    J1 -->|"CC1"| R1 --> GND
    J1 -->|"CC2"| R2 --> GND
    V5 --- C1 --- GND
    V5 --- C2 --- GND
    V5 -->|"entrée 5 V"| U1
    U1 -->|"sortie 3,3 V de la carte"| V3
    U1 --- GND
    V3 -->|"VCC = 3,3 V"| U2
    U2 --- GND
    V5 -->|"pin 1 VCC = 5 V"| LCD1
    LCD1 --- GND
    U1 -->|"SPI + commandes"| LCD1
    U2 -->|"GPA0…GPA5"| SW
    SW -->|"second contact"| GND

    ENC -->|"ENC1/2 · A/B"| U1
    ENC -->|"ENC3/4 · A/B et quatre boutons"| U2
    ENC --- GND
    U1 -->|"GPIO6, DATA 3,3 V"| R3 -->|"DIN direct"| LED1
    V5 -->|"alimentation puissance"| LED1
    LED1 --- GND
```

## 3. Repérage des fils

| Couleur conseillée | Nom du fil | Tension |
|---|---|---:|
| rouge épais | `+5V_SYS` | 5 V |
| orange | `+3V3` | 3,3 V |
| noir | `GND` | 0 V |
| bleu | `I2C_SDA`, `I2C_SCL` | 0 / 3,3 V |
| jaune | `SPI_SCK`, `SPI_MOSI`, `SPI_MISO` | 0 / 3,3 V |
| vert | `SW1_SIGNAL` à `SW6_SIGNAL` | HIGH ≈ 3,3 V ou LOW = 0 V |
| violet | phases EC11 A/B | 0 / 3,3 V |
| blanc | `LED_DATA` | 3,3 V direct vers `DIN` via `R3` |

Faire deux petites barres de distribution sur la plaque : une barre `+5V_SYS` et une barre `GND`. Toutes les masses doivent revenir à la barre `GND`.

## 4. Câblage de J1 — USB-C

```text
J1 — USB-C femelle / breakout

J1.VBUS ───────── F1 ───────── +5V_SYS
J1.GND  ────────────────────── GND

J1.CC1  ───────── R1 = 5,1 kΩ ───────── GND
J1.CC2  ───────── R2 = 5,1 kΩ ───────── GND

J1.D+   ───────── non connecté
J1.D−   ───────── non connecté
J1.SHIELD ─────── GND ou châssis
```

Ajouter près de `F1` :

```text
C1 = 100 nF entre +5V_SYS et GND
C2 = 470 à 1000 µF entre +5V_SYS et GND
```

`C2` est polarisé : la patte `+` va sur `+5V_SYS` et la patte `−` sur `GND`.

Le courant disponible dépend du chargeur USB-C. Pour un ruban WS2812B long, prévoir une alimentation 5 V adaptée et éventuellement une arrivée 5 V séparée.

## 5. Câblage de U1 — ESP32-C6-N16

Utiliser les noms imprimés sur la carte (`5V`, `3V3`, `GND`, `GPIO0`, etc.). Ne pas se fier uniquement à l'ordre physique des broches.

| Broche U1 | Fil à souder | Composant connecté | Direction U1 | Tension |
|---|---|---|---|---:|
| `5V` / `VBUS` | `+5V_SYS` | F1, LCD1, alimentation générale | entrée | 5 V |
| `3V3` | `+3V3` | U2 et pull-up I²C | sortie régulée | 3,3 V |
| `GND` | `GND` | barre GND | référence | 0 V |
| `GPIO0` | `ENC1_A` | phase EC11 | entrée avec rappel | 0 / 3,3 V |
| `GPIO1` | `ENC1_B` | phase EC11 | entrée avec rappel | 0 / 3,3 V |
| `GPIO2` | `ENC2_A` | phase EC11 | entrée avec rappel | 0 / 3,3 V |
| `GPIO3` | `ENC2_B` | phase EC11 | entrée avec rappel | 0 / 3,3 V |
| `GPIO18` | `SPI_SCK` | LCD1 pin 7 | sortie | 0/3,3 V |
| `GPIO19` | `SPI_MOSI` | LCD1 pin 6 | sortie | 0/3,3 V |
| `GPIO20` | `SPI_MISO` | LCD1 pin 9 | entrée | 0/3,3 V |
| `GPIO21` | `TFT_CS` | LCD1 pin 3 | sortie, LOW actif | 0/3,3 V |
| `GPIO22` | `TFT_DC` | LCD1 pin 5 | sortie | 0/3,3 V |
| `GPIO23` | `TFT_RST` | LCD1 pin 4 | sortie, LOW reset | 0/3,3 V |
| `GPIO10` | `TFT_BL` | LCD1 pin 8 | sortie/PWM possible | à vérifier |
| `GPIO11` | `SD_CS` | LCD1 pin 14 | sortie, LOW actif | 0/3,3 V |
| `GPIO16` | `I2C_SDA` | U2 `SDA` | bidirectionnel | 0/3,3 V |
| `GPIO17` | `I2C_SCL` | U2 `SCL` | sortie I²C | 0/3,3 V |
| `GPIO6` | `LED_DATA` | `R3` puis `LED1.DIN`, optionnel | sortie | 3,3 V |

Les broches `GPIO12` et `GPIO13` sont à conserver si l'USB natif de l'ESP32 est utilisé pour les données. Les GPIO de boot/strapping doivent être utilisés avec prudence.

## 6. Câblage de U2 — MCP23017 vers les six switches

### Alimentation et bus I²C

```text
U2.VCC ───────── +3V3
U2.GND ───────── GND
U2.SDA ───────── U1.GPIO16  (I2C_SDA)
U2.SCL ───────── U1.GPIO17  (I2C_SCL)

U2.A0 ────────── GND
U2.A1 ────────── GND
U2.A2 ────────── GND
```

Avec `A0=A1=A2=0`, l'adresse proposée est `0x20`. Vérifier les ponts de soudure et l'inscription du module réel.

Ajouter une seule paire de pull-up I²C si elle n'est pas déjà présente sur U2 :

```text
R4 = 4,7 kΩ entre I2C_SDA et +3V3
R5 = 4,7 kΩ entre I2C_SCL et +3V3
```

### Un switch, répété six fois

```text
U2.GPA0 / SW1_SIGNAL ───── contact électrique A de SW1
GND                    ───── contact électrique B de SW1

U2.GPA1 / SW2_SIGNAL ───── contact électrique A de SW2
GND                    ───── contact électrique B de SW2

U2.GPA2 / SW3_SIGNAL ───── contact électrique A de SW3
GND                    ───── contact électrique B de SW3

U2.GPA3 / SW4_SIGNAL ───── contact électrique A de SW4
GND                    ───── contact électrique B de SW4

U2.GPA4 / SW5_SIGNAL ───── contact électrique A de SW5
GND                    ───── contact électrique B de SW5

U2.GPA5 / SW6_SIGNAL ───── contact électrique A de SW6
GND                    ───── contact électrique B de SW6
```

Pour chaque Gateron :

- les deux contacts métalliques sont interchangeables ;
- l'entrée MCP est configurée en `INPUT_PULLUP` ;
- switch relâché : environ `3,3 V` ;
- switch appuyé : environ `0 V` ;
- l'ergot central est mécanique et reste non connecté.

Les huit entrées restantes du MCP23017 servent aux EC11. GPA7 et GPB7 sont réservées aux sorties.

## 7. Câblage des quatre EC11 avec poussoir

| EC11 | A | B | C | SW1 (appui) | SW2 |
|---|---|---|---|---|---|
| ENC1 | U1 GPIO0 | U1 GPIO1 | GND | U2 GPA6 | GND |
| ENC2 | U1 GPIO2 | U1 GPIO3 | GND | U2 GPB0 | GND |
| ENC3 | U2 GPB3 | U2 GPB4 | GND | U2 GPB1 | GND |
| ENC4 | U2 GPB5 | U2 GPB6 | GND | U2 GPB2 | GND |

Configurer A, B et SW1 en entrées numériques avec rappel à 3,3 V. C et SW2 vont à la masse. Le modèle mécanique nu utilise cinq contacts et aucune alimentation. Repérer les contacts avant de souder.

Lire régulièrement le port B pour décoder ENC3 et ENC4. Les 14 entrées utilisables du MCP23017 sont occupées. GPA7 et GPB7 restent disponibles en sortie. [Note Microchip](https://support.microchip.com/s/article/GPA7---GPB7-Cannot-Be-Used-as-Inputs-In-MCP23017)

## 8. Câblage de LCD1 — écran TFT ST7796U + MicroSD

Le connecteur de l'écran est repéré de `1` à `14` dans la documentation du module.

```text
LCD1 pin 1  VCC        ───── +5V_SYS
LCD1 pin 2  GND        ───── GND
LCD1 pin 3  LCD_CS     ───── U1.GPIO21 / TFT_CS
LCD1 pin 4  LCD_RST    ───── U1.GPIO23 / TFT_RST
LCD1 pin 5  LCD_RS/DC  ───── U1.GPIO22 / TFT_DC
LCD1 pin 6  SDI/MOSI   ───── U1.GPIO19 / SPI_MOSI
LCD1 pin 7  SCK        ───── U1.GPIO18 / SPI_SCK
LCD1 pin 8  LED        ───── U1.GPIO10 / TFT_BL, après vérification
LCD1 pin 9  SDO/MISO   ───── U1.GPIO20 / SPI_MISO
LCD1 pin 10 CTP_SCL    ───── non connecté
LCD1 pin 11 CTP_RST    ───── non connecté
LCD1 pin 12 CTP_SDA    ───── non connecté
LCD1 pin 13 CTP_INT    ───── non connecté
LCD1 pin 14 SD_CS      ───── U1.GPIO11 / SD_CS
```

Le TFT est alimenté en `5 V`, mais les signaux provenant de l'ESP32 sont en `3,3 V`. Le module est annoncé compatible 3,3 V / 5 V ; confirmer la présence de son convertisseur de niveau avant le montage définitif.

La broche `LED` est à vérifier sur le module réel. Si elle commande déjà un transistor de rétroéclairage, le PWM de `GPIO10` peut convenir. Si elle est reliée directement aux LED de rétroéclairage, utiliser un MOSFET et ne jamais faire passer environ `95 mA` dans le GPIO.

## 9. Câblage optionnel de LED1 — WS2812B

```text
U1.GPIO6 / LED_DATA ───── R3 = 330 Ω ───── LED1.DIN

LED1.+5V ───────────── +5V d'alimentation puissance
LED1.GND ───────────── GND commun
LED1.DOUT ───────────── vers DIN d'un éventuel segment suivant
C3 = 470–1000 µF entre LED1.+5V et LED1.GND
```

Le sens du ruban est `DIN → DOUT`. Ne pas brancher le GPIO sur `DOUT`. Un ruban de 144 LED peut demander plusieurs ampères à pleine luminosité : une alimentation USB-C ordinaire ne suffit pas nécessairement.

## 10. Ordre conseillé pour la soudure

1. Souder les deux barres `GND` et `+5V_SYS` sur la plaque.
2. Souder `J1`, `F1`, `R1`, `R2`, `C1` et `C2`, puis vérifier au multimètre qu'il n'y a pas de court-circuit entre 5 V et GND.
3. Brancher l'USB-C sans les autres modules et vérifier `+5V_SYS`.
4. Installer `U1`, puis vérifier `+3V3` et `GND`.
5. Souder `U2` et le bus `I2C_SDA/I2C_SCL`.
6. Souder un seul switch sur `GPA0` et tester la lecture avant de reproduire SW2 à SW6.
7. Souder et tester un EC11 à la fois. Vérifier la rotation et l'appui sur l'axe.
8. Souder l'écran `LCD1`, sans connecter la broche `LED` tant que sa fonction n'est pas confirmée.
9. Ajouter le ruban WS2812B en dernier, avec `R3`, `C3` et une alimentation adaptée.

Avant chaque mise sous tension, contrôler au multimètre : absence de court-circuit `+5V_SYS/GND`, absence de 5 V sur les entrées numériques, et continuité de chaque fil jusqu'au bon composant.
