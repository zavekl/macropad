# Interface tactile M’PAD

## Installation

- Windows x64 : ouvrir `dist/win-x64-citation/MPAD.exe` depuis son dossier de publication. Quitter l’ancienne instance depuis son icône près de l’horloge avant de lancer la nouvelle. Les préférences de l’écran sont enregistrées dans `%LOCALAPPDATA%/MPAD/touch-panel.json`.
- ESP32-C6 : utiliser le sketch `Firmware/MPAD/MPAD.ino` avec le profil `esp32:esp32:esp32c6:CDCOnBoot=cdc,FlashSize=16M`, ou le binaire fusionné sous `dist/esp32-c6-bandeau` à l’adresse 0x0. Voir `docs/developpement.md` pour la chaîne de compilation.
- Pour conserver le GIF d’attente, garder `/animations/super_earth_boot.gif` sur la microSD.
- Ouvrir **Paramètres** dans M’PAD. Les rubriques **Écran tactile**, **Helldivers**, **Musique**, **Discord** et **Éclairage** sont accessibles dans la fenêtre principale. Lancer la calibration dans **Écran tactile**. Toucher puis relâcher les coins dans l’ordre indiqué. Windows mémorise les bornes, la permutation et les miroirs.

L’accueil reprend les couleurs du GIF Super Terre. Copier le dossier `animations` du pack `dist/bandeau-150/MPAD-Bandeau-150-histoires.zip` à la racine de la microSD en conservant le GIF de démarrage. Le bandeau pleine largeur lit 150 scènes en 320 × 48, de durées variables depuis `/animations/helldiver.mpa`. Le firmware utilise les dix scènes intégrées si le fichier manque ou est illisible. La lecture démarre sur une scène tirée au sort. Toucher le bandeau ouvre le mode Helldiver. Discord et la musique restent accessibles sur l’accueil. La citation du jour et son auteur s’affichent en bas. Toucher la citation pour lire les pages suivantes. Le client Windows la récupère chez ZenQuotes et conserve la dernière citation en cache. [ZenQuotes](https://zenquotes.io/) Le bloc Musique reste visible sur l’accueil. Il affiche « Aucune lecture » quand Windows ne fournit pas de morceau. Les commandes dépendent des capacités annoncées par la session média Windows. Les titres trop longs avancent à 20 pixels par seconde, avec une pause aux extrémités. Seule la bande du titre est redessinée, à dix mises à jour par seconde au maximum. Le déplacement dans une piste envoie une position à la session. Le bloc Helldivers utilise l’API publique communautaire et conserve ses dernières réponses en mémoire en cas d’erreur. Lorsque la cible d’un ordre est inconnue, l’écran affiche son texte et son échéance et omet le pourcentage.

## Connecter Discord

1. Créer une application dans le [portail Discord](https://discord.com/developers/applications). Dans **Bot**, générer le jeton du bot et le conserver en lieu sûr.
2. Dans **Installation**, activer **Guild Install** et ajouter le scope **bot**. Utiliser le lien d’installation pour ajouter le bot au serveur vocal. Le bot doit avoir **Voir le salon** et **Se connecter** sur le salon à suivre. [Guide Discord](https://docs.discord.com/developers/quick-start/getting-started)
3. Dans Discord, activer le mode développeur dans **Paramètres utilisateur → Avancés**, puis utiliser **Copier l’identifiant** sur le serveur et sur ton propre profil.
4. Dans le client M’PAD Windows, ouvrir **Paramètres → Discord**, saisir les deux identifiants et coller le jeton dans le champ masqué. Cliquer sur **Enregistrer / connecter Discord** puis rejoindre le vocal.

Le bloc Discord affiche les avatars des personnes présentes dans ton salon vocal. La taille des avatars s’adapte à l’effectif, de 68 × 68 à 34 × 34 pixels natifs RGB565. La deuxième rangée apparaît à partir de sept personnes. Douze photos peuvent être affichées, et un compteur près du micro indique les personnes supplémentaires. Le bot relève la présence vocale sur le serveur et Windows réduit les images avant de les envoyer par Bluetooth. Les identifiants sont enregistrés localement. Ressaisir le jeton après un redémarrage du client Windows. [État vocal Discord](https://docs.discord.com/developers/resources/voice#get-user-voice-state)

5. Dans **Paramètres → Discord** du client M’PAD, choisir au besoin la même entrée que dans Discord. Le micro de communication Windows est sélectionné par défaut.
6. Pendant un vocal, toucher l’icône du micro pour couper ou rouvrir cette entrée Windows, y compris si Discord est en arrière-plan. L’icône affiche l’état de l’entrée Windows. La coupure s’applique aux autres applications qui utilisent le même micro. [Contrôle des périphériques audio Windows](https://learn.microsoft.com/en-us/windows/win32/coreaudio/endpoint-volume-controls)

Dans **Helldiver → Rapport**, glisser horizontalement pour passer d’une fiche à l’autre. Un ordre indique son échéance et affiche ses objectifs. Toucher la fiche ouvre le briefing. Toucher à nouveau passe à la page suivante, puis revient aux objectifs après la dernière page. Les types d’objectifs connus sont traduits et les compteurs suivent les valeurs remontées par l’API.

Le GIF est le premier écran si le fichier est lisible. Le voyant vert confirme que le client PC a envoyé des données valides. Une coupure BLE ou 25 secondes sans nouvel état complet ramène au GIF. Sans GIF lisible, un écran d’attente prend le relais.

Dans la console, sélectionner une touche ou un geste d’encodeur pour enregistrer une combinaison ou une séquence de frappes. Dans **Paramètres → Discord**, le sélecteur indique l’entrée Windows que le bouton tactile contrôle.

## Mode Helldivers

Toucher le bandeau animé en haut du M’PAD pour lancer l’animation de déploiement. Le mode Helldivers s’ouvre sur **Galaxie**. Les onglets **Planète**, **Slots** et **Rapport** sont accessibles en bas de l’écran. Le rapport peut être masqué dans les paramètres Windows. Super-Terre est au milieu et les zones représentent les secteurs, tracés à partir des coordonnées des planètes. Les Terminides sont en jaune, les Automatons en rouge et les Illuministes en violet. Les pourcentages sur les secteurs actifs indiquent la part de leurs planètes sous contrôle humain.

Sous la galaxie, les trois planètes les plus peuplées affichent leur effectif. Toucher une ligne ouvre le secteur sur la planète en surbrillance. Toucher une zone sur la carte ouvre aussi le secteur. La taille des points indique l’affluence et leur couleur indique la faction. Toucher une planète pour lire son nom, son effectif et son avancement, puis **Sélectionner** pour en faire ta planète de mission. La sélection ouvre la fiche **Planète** avec le secteur, la faction, l’avancement et le nombre de Helldivers disponibles. **Voir dans la galaxie** rouvre le secteur sur la page qui contient la planète. La flèche de retour depuis un secteur dézoome vers Galaxie. Le crâne ouvre la confirmation de sortie avec **Rester** et **Quitter**. La sélection est manuelle. L’API de la guerre galactique fournit des données globales.

Les quatre premiers slots sont communs aux planètes. À chaque entrée en mode Helldiver, les bonus 1 et 2 prennent les valeurs Renfort et Ravitaillement, accessibles par les touches 5 et 6 même sans planète sélectionnée. On peut les modifier pendant la session. Le bonus 3 suit la planète sélectionnée. Maintenir le doigt sur un slot pour ouvrir le catalogue illustré. Le catalogue s’ouvre sur les catégories Armes d’appui, Sacs et matériel, Véhicules, Frappes Eagle, Frappes orbitales, Tourelles, Défenses fixes et Mission. Toucher une catégorie pour l’ouvrir. Les commandes du bas ou un glissement changent de page. Toucher une ligne pour l’affecter au slot et afficher son icône. **Vider le slot** retire l’affectation. Pour les slots bonus, la catégorie Mission apparaît en tête du menu. Les réglages sont conservés dans le profil Windows. En mode Helldivers, le toucher déclenche les sept slots. Les six premières touches physiques déclenchent les six premiers. Les touches retrouvent leurs affectations habituelles à l’accueil.

Le catalogue contient 118 stratagèmes dotés d’un code et d’une image. Copier `Firmware/sdcard/ui/stratagems.rgb` vers `/ui/stratagems.rgb` sur la microSD pour afficher les icônes. Les noms et les codes sont utilisables hors ligne, même sans ce fichier. Les noms, codes et icônes proviennent de [The Helldivers Wiki](https://helldivers.wiki.gg/wiki/Stratagems), via la [Helldivers Data API](https://helldivers-api.dionatha.com.br/) du 13 décembre 2026. Images réduites à 32 × 32 et noms condensés ou traduits. Le catalogue et les images adaptées sont sous licence [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/). Le générateur se trouve dans `Firmware/tools/generate_stratagems.py`. L’effectif des bonus disponibles sur la planète choisie est à vérifier dans le jeu.

Dans le jeu, affecter les directions des stratagèmes à **Z** (haut), **S** (bas), **Q** (gauche) et **D** (droite) sur un clavier AZERTY. Régler l’ouverture de la liste sur **Ctrl gauche** en mode **Maintenir**. Lorsque le jeu est au premier plan, M’PAD saisit le code puis relâche Ctrl. Lancer ensuite la balise à la main. [Commandes et codes de stratagèmes](https://helldivers.wiki.gg/wiki/Stratagems)

## Éclairage WS2812B

Dans **Paramètres → Éclairage**, saisir le nombre de LED, choisir **Éteint**, **Couleur fixe**, **Arc-en-ciel** ou **Respiration lente**, puis cliquer sur **Appliquer**. La respiration fait varier l’intensité de la couleur choisie sur un cycle de huit secondes. La roue de couleur règle la teinte et la saturation. Le réglage de clarté, les couleurs prédéfinies et le champ HEX permettent d’affiner la couleur. Le curseur de luminosité va de 1 à 100 %, avec un plafond de 40 % sur le ruban. Le client mémorise les réglages et les renvoie à la reconnexion. Le ruban démarre éteint. La sortie de données est sur **GPIO6**, prévue dans le schéma du M’PAD. Le pilote RMT envoie le signal GRB à 800 kbit/s sans attendre la fin d’une trame dans la boucle principale. Le nombre de LED est réglable de 1 à 144. [RMT ESP32-C6](https://docs.espressif.com/projects/esp-idf/en/stable/esp32c6/api-reference/peripherals/rmt.html)

Alimenter le ruban en **5 V** avec une alimentation adaptée et relier sa masse à celle de l’ESP32. Pour la ligne de données, utiliser un convertisseur de niveau 3,3 V vers 5 V, par exemple un 74AHCT125, puis la résistance de **330 Ω** près de **DIN**. Faire les connexions hors tension. [Câblage et alimentation des rubans NeoPixel](https://learn.adafruit.com/adafruit-neopixel-uberguide/basic-connections)

## Protocole BLE

Service `6e400001-b5a3-f393-e0a9-e50e24dcca9e`, notifications `6e400003-…`, écriture avec réponse `6e400002-…`.

| Sens | Trame | Usage |
|---|---|---|
| ESP32 → PC | `01 id valeur` ou `02 id valeur` | Bouton ou rotation physique, trois octets |
| PC → ESP32 | `D4 01 seq index 0D payload` | Instantané en 13 fragments ordonnés. 15 octets utiles par fragment, 14 pour le dernier. |
| PC → ESP32 | `D4 02 seq index 14 payload` | Instantané v2 en 20 fragments, 15 octets utiles par fragment et 5 pour le dernier |
| PC → ESP32 | `D4 03 seq index 14 payload` | Instantané v3 avec référence du briefing, 292 octets en 20 fragments |
| PC → ESP32 | `D4 04 seq index 14 payload` | Instantané v4 avec référence du titre long, 294 octets |
| ESP32 → PC | `D1 01 seq état` | Instantané accepté si état vaut 1 |
| ESP32 → PC | `D2 01 action xLo xHi yLo yHi` | Action tactile versionnée |
| PC → ESP32 | `D5 01 état 00` | Résultat d’une commande média, 1 accepté, 2 refusé |
| PC → ESP32 | `D6 01 état salon` | État vocal, suivi du nom ASCII sur 17 octets, complété par des zéros |
| PC → ESP32 | `D6 04 état série nombreLo microDisponible initiales nombreHi 00` | Effectif vocal, état du micro et jusqu’à douze initiales |
| PC → ESP32 | `D8 idLo idHi position offsetLo offsetHi fin pixels` | Avatar RGB565 natif, de taille déterminée par l’effectif vocal |
| PC → ESP32 | `D9 idLo idHi 00 offsetLo offsetHi fin texte` | Briefing ASCII paginé, associé à l’identifiant de l’instantané |
| PC → ESP32 | `DA idLo idHi 04 offsetLo offsetHi fin données` | Secteur courant, fiche planète et sept slots illustrés, 330 octets |
| PC → ESP32 | `DA idLo idHi 05 offsetLo offsetHi fin données` | Version 04 suivie de huit effectifs uint32, 362 octets |
| PC → ESP32 | `DC idLo idHi 00 offsetLo offsetHi fin données` | Secteurs et grille de sélection, 4 951 octets. Avec affluence, trois entrées de 28 octets sont ajoutées, pour 5 035 octets au total. |
| PC → ESP32 | `DD idLo idHi 00 offsetLo offsetHi fin texte` | Titre long du morceau, transmis uniquement quand il change ou lors d’une reconnexion |
| PC → ESP32 | `E0 idLo idHi 00 offsetLo offsetHi fin texte` | Citation ASCII suivie d’un saut de ligne et de son auteur, 512 octets maximum |
| PC → ESP32 | `DE 01 seq mode nombre luminosite R G B` | Ruban WS2812B. Le mode vaut 0 (éteint), 1 (fixe), 2 (arc-en-ciel) ou 3 (respiration lente). La luminosité est comprise entre 0 et 100 et le firmware la plafonne à 40. |
| ESP32 → PC | `DF 01 seq état` | Le pilote RMT a accepté le réglage si état vaut 1. |

L’instantané est en little-endian. Le firmware accepte aussi les anciens instantanés de 194 et 290 octets. Les champs sont décrits dans `MpadPanelLink.h`. Le firmware n’applique qu’un message complet et valide. Les fragments d’instantané restent limités à 20 octets. Les avatars et les briefings utilisent la taille négociée par Bluetooth, jusqu’à 244 octets par fragment. Un changement de connexion efface le réassemblage, et Windows renvoie l’état complet.

Les actions 1 à 4 correspondent à précédent, lecture/pause, suivant et déplacement en millièmes. 5 change la carte, 6 ouvre les réglages, 7 bascule l’entrée du micro Windows et 9 transmet une paire brute pour la calibration. Les actions 10 à 13 gèrent le mode Helldivers, 20 à 25 enregistrent les codes manuels courts, 30 à 36 sélectionnent un identifiant du catalogue, 40 à 63 acceptent les anciens codes manuels à neuf directions 64 à 70 vident un slot 80 ouvre un secteur et 81 retrouve la planète sélectionnée dans son secteur. L’action 82 ouvre le secteur `x` et met en surbrillance la planète `y`. Le firmware indique la prise en charge de l’affluence par `y=1` à l’entrée dans le mode Helldiver (action 10). Sans cette indication, Windows envoie les anciens formats. Un effectif inconnu est représenté par `0xFFFFFFFF` dans les données du secteur. Le TFT et la SD restent sous le contrôle du firmware. Les callbacks BLE transmettent seulement les données.

## Essai sur le matériel

1. Connecter l’application pendant le GIF à environ 2 s, puis à environ 11 s lors d’un autre démarrage. L’écran doit quitter le GIF vers 8 s, puis vers 11 s respectivement.
2. Fermer le client après l’affichage principal et vérifier le retour du GIF. Réouvrir le client et vérifier la resynchronisation ainsi que le voyant vert. Tester le démarrage sans microSD.
3. Calibrer les coins, tester un appui, un long et un glissement. Vérifier les macros physiques pendant les mises à jour.
4. Tester une session Spotify ou autre session média Windows, avec puis sans lecture. Couper le réseau pour vérifier le diagnostic du cache Helldivers.
5. Vérifier les logs à 115200 bauds pour contrôler la mémoire libre, le minimum depuis le démarrage et le dernier temps d’application des données.
6. Rejoindre à deux le salon configuré et vérifier les avatars sur le TFT. Couper puis rouvrir le micro depuis le M’PAD, et vérifier que l’icône suit le micro Windows même si une autre application est au premier plan. Quitter le salon et vérifier l’état hors vocal.
