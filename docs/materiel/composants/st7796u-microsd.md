# Écran TFT IPS 3.5" — ST7796U — SPI — MicroSD

## 1. Présentation

Module écran TFT IPS couleur 3.5 pouces utilisant un contrôleur **ST7796U**.

Le module communique avec le microcontrôleur via une interface **SPI 4 fils**.

Il intègre également :

- un lecteur de carte **MicroSD / TF**
- un convertisseur de niveau logique permettant une utilisation avec des MCU **3.3 V ou 5 V**
- un connecteur principal **14 broches au pas de 2.54 mm**
- un connecteur FPC 0.5 mm
- éventuellement un contrôleur tactile capacitif **FT6336U** selon la version

> Dans ce projet, la version utilisée est **non tactile**.
>
> Les broches CTP ne sont donc pas utilisées.

---

# 2. Caractéristiques générales

| Paramètre | Valeur |
|---|---|
| Taille écran | 3.5 pouces |
| Technologie | TFT IPS |
| Résolution | 320 × 480 pixels |
| Couleurs | 65K |
| Contrôleur LCD | ST7796U |
| Interface LCD | SPI 4 fils |
| Zone active | 48.96 × 73.44 mm |
| Taille pixel | 0.153 × 0.153 mm |
| Angle de vision | Full viewing angle |
| Luminosité typique | 300 cd/m² |
| Rétroéclairage | 6 × LED blanches |
| Tension alimentation module | 5 V |
| Courant rétroéclairage | ~95 mA |
| Consommation annoncée | ~0.5 W |
| Température fonctionnement | -10 °C à +50 °C |
| Température stockage | -20 °C à +60 °C |
| Connecteur principal | 14 pins, pas 2.54 mm |
| Stockage externe | MicroSD / TF |
| Logique compatible | MCU 3.3 V / 5 V |

---

# 3. Brochage du connecteur 14 pins

## Convention de direction

Les directions indiquées ci-dessous sont données **du point de vue du microcontrôleur**.

- **OUTPUT** : signal envoyé par le MCU vers le module
- **INPUT** : signal reçu par le MCU depuis le module
- **POWER** : alimentation
- **N/C** : non connecté dans ce projet

| Pin | Nom | Direction MCU | Type | Description |
|---:|---|---|---|---|
| 1 | VCC | POWER | Alimentation | Alimentation positive du module, **5 V** |
| 2 | GND | POWER | Masse | Masse commune |
| 3 | LCD_CS | OUTPUT | Digital | Chip Select du contrôleur LCD. **Actif à LOW** |
| 4 | LCD_RST | OUTPUT | Digital | Reset matériel LCD. **Actif à LOW** |
| 5 | LCD_RS | OUTPUT | Digital | Sélection Commande / Donnée. LOW = commande, HIGH = donnée |
| 6 | SDI / MOSI | OUTPUT | SPI | Données MCU → LCD / MicroSD. Bus partagé LCD + SD |
| 7 | SCK | OUTPUT | SPI | Horloge SPI. Bus partagé LCD + SD |
| 8 | LED | OUTPUT | Digital / PWM | Commande du rétroéclairage LCD |
| 9 | SDO / MISO | INPUT | SPI | Données LCD / MicroSD → MCU. Bus partagé LCD + SD |
| 10 | CTP_SCL | N/C | I²C | Horloge tactile capacitif. Non utilisée sur version non tactile |
| 11 | CTP_RST | N/C | Digital | Reset tactile capacitif. Non utilisé |
| 12 | CTP_SDA | N/C | I²C | Données tactile capacitif. Non utilisées |
| 13 | CTP_INT | N/C | Digital | Interruption tactile. Non utilisée |
| 14 | SD_CS | OUTPUT | Digital | Chip Select carte MicroSD. **Actif à LOW** |

---

# 4. Signaux utilisés dans le projet

Comme l'écran est **non tactile**, seules les broches suivantes doivent être raccordées au microcontrôleur :

| Signal | Obligatoire | Fonction |
|---|---:|---|
| VCC | Oui | Alimentation 5 V |
| GND | Oui | Masse |
| LCD_CS | Oui | Sélection écran |
| LCD_RST | Oui | Reset écran |
| LCD_RS | Oui | Commande / données LCD |
| MOSI | Oui | Données SPI vers écran et SD |
| SCK | Oui | Horloge SPI |
| LED | Oui / optionnel | Contrôle rétroéclairage |
| MISO | Oui | Données SPI depuis carte SD / module |
| SD_CS | Oui | Sélection carte MicroSD |

Les pins suivantes restent non connectées :

- CTP_SCL
- CTP_RST
- CTP_SDA
- CTP_INT

---

# 5. Architecture du bus SPI

Le LCD et la carte MicroSD utilisent **le même bus SPI**.

```text
                    ┌───────────────────┐
                    │       MCU         │
                    │                   │
MOSI ───────────────┼──────────┬────────┼────>
                    │          │
                    │          ├── LCD MOSI
                    │          │
                    │          └── SD MOSI
                    │
SCK ────────────────┼──────────┬────────┼────>
                    │          │
                    │          ├── LCD SCK
                    │          │
                    │          └── SD SCK
                    │
MISO <──────────────┼──────────┬────────┼────
                    │          │
                    │          ├── LCD MISO
                    │          │
                    │          └── SD MISO
                    │
LCD_CS ─────────────┼──────────────> LCD CS
                    │
SD_CS ──────────────┼──────────────> SD CS
                    │
LCD_RS ─────────────┼──────────────> LCD D/C
                    │
LCD_RST ────────────┼──────────────> LCD RESET
                    │
LED ────────────────┼──────────────> Backlight
                    │
                    └───────────────────┘
```

## Important

Le LCD et la MicroSD partagent :

```text
MOSI
MISO
SCK
```

Mais possèdent chacun leur propre **Chip Select** :

```text
LCD_CS
SD_CS
```

Il ne faut sélectionner qu'un périphérique SPI à la fois.

État inactif :

```text
LCD_CS = HIGH
SD_CS  = HIGH
```

Pour communiquer avec l'écran :

```text
LCD_CS = LOW
SD_CS  = HIGH
```

Pour communiquer avec la MicroSD :

```text
LCD_CS = HIGH
SD_CS  = LOW
```

---

# 6. Interface LCD

Le contrôleur LCD est :

```text
ST7796U
```

Interface :

```text
SPI
```

Résolution native :

```text
320 × 480
```

Le signal `LCD_RS` est également communément appelé :

```text
DC
D/C
RS
A0
```

Il indique au contrôleur si l'octet transmis sur le bus SPI est une commande ou une donnée.

| LCD_RS | Signification |
|---:|---|
| LOW | Commande |
| HIGH | Donnée |

---

# 7. Reset LCD

La broche :

```text
LCD_RST
```

est active à l'état bas.

Reset :

```text
LCD_RST = LOW
```

Fonctionnement normal :

```text
LCD_RST = HIGH
```

Séquence typique :

```text
LCD_RST = HIGH
LCD_RST = LOW
attente
LCD_RST = HIGH
attente
initialisation ST7796U
```

---

# 8. Rétroéclairage

La pin :

```text
LED
```

contrôle le rétroéclairage de l'écran.

Elle peut être utilisée comme :

```text
ON / OFF
```

ou potentiellement :

```text
PWM
```

pour contrôler la luminosité.

Exemple :

```text
LED = HIGH
```

→ rétroéclairage activé.

## Important

Avant d'utiliser directement un GPIO PWM sur cette broche, vérifier que `LED` est bien une **entrée logique de commande** et non l'alimentation brute des LED de rétroéclairage.

Ne pas faire transiter le courant du rétroéclairage directement par un GPIO si la broche `LED` alimente réellement les LED.

Dans ce cas, utiliser un transistor ou MOSFET de commande adapté.

---

# 9. MicroSD

Le module possède un emplacement MicroSD / TF.

La MicroSD utilise le même bus SPI que le LCD.

Connexions :

| MicroSD | Connecteur module |
|---|---|
| MOSI | Pin 6 — SDI/MOSI |
| MISO | Pin 9 — SDO/MISO |
| SCK | Pin 7 — SCK |
| CS | Pin 14 — SD_CS |

La MicroSD est **obligatoire dans ce projet**.

Elle pourra notamment être utilisée pour stocker :

- images
- icônes
- animations
- configurations
- polices
- fichiers binaires
- ressources graphiques

Cela permet d'éviter de stocker toutes les ressources graphiques dans la Flash interne du microcontrôleur.

---

# 10. Partie tactile non utilisée

La documentation du PCB prévoit un contrôleur tactile capacitif :

```text
FT6336U
```

qui utiliserait une interface I²C.

Broches correspondantes :

| Pin | Signal | Fonction |
|---:|---|---|
| 10 | CTP_SCL | I²C Clock |
| 11 | CTP_RST | Reset tactile |
| 12 | CTP_SDA | I²C Data |
| 13 | CTP_INT | Interruption tactile |

Dans notre configuration :

```text
CTP_SCL = N/C
CTP_RST = N/C
CTP_SDA = N/C
CTP_INT = N/C
```

Ces GPIO ne doivent donc pas être réservés dans le schéma.

---

# 11. Nombre de GPIO nécessaires

Avec LCD + MicroSD + contrôle du rétroéclairage :

| Signal | GPIO MCU nécessaire |
|---|---:|
| MOSI | 1 |
| MISO | 1 |
| SCK | 1 |
| LCD_CS | 1 |
| SD_CS | 1 |
| LCD_RS / DC | 1 |
| LCD_RST | 1 |
| LED | 1 |
| **TOTAL physique** | **8 GPIO** |

Le module nécessite donc **8 signaux GPIO côté MCU** dans cette configuration.

Cependant :

```text
SPI_MOSI
SPI_MISO
SPI_SCK
```

font partie d'un **bus SPI partagé**.

Ces trois lignes peuvent être mutualisées avec d'autres périphériques SPI.

La MicroSD ne nécessite donc pas un second bus SPI indépendant.

Si le rétroéclairage est câblé de manière permanente et ne nécessite pas de contrôle logiciel :

```text
TOTAL = 7 GPIO
```

---

# 12. Résumé connectique MCU

```text
MCU                         TFT ST7796U MODULE

5V        ----------------> VCC       pin 1
GND       ----------------> GND       pin 2

GPIO      ----------------> LCD_CS    pin 3
GPIO      ----------------> LCD_RST   pin 4
GPIO      ----------------> LCD_RS    pin 5

SPI MOSI  ----------------> MOSI      pin 6
SPI SCK   ----------------> SCK       pin 7

GPIO/PWM  ----------------> LED       pin 8

SPI MISO  <---------------- MISO      pin 9

                         X  CTP_SCL    pin 10
                         X  CTP_RST    pin 11
                         X  CTP_SDA    pin 12
                         X  CTP_INT    pin 13

GPIO      ----------------> SD_CS     pin 14
```

---

# 13. Contraintes pour génération du schéma

Lors de la génération du schéma électronique :

1. Utiliser un **bus SPI commun** au LCD et à la carte MicroSD.
2. `MOSI`, `MISO` et `SCK` sont partagés.
3. Ne pas créer deux bus SPI séparés pour le LCD et la MicroSD.
4. `LCD_CS` et `SD_CS` doivent être deux GPIO différents.
5. `LCD_RS/DC` nécessite un GPIO dédié.
6. `LCD_RST` nécessite un GPIO dédié.
7. `LED` peut utiliser un GPIO PWM si le contrôle de luminosité est souhaité.
8. Ne pas connecter les pins CTP 10 à 13.
9. Relier toutes les masses ensemble.
10. Alimenter le module à partir du rail 5 V.
11. Le microcontrôleur peut fonctionner en logique 3.3 V car le module annonce intégrer une conversion de niveau logique compatible 3.3 V / 5 V.
12. Prévoir un découplage d'alimentation à proximité du connecteur TFT.
13. La consommation du module est annoncée autour de 0.5 W.
14. Le courant du rétroéclairage est annoncé autour de 95 mA.
15. Ne pas alimenter l'écran depuis un GPIO.
16. La ligne 5 V doit provenir directement de l'alimentation du système.
17. La MicroSD doit être câblée et utilisable.
18. `SPI_MISO` et `SD_CS` sont obligatoires dans ce projet.
19. Ne pas réserver de GPIO pour les signaux tactiles.
20. Ne pas attribuer définitivement les GPIO physiques de l'ESP32-C6 avant d'avoir réalisé le mapping global de tous les périphériques du projet.

---

# 14. Noms de nets recommandés dans le schéma

Utiliser de préférence les noms suivants :

```text
+5V
GND

SPI_SCK
SPI_MOSI
SPI_MISO

TFT_CS
TFT_DC
TFT_RST
TFT_BL

SD_CS
```

Cette convention montre explicitement que :

```text
SPI_SCK
SPI_MOSI
SPI_MISO
```

forment un bus commun partagé entre le TFT et la MicroSD.

Éviter de créer séparément :

```text
TFT_SCK
SD_SCK
```

ou :

```text
TFT_MOSI
SD_MOSI
```

car il s'agit physiquement des mêmes lignes.

---

# 15. Tableau final Entrées / Sorties

## Du point de vue du MCU

### Sorties MCU

| Signal | Destination | Fonction |
|---|---|---|
| SPI_MOSI | TFT + MicroSD | Données SPI |
| SPI_SCK | TFT + MicroSD | Horloge SPI |
| TFT_CS | TFT | Chip Select écran |
| TFT_DC | TFT | Commande / Donnée |
| TFT_RST | TFT | Reset écran |
| TFT_BL | TFT | Rétroéclairage |
| SD_CS | MicroSD | Chip Select MicroSD |

### Entrées MCU

| Signal | Source | Fonction |
|---|---|---|
| SPI_MISO | TFT / MicroSD | Données SPI reçues |

### Alimentation

| Signal | Fonction |
|---|---|
| +5V | Alimentation écran |
| GND | Masse commune |

### Non connectés

| Signal |
|---|
| CTP_SCL |
| CTP_RST |
| CTP_SDA |
| CTP_INT |

---

# 16. Configuration retenue pour le projet

```text
DISPLAY:
    Type: TFT IPS
    Size: 3.5 inch
    Resolution: 320x480
    Controller: ST7796U
    Interface: SPI
    Supply: 5V

TOUCH:
    Enabled: false

SD_CARD:
    Enabled: true
    Required: true
    Interface: SPI
    Shared_SPI_Bus: true

BACKLIGHT:
    Control: GPIO_OR_PWM

SPI:
    Shared:
        - TFT
        - MicroSD

SIGNALS:
    SPI_MOSI: MCU_OUTPUT
    SPI_MISO: MCU_INPUT
    SPI_SCK: MCU_OUTPUT

    TFT_CS: MCU_OUTPUT
    TFT_DC: MCU_OUTPUT
    TFT_RST: MCU_OUTPUT
    TFT_BL: MCU_OUTPUT

    SD_CS: MCU_OUTPUT

    CTP_SCL: NC
    CTP_RST: NC
    CTP_SDA: NC
    CTP_INT: NC
```

---

# 17. Important — utilisation des GPIO et partage du bus SPI

Le module nécessite **8 signaux GPIO côté MCU** dans la configuration complète LCD + MicroSD + contrôle du rétroéclairage.

Cependant, ces 8 signaux ne sont pas tous des lignes indépendantes dédiées uniquement à l'écran.

Les trois signaux suivants constituent le **bus SPI commun** :

```text
SPI_SCK
SPI_MOSI
SPI_MISO
```

Ces lignes peuvent être partagées entre plusieurs périphériques SPI.

Dans ce module, elles sont déjà partagées entre :

```text
TFT ST7796U
MicroSD
```

Les deux périphériques sont différenciés par leurs lignes Chip Select :

```text
TFT_CS
SD_CS
```

Architecture :

```text
ESP32-C6

SPI_SCK  ─────────────┬── TFT
                      └── MicroSD

SPI_MOSI ─────────────┬── TFT
                      └── MicroSD

SPI_MISO <────────────┬── TFT
                      └── MicroSD

TFT_CS  ─────────────────> TFT

SD_CS   ─────────────────> MicroSD
```

---

# 18. Conséquence pour l'allocation des GPIO

Les GPIO suivants correspondent au **bus SPI matériel partagé** :

| Signal | Fonction |
|---|---|
| SPI_SCK | Horloge SPI commune |
| SPI_MOSI | Données MCU → périphériques |
| SPI_MISO | Données périphériques → MCU |

Ils ne doivent pas être comptés une seconde fois pour la MicroSD.

Les GPIO supplémentaires spécifiques au module sont :

| Signal | GPIO dédié requis |
|---|---:|
| TFT_CS | 1 |
| TFT_DC | 1 |
| TFT_RST | 1 |
| TFT_BL | 1 |
| SD_CS | 1 |

Le module complet LCD + MicroSD utilise donc physiquement :

```text
3 GPIO pour le bus SPI partagé
+
5 GPIO de contrôle
=
8 GPIO
```

Mais les trois GPIO SPI :

```text
SPI_SCK
SPI_MOSI
SPI_MISO
```

peuvent également être partagés avec d'autres périphériques SPI présents dans le projet.

Un autre périphérique SPI peut donc utiliser :

```text
SPI_SCK
SPI_MOSI
SPI_MISO
```

avec simplement une nouvelle ligne dédiée :

```text
DEVICE_CS
```

---

# 19. Règle stricte pour le schéma

Ne pas créer deux bus SPI différents pour :

```text
TFT
MicroSD
```

Il faut utiliser :

```text
UN SEUL BUS SPI
```

composé de :

```text
SPI_SCK
SPI_MOSI
SPI_MISO
```

avec deux sélections indépendantes :

```text
TFT_CS
SD_CS
```

---

# 20. MicroSD obligatoire dans ce projet

La carte MicroSD fait partie intégrante du projet et doit être câblée.

Elle sera utilisée notamment pour stocker :

```text
images
icônes
animations
ressources graphiques
polices
configurations
```

Par conséquent :

```text
SPI_MISO = obligatoire
SD_CS    = obligatoire
```

Ne pas générer une version du schéma dans laquelle la MicroSD est laissée non connectée.

---

# 21. Allocation globale du projet

Lors de l'attribution des GPIO de l'ESP32-C6, tenir compte de l'ensemble des périphériques du Stream Deck :

```text
- TFT ST7796U
- MicroSD
- 6 switches
- 4 encodeurs rotatifs EC11
- LEDs adressables
```

Le bus SPI doit être mutualisé autant que possible afin de limiter le nombre de GPIO consommés.

Ne pas attribuer arbitrairement des GPIO au TFT avant d'avoir réalisé l'allocation globale des GPIO de l'ESP32-C6.

L'objectif est d'éviter de consommer inutilement des GPIO nécessaires aux autres éléments du projet.
