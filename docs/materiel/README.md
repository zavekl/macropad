# Matériel M’PAD

Deux configurations sont documentées dans ce dépôt. Le boîtier du rendu présente six switches et trois encodeurs.

| Document | Usage |
| --- | --- |
| [Brochage du firmware livré](prototype.md) | Reproduire la configuration logicielle actuelle à trois encodeurs et repérer ses limites. |
| [Grande planche de conception](schema_macropad_grande_planche.svg) et [version compacte](schema_macropad_clair.svg) | Visualiser le montage prévu avec TFT, microSD, quatre encodeurs et ruban optionnel. |
| [Plan de soudure](schema_soudure_macropad.md) et [connexions détaillées](schema_macropad_connexions.md) | Préparer la future révision matérielle à quatre encodeurs. |
| [Schéma texte et Mermaid](schema_macropad.md) et [source Mermaid seule](schema_macropad.mmd) | Modifier ou relire le plan de conception. |
| [Essai isolé du MCP23017](../../examples/test_mcp23017_switch/test_mcp23017_switch.ino) | Tester un switch sur GPA0 avec le câblage GPIO6/GPIO7 décrit au début du sketch. Ce montage diffère du firmware principal. |

## Composants

- [ESP32-C6 DevKitC](composants/esp32-c6.md)
- [MCP23017](composants/mcp23017.md)
- [Encodeur EC11 avec poussoir](composants/ec11.md)
- [Switch Gateron](composants/gateron.md)
- [Écran TFT ST7796U 320 × 480 et microSD](composants/st7796u-microsd.md)
- [Ruban ARGB WS2812B 5 V](composants/ws2812b.md)

Les fiches reflètent les notes de conception et les modules envisagés. Vérifier la révision, le brochage et l’alimentation du module réel avant de câbler.

## Écran, microSD et éclairage

Le firmware pilote le TFT et lit l'animation de démarrage sur microSD, sur un bus SPI partagé avec des sélections distinctes. Voir [Animation de démarrage](../animation-demarrage.md) pour les broches et les essais. Le ruban n'est pas piloté ; le plan prévoit GPIO6 pour son signal.

Pour les images, une option de mise en œuvre est de stocker les données sur microSD et d’envoyer des bandes RGB565 à l’écran. Un écran complet à 320 × 480 représente 300 Kio. Un tampon de 16 lignes ne retient que 10 Kio de pixels. Pour l’animation, redessiner la zone qui bouge limite le trafic SPI. Les temps de transfert et la RAM libre doivent être mesurés avec le BLE actif.

GPIO6 transporte uniquement les données du WS2812B. Le ruban reçoit le courant de son alimentation 5 V, avec une masse commune. Dimensionner le courant sur le nombre de LED réellement installées et vérifier les niveaux logiques à l’entrée du ruban. Une limite de luminosité logicielle peut réduire la consommation en fonctionnement. [Guide d’alimentation NeoPixel](https://learn.adafruit.com/adafruit-neopixel-uberguide/powering-neopixels)
