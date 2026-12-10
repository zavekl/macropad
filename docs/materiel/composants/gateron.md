# Interrupteur mécanique GATERON G Pro 3.0 — 3 broches

## 1. Présentation

Interrupteur mécanique de clavier **GATERON G Pro 3.0**.

Ce composant est un switch mécanique de type MX destiné à être utilisé comme bouton momentané.

Le modèle décrit ici est une version :

```text
3-PIN
```

Important :

```text
3-PIN ne signifie pas 3 connexions électriques.
```

Le switch possède :

```text
2 contacts électriques
+
1 ergot / pin mécanique central de positionnement
```

Seules les deux broches métalliques de contact sont utilisées électriquement.

---

# 2. Fonction électrique

Le switch fonctionne comme un contact momentané :

```text
Normally Open
NO
```

Au repos :

```text
CONTACT = OPEN
```

Lorsqu'on appuie suffisamment sur le switch :

```text
CONTACT = CLOSED
```

Lorsque le switch est relâché :

```text
CONTACT = OPEN
```

Il ne possède pas de polarité.

Les deux contacts électriques sont interchangeables.

---

# 3. Brochage

Le switch comporte physiquement trois points principaux :

| Élément | Type | Fonction électrique |
|---|---|---|
| Contact 1 | Broche métallique | Contact électrique |
| Contact 2 | Broche métallique | Contact électrique |
| Pin central | Plastique | Positionnement mécanique uniquement |

## Important

La broche centrale :

```text
CENTER PIN
```

n'est pas un signal électrique.

Elle ne doit être reliée à :

```text
GND
VCC
GPIO
```

ou à aucun autre net électrique.

Elle sert uniquement à :

```text
centrer
maintenir
positionner
```

le switch mécaniquement.

---

# 4. Schéma électrique équivalent

Le switch peut être représenté comme :

```text
PIN_A ----o/ o---- PIN_B
```

Au repos :

```text
PIN_A     PIN_B
  |         |
  o         o

Circuit ouvert
```

Appuyé :

```text
PIN_A ---- PIN_B

Circuit fermé
```

---

# 5. Direction des broches

Les deux contacts sont :

```text
BIDIRECTIONAL / PASSIVE
```

Il n'existe pas de notion :

```text
INPUT
OUTPUT
```

au niveau du switch lui-même.

Le composant est purement passif.

---

# 6. Polarité

Le switch n'est pas polarisé.

Les deux broches électriques peuvent être inversées :

```text
PIN_A <-> PIN_B
```

sans modifier le fonctionnement.

Exemple :

```text
GPIO ---- SWITCH ---- GND
```

est équivalent électriquement à :

```text
GND ---- SWITCH ---- GPIO
```

---

# 7. Utilisation avec un microcontrôleur

Une utilisation typique consiste à câbler :

```text
GPIO ---- SWITCH ---- GND
```

et à configurer le GPIO comme entrée avec pull-up.

Exemple logique :

```text
GPIO = INPUT_PULLUP
```

Dans ce cas :

```text
Switch relâché -> GPIO = HIGH
Switch appuyé  -> GPIO = LOW
```

Architecture :

```text
VCC
 |
[Pull-up]
 |
 +------ GPIO
 |
 |
 SWITCH
 |
 |
GND
```

La résistance pull-up peut être :

```text
interne au microcontrôleur
```

ou :

```text
externe
```

---

# 8. Configuration typique avec pull-up interne

Si le microcontrôleur fournit une résistance pull-up interne :

```text
GPIO INPUT_PULLUP
```

le câblage devient simplement :

```text
GPIO
 |
 |
 SWITCH
 |
 |
GND
```

Aucune résistance externe n'est alors strictement nécessaire si la pull-up interne est adaptée.

---

# 9. État logique

Avec un câblage :

```text
GPIO -> SWITCH -> GND
```

et :

```text
INPUT_PULLUP
```

le comportement logique est :

| État du switch | Contact | GPIO |
|---|---|---|
| Relâché | Ouvert | HIGH |
| Appuyé | Fermé | LOW |

Le bouton est donc :

```text
ACTIVE LOW
```

---

# 10. Anti-rebond

Un switch mécanique génère naturellement du :

```text
contact bounce
rebond mécanique
```

Lorsqu'il est pressé ou relâché, le contact peut commuter plusieurs fois rapidement avant de se stabiliser.

Exemple :

```text
HIGH
LOW
HIGH
LOW
LOW
LOW
```

au lieu d'une transition parfaite :

```text
HIGH
LOW
```

Il faut donc prévoir un mécanisme de :

```text
debounce
anti-rebond
```

---

# 11. Anti-rebond logiciel

La solution la plus simple consiste à gérer l'anti-rebond en logiciel.

Une durée typique peut être de l'ordre de :

```text
5 ms à 20 ms
```

selon le comportement réel du switch.

Principe :

```text
1. Détecter un changement.
2. Attendre un court délai.
3. Relire l'entrée.
4. Valider l'état uniquement s'il est stable.
```

---

# 12. Anti-rebond matériel

Il est également possible d'utiliser :

```text
résistance
condensateur
trigger de Schmitt
```

pour effectuer un anti-rebond matériel.

Exemple RC :

```text
GPIO
 |
 +---- SWITCH ---- GND
 |
 C
 |
GND
```

avec une résistance de pull-up.

Cependant, pour un bouton utilisé avec un microcontrôleur, l'anti-rebond logiciel est généralement suffisant.

---

# 13. Variantes G Pro 3.0

La gamme Gateron G Pro 3.0 existe en plusieurs variantes.

| Version | Type | Force d'actionnement | Pré-course | Course totale |
|---|---|---:|---:|---:|
| Red | Linéaire | 45 ± 15 gf | 2.0 ± 0.6 mm | 4.0 mm max |
| Yellow | Linéaire | 50 ± 15 gf | 2.0 ± 0.6 mm | 4.0 mm max |
| Black | Linéaire | 60 ± 15 gf | 2.0 ± 0.6 mm | 4.0 mm max |
| White | Linéaire | 38 ± 15 gf | 2.0 ± 0.6 mm | 4.0 mm max |
| Brown | Tactile | 55 ± 15 gf | 2.0 ± 0.6 mm | 4.0 mm max |
| Blue | Clicky | 60 ± 15 gf | 2.3 ± 0.6 mm | 4.0 mm max |
| Silver | Linéaire | 45 ± 15 gf | 1.2 ± 0.3 mm | 3.4 mm max |

Les caractéristiques exactes dépendent donc de la **couleur / variante du switch**.

---

# 14. Type de sensation

Selon la variante :

```text
LINEAR
TACTILE
CLICKY
```

## Linéaire

Exemples :

```text
Red
Yellow
Black
White
Silver
```

Le déplacement est relativement uniforme sans bosse tactile volontaire.

## Tactile

Exemple :

```text
Brown
```

Une bosse tactile est ressentie autour du point d'actionnement.

## Clicky

Exemple :

```text
Blue
```

Le switch génère une sensation tactile et un clic sonore marqué.

---

# 15. Caractéristiques électriques

Le switch est un composant mécanique passif.

Pour certaines versions G Pro 3.0, les spécifications fabricant indiquent une charge nominale autour de :

```text
10 mA
12 VDC
```

pour une charge résistive.

Le switch est donc destiné principalement à des :

```text
signaux logiques
faibles courants
entrées de microcontrôleur
```

Il ne doit pas être utilisé directement pour commuter une charge importante.

---

# 16. Ne pas commuter directement des charges importantes

Ne pas utiliser directement le switch pour alimenter :

```text
moteur
ventilateur
LED haute puissance
relais puissant
charge secteur
charge importante
```

Pour ces usages, le switch doit uniquement commander :

```text
microcontrôleur
transistor
MOSFET
driver
```

---

# 17. Nombre de GPIO nécessaires

Un switch mécanique indépendant nécessite normalement :

```text
1 GPIO
```

si l'autre contact est relié à :

```text
GND
```

avec une pull-up.

Exemple :

```text
GPIO ---- SWITCH ---- GND
```

Donc :

```text
1 switch = 1 GPIO
```

hors utilisation d'une matrice de clavier ou d'un expandeur GPIO.

---

# 18. Plusieurs switches

Pour plusieurs switches câblés indépendamment :

```text
GPIO1 ---- SWITCH1 ---- GND
GPIO2 ---- SWITCH2 ---- GND
GPIO3 ---- SWITCH3 ---- GND
GPIO4 ---- SWITCH4 ---- GND
```

Chaque switch possède son propre GPIO.

Les masses peuvent être communes :

```text
SW1 GND ──┐
SW2 GND ──┤
SW3 GND ──┼── GND
SW4 GND ──┘
```

---

# 19. Matrice de clavier

Pour un grand nombre de switches, il est possible de créer une matrice :

```text
ROWS
COLUMNS
```

Exemple :

```text
      C1    C2    C3

R1    SW    SW    SW
R2    SW    SW    SW
```

Cela permet de réduire le nombre de GPIO nécessaires.

Cette architecture n'est cependant pas obligatoire pour quelques switches indépendants.

---

# 20. Diodes

Dans une matrice de clavier, des diodes peuvent être ajoutées pour éviter :

```text
ghosting
masking
```

Pour un switch individuel relié directement à un GPIO :

```text
GPIO ---- SWITCH ---- GND
```

une diode n'est généralement pas nécessaire.

---

# 21. Compatibilité PCB

Un switch 3-pin comporte :

```text
2 pins électriques
1 pin mécanique centrale
```

Le footprint PCB doit donc prévoir :

```text
2 trous électriques
1 trou mécanique central
```

selon les dimensions standard MX/Gateron appropriées.

---

# 22. 3-pin vs 5-pin

## 3-pin

```text
2 pins électriques
1 pin mécanique centrale
```

## 5-pin

Un switch 5-pin possède typiquement :

```text
2 pins électriques
1 pin centrale
2 ergots plastiques supplémentaires
```

Les deux ergots supplémentaires servent uniquement à améliorer l'alignement mécanique.

Ils ne constituent pas des contacts électriques.

---

# 23. PCB mount / plate mount

Les switches 3-pin sont généralement adaptés à une fixation avec plaque :

```text
plate-mounted
```

car les broches mécaniques supplémentaires présentes sur certains modèles 5-pin ne sont pas disponibles.

Le maintien mécanique peut donc être assuré par :

```text
plate
PCB
hot-swap socket
```

selon la construction.

---

# 24. Hot-swap

Les Gateron G Pro 3.0 3-pin peuvent être compatibles avec des sockets hot-swap de type MX compatibles.

Dans ce cas :

```text
switch
↓
socket hot-swap
↓
PCB
```

Il n'est pas nécessaire de souder directement les broches du switch.

En montage classique :

```text
switch
↓
PCB
↓
soudure
```

les deux pins électriques sont soudées directement.

---

# 25. LED et switch

Le switch Gateron lui-même n'intègre pas nécessairement une LED électrique dans ses trois pins.

Les trois pins du switch ne correspondent donc pas à :

```text
VCC
GND
SIGNAL
```

La LED éventuelle d'un clavier est généralement un composant distinct placé sur le PCB.

---

# 26. Brochage simplifié

```text
BOTTOM VIEW

         [ CENTER ]
         Mechanical
            pin

     [A]           [B]

Electrical       Electrical
contact          contact
```

Les deux contacts :

```text
A
B
```

sont électriquement interchangeables.

---

# 27. Entrées / sorties

## Contacts électriques

| Signal | Type | Direction | Fonction |
|---|---|---|---|
| SW_A | Passif | Bidirectionnel | Premier contact |
| SW_B | Passif | Bidirectionnel | Second contact |

## Mécanique

| Élément | Type | Fonction |
|---|---|---|
| CENTER_PIN | Mécanique | Positionnement |

---

# 28. Noms de nets recommandés

Pour un switch :

```text
SW1_SIGNAL
GND
```

Câblage :

```text
SW1_SIGNAL ---- SWITCH ---- GND
```

Pour plusieurs switches :

```text
SW1
SW2
SW3
SW4
SW5
SW6
GND
```

---

# 29. Représentation dans un schéma électronique

Utiliser un symbole de bouton :

```text
SW_Push
```

ou équivalent.

Type :

```text
SPST-NO
```

Signification :

```text
Single Pole
Single Throw
Normally Open
```

Schéma :

```text
SW1

GPIO -------o  o------- GND
```

---

# 30. Footprint

Le footprint doit correspondre à un switch mécanique de type :

```text
MX-compatible
Gateron
3-pin
```

Le footprint doit fournir :

```text
2 pads électriques
1 trou mécanique central
```

Ne pas créer un troisième pad électrique pour la pin centrale.

---

# 31. Configuration machine-readable

```text
SWITCH:
    Manufacturer: Gateron
    Family: G Pro 3.0
    Type: Mechanical Keyboard Switch
    Mount: MX-Compatible

    Physical_Pins: 3

    Electrical_Pins: 2

    Mechanical_Pins: 1

    Contact_Type:
        SPST: true
        Normally_Open: true
        Momentary: true

    Polarized: false

    Electrical:
        Pin_A:
            Type: PASSIVE

        Pin_B:
            Type: PASSIVE

        Center_Pin:
            Type: MECHANICAL_ONLY
            Electrical_Connection: NONE

    Logic_Example:
        Wiring:
            Pin_A: GPIO
            Pin_B: GND

        GPIO_Mode:
            INPUT_PULLUP

        Released:
            GPIO_State: HIGH

        Pressed:
            GPIO_State: LOW

        Active_Level:
            LOW

    Debounce:
        Required: true
        Recommended_Method: SOFTWARE

    PCB:
        Electrical_Pads: 2
        Mechanical_Center_Hole: 1
```

---

# 32. Contraintes pour génération du schéma

Lors de la génération du schéma :

1. Représenter le switch comme un **SPST Normally Open**.
2. Ne pas considérer les trois pins physiques comme trois connexions électriques.
3. Le switch possède seulement deux contacts électriques.
4. La pin centrale est mécanique uniquement.
5. Ne pas connecter la pin centrale à GND.
6. Ne pas connecter la pin centrale à VCC.
7. Ne pas connecter la pin centrale à un GPIO.
8. Les deux contacts électriques ne sont pas polarisés.
9. Un contact peut être relié au GPIO.
10. L'autre contact peut être relié à GND.
11. Une pull-up doit assurer un état logique stable lorsque le switch est ouvert.
12. Une pull-up interne au microcontrôleur peut être utilisée.
13. Avec une pull-up et un switch vers GND, le signal est **ACTIVE LOW**.
14. Prévoir un anti-rebond logiciel ou matériel.
15. Utiliser un footprint MX/Gateron 3-pin compatible.
16. Prévoir seulement deux pads électriques.
17. Prévoir le trou mécanique central.
18. Ne pas utiliser le switch pour commuter directement une charge importante.
19. La LED éventuelle doit être traitée comme un composant séparé.
20. La variante exacte du G Pro 3.0 doit être renseignée si la force d'actionnement est importante.