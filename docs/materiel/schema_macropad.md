> **Plan de conception à quatre encodeurs.** Le firmware livré cible trois encodeurs et un brochage différent. Voir [le brochage du firmware](prototype.md) avant montage.

# Schéma électrique proposé — MacroPad

> Ce schéma est prévu pour une réalisation par soudure manuelle. Le plan de câblage détaillé avec les noms physiques des composants se trouve dans [schema_soudure_macropad.md](schema_soudure_macropad.md).

![Grande planche avec composants et fils](schema_macropad_grande_planche.svg)

Le tableau pin-à-pin est aussi disponible dans [schema_macropad_connexions.md](schema_macropad_connexions.md).

Ce document décrit un câblage fonctionnel proposé pour :

- une carte **ESP32-C6-N16** ;
- un écran TFT IPS 3,5 pouces **ST7796U + MicroSD** ;
- six switches mécaniques **Gateron G Pro 3.0** ;
- quatre encodeurs EC11 avec poussoir ;
- un module d'extension GPIO **MCP23017** ;
- un connecteur USB-C utilisé comme entrée d'alimentation 5 V ;
- le ruban WS2812B du projet, en option.

Les quatre EC11 et leurs poussoirs figurent sur la grande planche et dans le tableau de la section 5.

> Mermaid est utilisé ici comme schéma fonctionnel lisible. Pour une soudure manuelle, suivre en priorité le plan détaillé et repérer chaque composant avec son repère (`J1`, `U1`, `U2`, `SW1`, `ENC1`, etc.).

## 1. Schéma fonctionnel principal

```mermaid
flowchart LR
    J1["J1 USB-C\nAlimentation seule"]
    PROT["Protection d'entrée\nF1 + TVS optionnelle\nCbulk"]
    V5["Rail +5V_SYS\n5 V DC"]
    V3["Régulateur de la carte\nRail +3V3\n3,3 V DC"]
    GND["GND commun\n0 V"]
    MCU["ESP32-C6-N16\nGPIO : 3,3 V\nSPI + I2C"]

    MCP["MCP23017\n16 E/S numériques\nVCC = +3V3\nAdresse 0x20"]
    SW["SW1 à SW6\nGateron SPST-NO\nactifs à LOW"]
    ENC["ENC1 à ENC4 · EC11 avec poussoir"]

    TFT["TFT ST7796U + MicroSD\nVCC = +5 V\nSPI partagé"]
    STRIP["Ruban WS2812B\n+5 V / DIN / GND\noptionnel"]

    J1 -->|"VBUS : 5 V"| PROT
    J1 -->|"GND : 0 V"| GND
    J1 -.->|"CC1, CC2 : Rd 5,1 kΩ vers GND"| GND
    PROT -->|"+5 V protégé"| V5
    V5 -->|"Entrée 5 V de la carte"| MCU
    MCU -->|"3,3 V régulé"| V3
    MCU --- GND

    V5 -->|"5 V"| TFT
    V3 -->|"3,3 V"| MCP

    GND --- MCP
    GND --- ENC
    GND --- TFT

    MCU -->|"I2C_SDA / I2C_SCL"| MCP
    MCP -->|"MCP_GPA0 à MCP_GPA5"| SW
    SW -->|"contact vers GND"| GND
    ENC -->|"ENC1/2 · A/B"| MCU
    ENC -->|"ENC3/4 · A/B et quatre boutons"| MCP

    MCU -->|"SPI_SCK, SPI_MOSI, SPI_MISO\nTFT_CS, TFT_DC, TFT_RST, SD_CS, TFT_BL"| TFT
    MCU -->|"GPIO6 / LED_DATA : 3,3 V\nR série 330 Ω"| STRIP
    V5 -->|"alimentation séparée"| STRIP
    GND --- STRIP
```

## 2. Entrée USB-C et distribution des tensions

Le connecteur USB-C est utilisé ici **uniquement pour l'alimentation**. Les lignes USB D+ et D− restent non connectées dans cette proposition.

```mermaid
flowchart TB
    USB["J1 USB-C réceptacle\nVBUS = 5 V nominal"]
    CC["CC1 et CC2\n2 × Rd = 5,1 kΩ\nvers GND"]
    FUSE["F1\npolyfusible adapté au courant"]
    TVS["D1 TVS 5 V\noptionnelle"]
    CAP["C1 100 nF + C2 470 à 1000 µF\nprès de l'entrée"]
    RAIL["+5V_SYS\n5 V DC"]
    BOARD["ESP32-C6\nentrée 5 V / VBUS"]
    TFT["TFT\nVCC = 5 V"]
    LED["WS2812B\n+5 V, si installé"]
    REG["Régulateur 3,3 V\nde la carte ESP32"]
    LOGIC["+3V3\nMCP, pull-up I2C"]
    GND["GND commun\n0 V"]

    USB -->|"VBUS"| FUSE --> RAIL
    USB -->|"GND"| GND
    USB --> CC
    CC --> GND
    RAIL --- TVS
    TVS --- GND
    RAIL --- CAP
    CAP --- GND
    RAIL --> BOARD
    RAIL --> TFT
    RAIL --> LED
    BOARD --> REG --> LOGIC
    GND --- BOARD
    GND --- TFT
    GND --- LED
```

### Brochage USB-C à prévoir

| Groupe USB-C | Connexion proposée | Tension / remarque |
|---|---|---|
| VBUS | F1 puis `+5V_SYS` | 5 V nominal ; ne pas dépasser la tension admissible de la carte |
| GND | `GND` commun | 0 V, référence de tous les signaux |
| CC1 | Résistance `Rd = 5,1 kΩ` vers GND | indique que le montage est un récepteur USB-C |
| CC2 | Résistance `Rd = 5,1 kΩ` vers GND | même fonction que CC1 |
| D+ / D− | N/C dans ce projet | aucune donnée USB sur ce connecteur d'alimentation |
| Blindage | GND ou châssis selon le boîtier | à décider selon la mécanique et les parasites |

Le courant disponible dépend du chargeur et du câble USB-C. Le ruban WS2812B ne doit pas être dimensionné comme une petite charge logique : un ruban long ou un blanc à pleine puissance nécessite une alimentation 5 V séparée.

## 3. Proposition d'allocation des GPIO ESP32-C6

Les numéros ci-dessous constituent une proposition de départ basée sur les capacités décrites dans `ESP32-C6-N16-DevKitC-1.md`. Il faut confirmer le pinout physique exact de la carte avant le routage.

| GPIO ESP32-C6 | Net | Direction ESP32 | Usage | Niveau attendu |
|---:|---|---|---|---|
| GPIO0 | `ENC1_A` | Entrée numérique | phase EC11 | 0 / 3,3 V |
| GPIO1 | `ENC1_B` | Entrée numérique | phase EC11 | 0 / 3,3 V |
| GPIO2 | `ENC2_A` | Entrée numérique | phase EC11 | 0 / 3,3 V |
| GPIO3 | `ENC2_B` | Entrée numérique | phase EC11 | 0 / 3,3 V |
| GPIO18 | `SPI_SCK` | Sortie | horloge TFT + MicroSD | 0 / 3,3 V |
| GPIO19 | `SPI_MOSI` | Sortie | données ESP32 vers TFT + MicroSD | 0 / 3,3 V |
| GPIO20 | `SPI_MISO` | Entrée | données TFT / MicroSD vers ESP32 | 0 / 3,3 V |
| GPIO21 | `TFT_CS` | Sortie | sélection LCD, actif à LOW | 0 / 3,3 V |
| GPIO22 | `TFT_DC` | Sortie | commande / donnée LCD | 0 / 3,3 V |
| GPIO23 | `TFT_RST` | Sortie | reset LCD, actif à LOW | 0 / 3,3 V |
| GPIO10 | `TFT_BL` | Sortie PWM possible | commande rétroéclairage | à vérifier sur le module |
| GPIO11 | `SD_CS` | Sortie | sélection MicroSD, actif à LOW | 0 / 3,3 V |
| GPIO16 | `I2C_SDA` | Bidirectionnel | données I²C vers MCP23017 | bus tiré vers 3,3 V |
| GPIO17 | `I2C_SCL` | Sortie open-drain | horloge I²C | bus tiré vers 3,3 V |
| GPIO6 | `LED_DATA` | Sortie | données WS2812B optionnelles, directes | 3,3 V via `RDATA = 330 Ω` |
| GPIO7 ou GPIO15 | `MCP_INTA/B` optionnel | Entrée | interruption MCP23017 | 0 / 3,3 V |

### Comptage explicite des GPIO ESP32

Le MCP23017 économise les GPIO de l'ESP32 : les six switches utilisent `GPA0` à `GPA5` du MCP, pas six GPIO ESP32 supplémentaires.

| Groupe | GPIO ESP32 utilisés | Nombre |
|---|---|---:|
| Phases A/B de ENC1 et ENC2 | `GPIO0`, `GPIO1`, `GPIO2`, `GPIO3` | 4 |
| Bus SPI TFT + MicroSD | `GPIO18`, `GPIO19`, `GPIO20` | 3 |
| Commandes TFT + MicroSD | `GPIO21`, `GPIO22`, `GPIO23`, `GPIO10`, `GPIO11` | 5 |
| Bus I²C vers MCP23017 | `GPIO16`, `GPIO17` | 2 |
| Ruban WS2812B, optionnel | `GPIO6` | 1 |
| **Total sans ruban LED** | — | **14 GPIO** |
| **Total avec ruban LED** | — | **15 GPIO** |
| Interruptions MCP, optionnelles | `GPIO7`, `GPIO15` | +2 |

#### Vue GPIO numérotée

```mermaid
flowchart TB
    subgraph UTIL["GPIO ESP32 utilisés — 14 de base + 1 optionnel"]
        G0["GPIO0 — ENC1_A"]
        G1["GPIO1 — ENC1_B"]
        G2["GPIO2 — ENC2_A"]
        G3["GPIO3 — ENC2_B"]
        G6["GPIO6 — LED_DATA direct, optionnel"]
        G10["GPIO10 — TFT_BL"]
        G11["GPIO11 — SD_CS"]
        G16["GPIO16 — I2C_SDA"]
        G17["GPIO17 — I2C_SCL"]
        G18["GPIO18 — SPI_SCK"]
        G19["GPIO19 — SPI_MOSI"]
        G20["GPIO20 — SPI_MISO"]
        G21["GPIO21 — TFT_CS"]
        G22["GPIO22 — TFT_DC"]
        G23["GPIO23 — TFT_RST"]
    end
    subgraph MCPGPIO["GPIO du MCP23017 — 16 au total"]
        MA["GPA0…GPA5 — SW1…SW6\n6 utilisés"]
        MB["GPA6 + GPB0…GPB6\n4 poussoirs et 4 phases EC11"]
    end
    I2C["GPIO16 + GPIO17\nseulement 2 fils vers U2"]
    I2C --> MCPGPIO
```

### État de chaque GPIO exposé

| GPIO | État dans cette proposition | Utilisation / remarque |
|---:|---|---|
| 0 | utilisé | `ENC1_A` |
| 1 | utilisé | `ENC1_B` |
| 2 | utilisé | `ENC2_A` |
| 3 | utilisé | `ENC2_B` |
| 4 | libre avec prudence | ADC / strapping / JTAG |
| 5 | libre avec prudence | ADC / strapping / JTAG |
| 6 | utilisé optionnel | `LED_DATA`, JTAG à désactiver si nécessaire |
| 7 | libre ou `MCP_INTA` optionnel | JTAG |
| 8 | libre avec prudence | strapping / boot |
| 9 | libre avec prudence | BOOT / strapping |
| 10 | utilisé | `TFT_BL` |
| 11 | utilisé | `SD_CS` |
| 12 | réservé si USB utilisé | USB D− |
| 13 | réservé si USB utilisé | USB D+ |
| 15 | libre ou `MCP_INTB` optionnel | strapping / JTAG |
| 16 | utilisé | `I2C_SDA`, UART0 par défaut à désactiver/remapper |
| 17 | utilisé | `I2C_SCL`, UART0 par défaut à désactiver/remapper |
| 18 | utilisé | `SPI_SCK` |
| 19 | utilisé | `SPI_MOSI` |
| 20 | utilisé | `SPI_MISO` |
| 21 | utilisé | `TFT_CS` |
| 22 | utilisé | `TFT_DC` |
| 23 | utilisé | `TFT_RST` |

Il reste donc **8 GPIO non utilisés ou réservés** dans la liste exposée (`GPIO4`, `GPIO5`, `GPIO7`, `GPIO8`, `GPIO9`, `GPIO12`, `GPIO13`, `GPIO15`), mais certains ne sont pas libres en pratique si le boot, l'USB ou le JTAG sont nécessaires.

### Réserves et précautions

- `GPIO12` et `GPIO13` sont à réserver si l'USB natif de l'ESP32-C6 est utilisé pour les données.
- `GPIO8`, `GPIO9`, `GPIO4`, `GPIO5` et `GPIO15` ont des fonctions de boot/strapping ou JTAG : éviter de les utiliser pour les signaux principaux sans vérifier le niveau au démarrage.
- `GPIO16` et `GPIO17` sont associés à l'UART0 par défaut ; ils peuvent être réaffectés à l'I²C si l'UART n'est pas utilisé.
- `GPIO6` est relié directement au `DIN` des WS2812B via une résistance série de `330 Ω`, sans convertisseur 3,3 V → 5 V dans cette proposition. Il faut désactiver le JTAG si celui-ci est utilisé sur cette broche.

## 4. MCP23017 et les six switches

### Alimentation et I²C

| Broche / net MCP23017 | Connexion | Direction / tension |
|---|---|---|
| `VCC` | `+3V3` | alimentation 3,3 V |
| `GND` | `GND` | 0 V commun |
| `SDA` | `I2C_SDA` | bidirectionnel, niveaux 0 / 3,3 V |
| `SCL` | `I2C_SCL` | horloge I²C, niveaux 0 / 3,3 V |
| `A0`, `A1`, `A2` | GND | adresse proposée `0x20` |
| `INTA`, `INTB` | N/C au minimum, ou GPIO ESP32 optionnels | sorties MCP, actives selon configuration |

Les résistances pull-up I²C, typiquement `4,7 kΩ` vers `+3V3`, ne doivent être présentes qu'une seule fois sur le bus ou être vérifiées sur le module réel. Ne jamais tirer directement `SDA` ou `SCL` vers 5 V côté ESP32.

### Affectation des 16 E/S du MCP23017

| GPIO MCP23017 | Net / composant | Configuration proposée | État électrique |
|---|---|---|---|
| `GPA0` | `SW1_SIGNAL` | entrée avec pull-up | relâché = 3,3 V ; appuyé = 0 V |
| `GPA1` | `SW2_SIGNAL` | entrée avec pull-up | relâché = 3,3 V ; appuyé = 0 V |
| `GPA2` | `SW3_SIGNAL` | entrée avec pull-up | relâché = 3,3 V ; appuyé = 0 V |
| `GPA3` | `SW4_SIGNAL` | entrée avec pull-up | relâché = 3,3 V ; appuyé = 0 V |
| `GPA4` | `SW5_SIGNAL` | entrée avec pull-up | relâché = 3,3 V ; appuyé = 0 V |
| `GPA5` | `SW6_SIGNAL` | entrée avec pull-up | relâché = 3,3 V ; appuyé = 0 V |
| `GPA6`, `GPB0` à `GPB2` | poussoirs ENC1 à ENC4 | entrées avec rappel | 0 / 3,3 V |
| `GPB3` à `GPB6` | phases des ENC3/4 | entrées avec rappel | 0 / 3,3 V |
| `GPA7`, `GPB7` | réserve | sorties uniquement | 0 / 3,3 V |

Chaque Gateron se câble comme un contact **SPST normalement ouvert** :

```text
MCP_GPAx / SWx_SIGNAL ─── contact SWx ─── GND
```

Le troisième ergot du switch Gateron est **mécanique uniquement**. Il ne doit être relié ni à `GND`, ni à `+3V3`, ni à un GPIO.

La logique est active à l'état bas :

| Switch | Contact | Lecture du GPIO MCP |
|---|---|---:|
| relâché | ouvert | HIGH ≈ 3,3 V |
| appuyé | fermé vers GND | LOW ≈ 0 V |

Prévoir un anti-rebond logiciel d'environ 5 à 20 ms. Les contacts des switches sont passifs : ils ne fournissent aucune tension par eux-mêmes.

## 5. Quatre EC11 avec poussoir

| EC11 | A | B | C | SW1 (appui) | SW2 |
|---|---|---|---|---|---|
| ENC1 | U1 GPIO0 | U1 GPIO1 | GND | U2 GPA6 | GND |
| ENC2 | U1 GPIO2 | U1 GPIO3 | GND | U2 GPB0 | GND |
| ENC3 | U2 GPB3 | U2 GPB4 | GND | U2 GPB1 | GND |
| ENC4 | U2 GPB5 | U2 GPB6 | GND | U2 GPB2 | GND |

Configurer A, B et SW1 en entrées numériques avec rappel à 3,3 V. C et SW2 vont à la masse. Le modèle mécanique nu utilise cinq contacts et aucune alimentation. Repérer les contacts avant de souder.

Lire régulièrement le port B pour décoder ENC3 et ENC4. Les 14 entrées utilisables du MCP23017 sont occupées. GPA7 et GPB7 restent disponibles en sortie. [Note Microchip](https://support.microchip.com/s/article/GPA7---GPB7-Cannot-Be-Used-as-Inputs-In-MCP23017)

## 6. Écran TFT ST7796U + MicroSD

Le TFT est alimenté en 5 V, tandis que les signaux logiques proposés par l'ESP32 sont en 3,3 V. Le fichier du projet indique que le module possède une adaptation de niveau compatible 3,3 V / 5 V ; cela doit être confirmé sur le PCB réel.

| Pin TFT | Nom module | Net proposé | Direction côté ESP32 | Tension / fonction |
|---:|---|---|---|---|
| 1 | `VCC` | `+5V_SYS` | alimentation | 5 V |
| 2 | `GND` | `GND` | alimentation | 0 V |
| 3 | `LCD_CS` | `TFT_CS` → GPIO21 | sortie | 0 / 3,3 V, actif LOW |
| 4 | `LCD_RST` | `TFT_RST` → GPIO23 | sortie | 0 / 3,3 V, reset LOW |
| 5 | `LCD_RS` / `DC` | `TFT_DC` → GPIO22 | sortie | LOW commande, HIGH donnée |
| 6 | `SDI` / `MOSI` | `SPI_MOSI` → GPIO19 | sortie | 0 / 3,3 V |
| 7 | `SCK` | `SPI_SCK` → GPIO18 | sortie | 0 / 3,3 V |
| 8 | `LED` | `TFT_BL` → GPIO10 | sortie/PWM possible | vérifier le type exact de cette entrée |
| 9 | `SDO` / `MISO` | `SPI_MISO` → GPIO20 | entrée | 0 / 3,3 V |
| 10 | `CTP_SCL` | N/C | — | tactile non utilisé |
| 11 | `CTP_RST` | N/C | — | tactile non utilisé |
| 12 | `CTP_SDA` | N/C | — | tactile non utilisé |
| 13 | `CTP_INT` | N/C | — | tactile non utilisé |
| 14 | `SD_CS` | `SD_CS` → GPIO11 | sortie | 0 / 3,3 V, actif LOW |

Le LCD et la MicroSD partagent obligatoirement `SPI_SCK`, `SPI_MOSI` et `SPI_MISO`. Ils sont séparés par `TFT_CS` et `SD_CS`.

Pour la broche `LED`, ne jamais faire passer directement le courant du rétroéclairage dans un GPIO. Si `LED` est une entrée logique du module, `GPIO10` peut la piloter en PWM. Si c'est une alimentation brute de LED, utiliser un MOSFET adapté et la commande du MOSFET depuis le GPIO.

## 7. Ruban WS2812B optionnel

Le ruban n'a besoin que d'une ligne de données, mais son alimentation peut devenir très importante.

```mermaid
flowchart LR
    MCU["GPIO6\n3,3 V"]
    R["RDATA\n330 Ω typique"]
    DIN["DIN ruban\nGPIO direct 3,3 V"]
    PIX["WS2812B\nLED1 → LED2 → ..."]
    DOUT["DOUT\nvers DIN suivant"]
    V5["+5V_SYS\nalimentation puissance"]
    G["GND commun"]
    C["Cbulk\n470 à 1000 µF\nprès du ruban"]

    MCU -->|"GPIO6 : signal 3,3 V"| R --> DIN --> PIX --> DOUT
    V5 --> PIX
    V5 --- C --- G
    G --- MCU
    G --- PIX
```

| Point | Connexion | Niveau / remarque |
|---|---|---|
| `+5V` du ruban | `+5V_SYS` ou alimentation 5 V séparée | puissance, jamais un GPIO |
| `GND` du ruban | `GND` commun avec ESP32 | référence indispensable pour `DIN` |
| `DIN` | `GPIO6` directement via `RDATA = 330 Ω` | signal logique 3,3 V fourni par le GPIO |
| `DOUT` | vers le `DIN` du segment suivant | sortie du ruban, pas vers l'ESP32 dans la configuration simple |
| `Cbulk` | `470 à 1000 µF` entre +5 V et GND au début du ruban | respecter la polarité |

Le courant maximal de dimensionnement est à calculer avec la référence exacte. Le schéma retient volontairement le raccordement direct 3,3 V → `DIN`, puisque c'est le fonctionnement souhaité pour ce montage ; il faudra le valider avec le ruban réel à la première mise sous tension.

```text
I_total = nombre_de_pixels × courant_maximal_par_pixel
```

À titre de dimensionnement conservateur, 144 pixels à 60 mA par pixel représenteraient environ 8,64 A à blanc maximal. Cette valeur n'est pas adaptée à une alimentation USB-C basique. Limiter la luminosité dans le firmware ne dispense pas de prévoir une alimentation et des pistes capables de supporter le scénario retenu.

## 9. Noms de nets à utiliser dans KiCad

```text
+5V_SYS
+3V3
GND

SPI_SCK
SPI_MOSI
SPI_MISO
TFT_CS
TFT_DC
TFT_RST
TFT_BL
SD_CS

I2C_SDA
I2C_SCL
MCP_INTA
MCP_INTB

SW1_SIGNAL
SW2_SIGNAL
SW3_SIGNAL
SW4_SIGNAL
SW5_SIGNAL
SW6_SIGNAL

ENC1_A, ENC1_B, ENC1_SW
ENC2_A, ENC2_B, ENC2_SW
ENC3_A, ENC3_B, ENC3_SW
ENC4_A, ENC4_B, ENC4_SW

LED_DATA
```

## 10. Checklist avant fabrication

- [ ] Confirmer le pinout physique exact de la carte ESP32-C6-N16.
- [ ] Vérifier visuellement que le module MCP23017 possède bien son adaptation de niveau et identifier ses résistances pull-up I²C.
- [ ] Vérifier l'adresse réelle du MCP23017 après configuration de `A0/A1/A2`.
- [ ] Vérifier que le TFT accepte effectivement les signaux 3,3 V sur son connecteur 14 broches.
- [ ] Vérifier si la broche TFT `LED` est une entrée de commande ou une sortie/alimentation de rétroéclairage.
- [ ] Dimensionner F1, le connecteur USB-C, les pistes 5 V et le câble selon le courant réel.
- [ ] Prévoir une alimentation 5 V séparée pour un ruban WS2812B long ou fortement lumineux.
- [ ] Ajouter les condensateurs de découplage près du TFT, du MCP23017, de l'ESP32 et du début du ruban.
- [ ] Tester le montage sur table avant de fabriquer le PCB.
