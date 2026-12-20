# Protocole BLE

L’ESP32 annonce le périphérique `M'PAD`. Le client Windows recherche le service annoncé, ouvre le périphérique, découvre ses services GATT, puis s’abonne aux notifications des commandes.

| Élément | UUID |
| --- | --- |
| Service | `6e400001-b5a3-f393-e0a9-e50e24dcca9e` |
| Caractéristique d’événement | `6e400003-b5a3-f393-e0a9-e50e24dcca9e` |
| Écriture des données écran et confirmations | `6e400002-b5a3-f393-e0a9-e50e24dcca9e` |

Une notification de commande physique compte **trois octets** dans l’ordre `type, index, valeur`. La valeur est un entier signé sur 8 bits.

| Type | Index | Valeur | Interprétation |
| --- | --- | --- | --- |
| `0x01` | 1 à 6 | `0x01` / `0x00` | Appui / relâchement sur B1 à B6 |
| `0x01` | 7 à 9 | `0x01` / `0x00` | Appui / relâchement sur E1 à E3 |
| `0x02` | 1 à 3 | `0x01` / `0xFF` | Un cran positif / négatif sur E1 à E3 |

Par exemple, `01 07 01` correspond à l’appui sur E1, et `02 03 FF` à un cran négatif sur E3. Le logiciel déclenche les actions de touche à l’appui et ignore les relâchements pour les macros. Le firmware filtre les rebonds des boutons et comptabilise les transitions des encodeurs.

Le [protocole d’affichage tactile](interface-tactile.md#protocole-ble-version-1) décrit les écritures Windows → ESP32, leurs confirmations et les événements tactiles distincts. La version actuelle ne fournit ni authentification de la carte ni sélection entre plusieurs périphériques portant le service.
