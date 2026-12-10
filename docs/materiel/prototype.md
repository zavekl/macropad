# Connexions du firmware actuel

Cette page décrit les broches lues par [MPAD.ino](../../Firmware/MPAD/MPAD.ino), qui cible **six switches et trois encodeurs**. Les dessins à quatre encodeurs utilisent une autre répartition des signaux et l’adresse d’exemple `0x20`.

## Bus I²C

| Signal | ESP32-C6 | MCP23017 |
| --- | --- | --- |
| Alimentation logique | 3,3 V | VDD |
| Masse | GND | VSS |
| SDA | GPIO16 | SDA |
| SCL | GPIO17 | SCL |

Le firmware initialise le bus à 400 kHz. Vérifier les résistances de rappel SDA/SCL vers 3,3 V et le signal RESET du module. Les broches A0, A1 et A2 déterminent une adresse de `0x20` à `0x27`. La carte utilisée pendant le diagnostic répondait à `0x27`.

## Entrées du MCP23017

| Commande | Entrée A ou signal | Entrée B | Appui |
| --- | --- | --- | --- |
| B1 | GPA3 | — | — |
| B2 | GPA4 | — | — |
| B3 | GPA5 | — | — |
| B4 | GPA2 | — | — |
| B5 | GPA6 | — | — |
| B6 | GPA7 | — | — |
| E1 | GPA0 | GPA1 | GPB5 |
| E2 | GPB7 | GPB6 | GPB4 |
| E3 | GPB2 | GPB1 | GPB0 |

Les contacts ferment vers GND et le firmware utilise les rappels internes. Vérifier les broches physiques A/B/C et les deux contacts du poussoir à l’ohmmètre. Si la rotation apparaît inversée, permuter A et B. `stepsPerClick` vaut 4 par défaut.

> **Limite connue du prototype.** Ce brochage utilise GPA7 et GPB7 comme entrées. Microchip documente ces deux broches comme réservées à la sortie sur le MCP23017. Un montage neuf devrait déplacer B6 et E2-A vers des entrées adaptées et modifier la table du firmware en conséquence. Les 15 signaux de ce prototype ne tiennent pas tous sur les 14 entrées utilisables du MCP23017. Un GPIO direct sur l’ESP32 ou un expandeur supplémentaire peut compléter le montage. [Note Microchip](https://support.microchip.com/s/article/GPA7---GPB7-Cannot-Be-Used-as-Inputs-In-MCP23017)
