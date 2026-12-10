# nanoESP32-C6-N16 — Documentation technique

## 1. Présentation

La **nanoESP32-C6-N16** est une carte de développement basée sur le microcontrôleur **ESP32-C6**.

La version `N16` dispose de :

```text
16 MB de mémoire Flash
```

Le ESP32-C6 est un microcontrôleur 32 bits basé sur une architecture :

```text
RISC-V
```

Il intègre notamment :

- Wi-Fi 6 2.4 GHz
- Bluetooth Low Energy
- IEEE 802.15.4
- Thread
- Zigbee
- GPIO numériques
- ADC
- PWM
- SPI
- I2C
- UART
- USB natif
- USB Serial/JTAG

---

# 2. Caractéristiques principales

| Paramètre | Valeur |
|---|---|
| Famille MCU | ESP32-C6 |
| Architecture CPU | RISC-V 32 bits |
| Nombre de cœurs principaux | 1 |
| Fréquence CPU maximale | 160 MHz |
| Flash | 16 MB |
| Wi-Fi | Wi-Fi 6 / 802.11ax 2.4 GHz |
| Bluetooth | Bluetooth Low Energy |
| IEEE 802.15.4 | Oui |
| Thread | Oui |
| Zigbee | Oui |
| SPI | Oui |
| I2C | Oui |
| UART | Oui |
| ADC | Oui |
| PWM | Oui |
| USB natif | Oui |
| USB Serial/JTAG | Oui |
| Niveau logique GPIO | 3.3 V |

---

# 3. Niveau logique

Les GPIO du ESP32-C6 fonctionnent en logique :

```text
3.3 V
```

Les entrées GPIO ne doivent pas recevoir directement un niveau logique de :

```text
5 V
```

## Règle

```text
GPIO HIGH ≈ 3.3 V
GPIO LOW  ≈ 0 V
```

Les périphériques utilisant une logique 5 V doivent être compatibles avec un signal 3.3 V ou utiliser un circuit d'adaptation de niveau.

---

# 4. Alimentation

Les rails généralement disponibles sur une carte nanoESP32-C6 comprennent :

```text
5V
3V3
GND
```

Le ESP32-C6 lui-même fonctionne sous :

```text
3.3 V
```

## Rails

| Rail | Fonction |
|---|---|
| 5V | Alimentation principale / USB selon carte |
| 3V3 | Alimentation logique régulée |
| GND | Masse |

Toutes les tensions et tous les signaux doivent utiliser une masse commune :

```text
GND
```

---

# 5. GPIO du ESP32-C6

Le ESP32-C6 possède plusieurs GPIO configurables.

Les broches peuvent généralement être utilisées comme :

```text
INPUT
OUTPUT
INPUT_PULLUP
INPUT_PULLDOWN
OPEN_DRAIN
PWM
Peripheral Signal
```

De nombreux périphériques internes peuvent être routés vers différents GPIO grâce à la matrice GPIO du ESP32-C6.

---

# 6. GPIO exposés couramment

Les GPIO suivants font partie des GPIO utilisables du ESP32-C6 :

```text
GPIO0
GPIO1
GPIO2
GPIO3
GPIO4
GPIO5
GPIO6
GPIO7
GPIO8
GPIO9
GPIO10
GPIO11
GPIO12
GPIO13
GPIO15
GPIO16
GPIO17
GPIO18
GPIO19
GPIO20
GPIO21
GPIO22
GPIO23
```

Les disponibilités physiques exactes doivent toujours être vérifiées sur le pinout de la carte nanoESP32-C6-N16.

---

# 7. Broches de strapping

Certaines broches sont échantillonnées pendant le démarrage du ESP32-C6.

Les principales broches de strapping sont :

```text
GPIO4
GPIO5
GPIO8
GPIO9
GPIO15
```

Ces broches peuvent être utilisées comme GPIO après le démarrage, mais il faut tenir compte de leur état électrique pendant :

```text
POWER-ON
RESET
BOOT
```

## Règle

Éviter de placer sur une broche de strapping un circuit externe qui force un niveau incompatible au démarrage.

---

# 8. GPIO8

GPIO8 est une broche de strapping.

```text
GPIO8 = STRAPPING PIN
```

Son état lors du reset peut influencer le comportement du ESP32-C6.

GPIO8 peut être utilisé comme GPIO après le démarrage, mais son circuit externe doit être conçu pour ne pas perturber la séquence de boot.

---

# 9. GPIO9

GPIO9 est une broche importante pour le mode de téléchargement.

```text
GPIO9 = BOOT / DOWNLOAD STRAPPING
```

Un niveau bas sur GPIO9 au moment du reset peut placer le ESP32-C6 en mode téléchargement.

## Recommandation

Éviter qu'un périphérique externe maintienne GPIO9 à LOW pendant le démarrage.

---

# 10. GPIO4 et GPIO5

GPIO4 et GPIO5 sont également des broches de strapping.

```text
GPIO4 = STRAPPING
GPIO5 = STRAPPING
```

Elles peuvent être utilisées comme GPIO, ADC ou fonctions alternatives après le démarrage.

Leur état électrique au reset doit cependant rester compatible avec les exigences de boot du ESP32-C6.

---

# 11. GPIO15

GPIO15 est également une broche de strapping.

```text
GPIO15 = STRAPPING
```

Elle possède également des fonctions liées au système de debug/JTAG.

Elle peut être utilisée comme GPIO général après démarrage si son circuit externe ne perturbe pas sa fonction de strapping.

---

# 12. USB natif / USB Serial-JTAG

Le ESP32-C6 possède une interface USB native.

Les GPIO associés sont :

```text
GPIO12 = USB D-
GPIO13 = USB D+
```

Ces broches sont utilisées par défaut pour :

```text
USB
USB Serial/JTAG
```

Si GPIO12 et GPIO13 sont reconfigurés en GPIO généraux, la fonctionnalité USB-JTAG correspondante n'est plus disponible.

---

# 13. GPIO12

```text
GPIO12 = USB D-
```

Fonction principale importante :

```text
USB_D-
```

GPIO12 peut techniquement être utilisé comme GPIO général lorsque l'USB n'est pas nécessaire.

---

# 14. GPIO13

```text
GPIO13 = USB D+
```

Fonction principale importante :

```text
USB_D+
```

GPIO13 peut techniquement être utilisé comme GPIO général lorsque l'USB n'est pas nécessaire.

---

# 15. UART0

Le UART0 utilise par défaut :

```text
GPIO16 = U0TXD
GPIO17 = U0RXD
```

Ces broches sont souvent utilisées pour :

```text
programmation
console série
logs
debug
```

Le ESP32-C6 permet toutefois de router de nombreux signaux UART vers d'autres GPIO via sa matrice GPIO.

---

# 16. GPIO16

```text
GPIO16 = U0TXD
```

Direction UART par défaut :

```text
ESP32 -> périphérique externe
```

GPIO16 peut également être utilisé comme GPIO général lorsque UART0 n'est pas nécessaire.

---

# 17. GPIO17

```text
GPIO17 = U0RXD
```

Direction UART par défaut :

```text
périphérique externe -> ESP32
```

GPIO17 peut également être utilisé comme GPIO général lorsque UART0 n'est pas nécessaire.

---

# 18. JTAG

Certaines broches possèdent des fonctions JTAG.

Les fonctions JTAG peuvent notamment être associées à :

```text
GPIO4
GPIO5
GPIO6
GPIO7
GPIO15
```

Ces GPIO peuvent être utilisés pour d'autres fonctions lorsque JTAG n'est pas nécessaire.

---

# 19. SPI Flash interne

Certaines variantes du ESP32-C6 utilisent des GPIO internes pour la communication avec la mémoire Flash.

Les GPIO :

```text
GPIO24
GPIO25
GPIO26
GPIO27
GPIO28
GPIO29
GPIO30
```

sont généralement liés à :

```text
SPI0 / SPI1
Flash
```

et ne sont normalement pas destinés à être utilisés comme GPIO généraux.

Ils ne sont généralement pas exposés sur une carte de développement standard.

---

# 20. SPI

Le ESP32-C6 possède des contrôleurs SPI matériels.

Les signaux SPI typiques sont :

```text
SCK
MOSI
MISO
CS
```

## Directions

| Signal | Direction par rapport au maître SPI |
|---|---|
| SCK | Sortie |
| MOSI | Sortie |
| MISO | Entrée |
| CS | Sortie |

Les périphériques SPI peuvent partager :

```text
SCK
MOSI
MISO
```

et utiliser chacun une ligne :

```text
CS
```

distincte.

---

# 21. GPIO Matrix et SPI

Le ESP32-C6 dispose d'une matrice de routage permettant d'affecter de nombreux signaux SPI à différents GPIO.

Il ne faut donc pas supposer que :

```text
SPI_SCK
SPI_MOSI
SPI_MISO
```

doivent obligatoirement utiliser des numéros de GPIO fixes.

Les GPIO doivent être choisis en tenant compte :

```text
des strapping pins
de l'USB
du JTAG
de l'UART
des autres périphériques
```

---

# 22. I2C

Le ESP32-C6 possède un contrôleur I2C.

Les deux signaux principaux sont :

```text
SDA
SCL
```

## Direction

```text
SDA = bidirectionnel
SCL = principalement piloté par le maître
```

Les lignes I2C fonctionnent normalement en :

```text
open-drain
```

et utilisent des résistances :

```text
pull-up
```

---

# 23. Bus I2C partagé

Plusieurs périphériques peuvent partager le même bus :

```text
SDA
SCL
```

Architecture :

```text
ESP32-C6

SDA ──────────┬── Device 1
              ├── Device 2
              ├── Device 3
              └── Device N

SCL ──────────┬── Device 1
              ├── Device 2
              ├── Device 3
              └── Device N
```

Chaque périphérique doit normalement posséder une adresse I2C différente.

---

# 24. Pull-up I2C

Les lignes :

```text
SDA
SCL
```

nécessitent des résistances pull-up.

Pour un ESP32-C6 :

```text
Pull-up -> 3.3 V
```

sauf présence d'un circuit de conversion de niveau adapté.

Ne pas relier directement une ligne I2C de l'ESP32-C6 à une pull-up 5 V sans adaptation appropriée.

---

# 25. ADC

Le ESP32-C6 possède un ADC.

Les GPIO analogiques principaux comprennent :

```text
GPIO0
GPIO1
GPIO2
GPIO3
GPIO4
GPIO5
GPIO6
```

Correspondance typique :

| GPIO | ADC |
|---:|---|
| GPIO0 | ADC1_CH0 |
| GPIO1 | ADC1_CH1 |
| GPIO2 | ADC1_CH2 |
| GPIO3 | ADC1_CH3 |
| GPIO4 | ADC1_CH4 |
| GPIO5 | ADC1_CH5 |
| GPIO6 | ADC1_CH6 |

---

# 26. ADC — direction

Une broche utilisée comme ADC est une :

```text
INPUT
```

Elle mesure une tension analogique.

La tension appliquée doit rester dans les limites électriques autorisées du ESP32-C6.

Ne jamais appliquer directement :

```text
5 V
```

sur une entrée ADC.

---

# 27. PWM

Le ESP32-C6 possède des périphériques matériels permettant de générer des signaux PWM.

Le PWM peut servir à :

```text
contrôle de luminosité
commande LED
commande moteur
commande ventilateur
génération de signal périodique
```

De nombreux GPIO peuvent être utilisés comme sorties PWM grâce au routage interne du microcontrôleur.

---

# 28. Interruptions GPIO

Les GPIO configurés en entrée peuvent générer des interruptions.

Les déclenchements peuvent généralement être basés sur :

```text
front montant
front descendant
changement d'état
niveau haut
niveau bas
```

Cela permet de réagir à un changement d'entrée sans effectuer une lecture permanente par polling.

---

# 29. Entrées avec pull-up / pull-down

De nombreux GPIO du ESP32-C6 disposent de résistances internes configurables.

Exemples :

```text
INPUT_PULLUP
INPUT_PULLDOWN
```

Ces résistances internes peuvent être utilisées pour éviter une entrée flottante.

Pour une entrée critique, une résistance externe peut néanmoins être préférable.

---

# 30. GPIO open-drain

Certaines sorties peuvent être configurées en :

```text
OPEN_DRAIN
```

Ce mode est notamment utilisé pour :

```text
I2C
signaux partagés
certaines interfaces de commande
```

Une sortie open-drain nécessite normalement une résistance de pull-up.

---

# 31. Wi-Fi

Le ESP32-C6 prend en charge :

```text
Wi-Fi 6
IEEE 802.11ax
2.4 GHz
```

Il reste également compatible avec les réseaux 2.4 GHz utilisant des standards Wi-Fi antérieurs compatibles.

---

# 32. Bluetooth

Le ESP32-C6 prend en charge :

```text
Bluetooth Low Energy
```

Il ne doit pas être considéré comme un ESP32 Bluetooth Classic.

---

# 33. IEEE 802.15.4

Le ESP32-C6 intègre une radio :

```text
IEEE 802.15.4
```

Cette radio permet notamment de prendre en charge :

```text
Thread
Zigbee
```

avec les piles logicielles appropriées.

---

# 34. Matter

Le ESP32-C6 peut être utilisé dans des systèmes :

```text
Matter
```

Matter est une couche protocolaire et non une radio supplémentaire.

Selon l'application, Matter peut fonctionner notamment au-dessus de :

```text
Wi-Fi
Thread
```

---

# 35. CPU

Le processeur principal est basé sur :

```text
RISC-V
32-bit
```

avec une fréquence maximale d'environ :

```text
160 MHz
```

---

# 36. Mémoire Flash

La variante :

```text
N16
```

correspond à :

```text
16 MB Flash
```

soit :

```text
128 Mbit
```

La configuration du firmware doit être compatible avec une taille de Flash :

```text
16 MB
```

---

# 37. Flash et partitions

Les 16 MB de Flash peuvent être répartis en différentes partitions.

Exemples :

```text
application firmware
OTA slot
NVS
filesystem
LittleFS
SPIFFS
coredump
```

La disposition dépend du framework et du fichier de partition utilisé.

---

# 38. USB et programmation

Le ESP32-C6 permet plusieurs méthodes de programmation.

Les principales sont :

```text
UART0
USB
```

UART0 utilise par défaut :

```text
GPIO16 = TX
GPIO17 = RX
```

L'USB natif utilise :

```text
GPIO12 = D-
GPIO13 = D+
```

---

# 39. Mode téléchargement

Le mode de téléchargement peut être sélectionné via les broches de strapping.

GPIO9 joue notamment un rôle important :

```text
GPIO9 LOW au reset
    ->
mode téléchargement
```

Le circuit BOOT de la carte exploite cette fonction.

---

# 40. RESET / EN

Le ESP32-C6 possède une entrée :

```text
EN
```

Elle contrôle l'activation du microcontrôleur.

Fonction générale :

```text
EN HIGH -> fonctionnement
EN LOW  -> reset / désactivation
```

Le bouton RESET de la carte agit normalement sur cette ligne.

---

# 41. BOOT

Le bouton :

```text
BOOT
```

est généralement relié à :

```text
GPIO9
```

Son utilisation combinée avec RESET permet notamment de forcer le mode téléchargement lorsque nécessaire.

---

# 42. Résumé des GPIO particuliers

| GPIO | Fonction particulière principale | Précaution |
|---:|---|---|
| GPIO0 | ADC | GPIO général utilisable |
| GPIO1 | ADC | GPIO général utilisable |
| GPIO2 | ADC | GPIO général utilisable |
| GPIO3 | ADC | GPIO général utilisable |
| GPIO4 | ADC / Strapping / JTAG | Attention au niveau au boot |
| GPIO5 | ADC / Strapping / JTAG | Attention au niveau au boot |
| GPIO6 | ADC / JTAG | Attention si JTAG utilisé |
| GPIO7 | JTAG | Attention si JTAG utilisé |
| GPIO8 | Strapping | Attention au boot |
| GPIO9 | BOOT / Strapping | Attention au mode Download |
| GPIO10 | GPIO | Généralement utilisable |
| GPIO11 | GPIO | Généralement utilisable |
| GPIO12 | USB D- | Réserver si USB utilisé |
| GPIO13 | USB D+ | Réserver si USB utilisé |
| GPIO15 | Strapping / JTAG | Attention au boot |
| GPIO16 | UART0 TX | Attention si UART utilisé |
| GPIO17 | UART0 RX | Attention si UART utilisé |
| GPIO18 | GPIO | Généralement utilisable |
| GPIO19 | GPIO | Généralement utilisable |
| GPIO20 | GPIO | Généralement utilisable |
| GPIO21 | GPIO | Généralement utilisable |
| GPIO22 | GPIO | Généralement utilisable |
| GPIO23 | GPIO | Généralement utilisable |

---

# 43. Classification pratique des GPIO

## GPIO généralement faciles à utiliser

```text
GPIO0
GPIO1
GPIO2
GPIO3
GPIO10
GPIO11
GPIO18
GPIO19
GPIO20
GPIO21
GPIO22
GPIO23
```

---

## GPIO utilisables avec précaution

```text
GPIO4
GPIO5
GPIO6
GPIO7
GPIO8
GPIO9
GPIO15
GPIO16
GPIO17
```

Raisons possibles :

```text
strapping
boot
JTAG
UART
```

---

## GPIO associés à l'USB

```text
GPIO12
GPIO13
```

À conserver pour l'USB si cette fonctionnalité est utilisée.

---

# 44. Directions des principaux signaux

| Signal | Direction ESP32 | Fonction |
|---|---|---|
| GPIO configurable | Input / Output | GPIO général |
| ADC | Input | Mesure analogique |
| PWM | Output | Signal modulé |
| SPI SCK | Output en maître | Horloge SPI |
| SPI MOSI | Output en maître | Données vers périphérique |
| SPI MISO | Input en maître | Données depuis périphérique |
| SPI CS | Output en maître | Sélection périphérique |
| I2C SDA | Bidirectionnel | Données I2C |
| I2C SCL | Output / open-drain | Horloge I2C |
| UART TX | Output | Transmission série |
| UART RX | Input | Réception série |
| USB D- | Bidirectionnel | USB |
| USB D+ | Bidirectionnel | USB |

---

# 45. Noms de signaux recommandés dans un schéma

## Alimentation

```text
+5V
+3V3
GND
```

## GPIO

```text
GPIO0
GPIO1
GPIO2
GPIO3
...
GPIO23
```

## USB

```text
USB_D-
USB_D+
```

## UART

```text
UART0_TX
UART0_RX
```

## SPI

```text
SPI_SCK
SPI_MOSI
SPI_MISO
SPI_CS
```

## I2C

```text
I2C_SDA
I2C_SCL
```

---

# 46. Contraintes électriques importantes

1. Les GPIO utilisent une logique **3.3 V**.
2. Ne pas appliquer directement 5 V sur un GPIO.
3. Ne pas appliquer directement 5 V sur une entrée ADC.
4. Tenir compte des broches de strapping pendant le reset.
5. GPIO9 peut modifier le mode de démarrage.
6. GPIO12 et GPIO13 sont utilisés par l'USB.
7. GPIO16 et GPIO17 sont utilisés par UART0 par défaut.
8. Vérifier les résistances pull-up/pull-down externes sur les broches de strapping.
9. Utiliser une masse commune.
10. Respecter les limites de courant des GPIO.
11. Ne pas alimenter une charge importante directement depuis un GPIO.
12. Utiliser un transistor/MOSFET/driver lorsque la charge nécessite davantage de courant.

---

# 47. Résumé machine-readable

```text
BOARD:
    Name: nanoESP32-C6-N16

MCU:
    Family: ESP32-C6
    Architecture: RISC-V
    Bits: 32
    Cores: 1
    Max_Clock: 160MHz

MEMORY:
    Flash: 16MB

LOGIC:
    GPIO_Voltage: 3.3V
    Five_Volt_Tolerant: false

WIRELESS:
    WiFi:
        Enabled: true
        Standard: Wi-Fi 6
        Band: 2.4GHz

    Bluetooth:
        Enabled: true
        Type: BLE

    IEEE_802_15_4:
        Enabled: true

    Thread:
        Supported: true

    Zigbee:
        Supported: true

INTERFACES:
    SPI: true
    I2C: true
    UART: true
    ADC: true
    PWM: true
    USB: true

USB:
    D_MINUS: GPIO12
    D_PLUS: GPIO13

UART0:
    TX: GPIO16
    RX: GPIO17

STRAPPING_PINS:
    - GPIO4
    - GPIO5
    - GPIO8
    - GPIO9
    - GPIO15

ADC_PINS:
    GPIO0: ADC1_CH0
    GPIO1: ADC1_CH1
    GPIO2: ADC1_CH2
    GPIO3: ADC1_CH3
    GPIO4: ADC1_CH4
    GPIO5: ADC1_CH5
    GPIO6: ADC1_CH6

GENERAL_GPIO:
    - GPIO0
    - GPIO1
    - GPIO2
    - GPIO3
    - GPIO4
    - GPIO5
    - GPIO6
    - GPIO7
    - GPIO8
    - GPIO9
    - GPIO10
    - GPIO11
    - GPIO12
    - GPIO13
    - GPIO15
    - GPIO16
    - GPIO17
    - GPIO18
    - GPIO19
    - GPIO20
    - GPIO21
    - GPIO22
    - GPIO23
```

---

# 48. Règle générale de conception

Avant d'affecter un GPIO à un signal externe, vérifier dans cet ordre :

```text
1. Le GPIO est-il physiquement exposé sur la carte ?
2. Est-ce une broche de strapping ?
3. Est-elle utilisée par USB ?
4. Est-elle utilisée par UART/JTAG ?
5. Possède-t-elle la fonction analogique nécessaire ?
6. Le périphérique externe impose-t-il un niveau pendant le boot ?
7. La tension du signal est-elle compatible avec 3.3 V ?
8. Le courant demandé est-il compatible avec un GPIO ?
```

Ne jamais déterminer l'utilisation d'une broche uniquement à partir de son numéro GPIO.