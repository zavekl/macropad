# M’PAD : interface tactile et intégrations Windows

Demande utilisateur du 12 décembre 2026, transmise au chat Codex qui a intégré le tactile. Ce document décrit le travail demandé ; les fonctions listées ne sont pas encore implémentées. Le code tactile présent dans le dépôt est la base à conserver.

## Référence visuelle et choix validés

![Maquette de référence : valeurs illustratives, fonctions proposées](images/interface-tactile-broforce-helldivers-concept.png)

- Style graphique : pixel art et typographie inspirés de Broforce ; décors fixes inspirés de Helldivers 2, console noire, métal, jaune, Super-Terre et destroyer orbital.
- Écran portrait 320 × 480. La maquette doit être adaptée à cette résolution réelle, avec des textes lisibles et des cibles tactiles suffisamment grandes. Les valeurs et pseudos de la maquette sont fictifs.
- Ne pas reprendre le profil « Bureau », le réglage « LED 45 % » ou la grille Copier/Coller/Capture/etc. Ce refus concerne l'interface TFT ; conserver les commandes et affectations physiques existantes du client Windows.
- Trois blocs : Discord en haut, carte Helldivers au centre, musique en bas. Libérer l'espace des blocs masqués ou inactifs.
- Le client lourd Windows est le centre de configuration et d'acquisition des données. Le firmware reçoit des données compactes et des réglages ; les personnaliser ne doit pas nécessiter de recompilation.

## Matériel et base de code à préserver

- Dépôt courant : `E:\Electronique\MacroPad\macropad-github` ; firmware `Firmware/MPAD`, application WPF .NET 10 `Windows/MPAD.csproj`.
- Un autre exemplaire existe dans `E:\Electronique\MacroPad\App\MPAD-source\MPAD` : vérifier la destination réellement utilisée avant toute synchronisation, ne pas écraser aveuglément cet ancien exemplaire.
- ESP32-C6, Flash 16 Mo, Arduino_GFX / ST7796, SD et TFT partagent SPI. SCK 18, MOSI 19, MISO 20, TFT_CS 21, DC 22, RST 23, SD_CS 11. Conserver les CS indépendants et les transactions déjà en place, ainsi que MpadSpiBus.
- Le réglage TFT actuel est 12 MHz, SD 4 MHz ; `panelIps=true` traite le rendu négatif signalé, à valider sur matériel. Ne pas modifier le câblage, les fonctions des touches/encodeurs, les LED, ni les UUID BLE existants.
- FT6336U à 0x38 : `MpadTouch.h` utilise I²C logiciel SDA GPIO0, SCL GPIO1, reset GPIO3, interrogation toutes les 30 ms. Conserver ce fonctionnement validé, sans déplacer le bus tactile vers Wire. Le MCP23017 reste sur Wire SDA16/SCL17, recherche d'adresse 0x20–0x27 (prototype : 0x27).
- `touch.poll(now)` puis `screen.setTouch(touch.online,touch.down,touch.x,touch.y)` sont déjà présents. `setTouch` alimente actuellement seulement des variables et un diagnostic X/Y dans MpadDisplay ; il faut ajouter la reconnaissance des gestes et les actions, pas réinstaller le pilote tactile.
- GIF `/animations/super_earth_boot.gif` : démarrer pendant les annonces BLE, boucler si non connecté, durée minimale totale 8 s. Connexion à 2 s → interface à 8 s ; connexion à 11 s → arrêt dès détection à 11 s, sans attendre 16 s. Ne pas relancer après une simple reconnexion une fois l'interface principale atteinte. Absence SD/GIF : attente fixe puis interface après connexion. Conserver la lecture progressive AnimatedGIF, les petits tampons, et le comportement de reprise des annonces BLE.

## Blocs de l'écran

### Helldivers 2

Mode automatique : afficher l'ordre principal / campagne principale lorsqu'il en existe un, avec objectif, progression exploitable et échéance. Sinon, afficher une planète suivie, une défense/campagne active ou une transmission du Haut Commandement, selon les préférences Windows et les données disponibles.

Le client doit pouvoir choisir le mode automatique ou une carte fixe, une planète favorite depuis une liste, les champs affichés et une rotation des cartes désactivée / 15 s / 30 s. Ne pas coder en dur une planète, un ordre, un pourcentage ou une saison de guerre. Gérer les objectifs multiples, les champs manquants, l'absence d'ordre et l'indisponibilité réseau ; conserver la dernière donnée avec sa fraîcheur et un état explicite.

Source à étudier : API communautaire non officielle, `https://api.helldivers2.dev`, dépôt `https://github.com/helldivers-2/api`, spécification `https://helldivers-2.github.io/api/openapi/Helldivers-2-API.json`. Endpoints documentés : assignments, campaigns, planets, dispatches. Respecter les limites et en-têtes de l'API, identifier l'application par X-Super-Client, temporiser les 429 et mettre en cache. Prévoir une actualisation modérée, par exemple 30–60 s. Les données portent sur la guerre galactique ; ne pas inventer les PV, munitions ou la mission personnelle du joueur.

### Musique

Titre, artiste, lecture/pause, position, durée et barre de progression en bas. Récupération par le client PC, avec préférence Spotify et prise en compte des capacités de la session média Windows réellement disponible. Ne pas imposer une API Spotify si la session média Windows suffit.

Prévoir précédent / lecture-pause / suivant ; le déplacement dans la piste n'est actif que si la session le permet. Sans lecture, masquer ou afficher un état de repos selon le réglage Windows. Gérer titres longs et changement de piste. Pochette facultative, subordonnée à la lisibilité et au débit BLE. La barre avance localement avec millis() entre les synchronisations et se fige en pause ; pas de transfert plein écran à chaque seconde.

### Discord

Objectifs souhaités : salon vocal, participants, personne qui parle, mute et deafen. Les accès RPC vocaux documentés sont soumis aux permissions/approbations Discord ; leur disponibilité pour cette application n'est pas encore validée. Références : `https://discord.com/developers/topics/rpc` et `https://discord.com/developers/topics/oauth2#shared-resources-oauth2-scopes`.

Établir la voie autorisée et ses capacités avant de promettre la synchronisation en direct. Prévoir dans Windows un état de configuration et des diagnostics honnêtes, et masquer/désactiver les fonctions indisponibles. Ne pas utiliser un token de compte utilisateur ni présenter un état de macro présumé comme le vrai statut Discord. Si des identifiants/permissions externes sont indispensables, terminer les parties indépendantes avant de demander les seuls éléments manquants. Les données fictives restent réservées à un mode aperçu clairement identifié.

## Interactions tactiles proposées

- Appui court et relâchement sur la même cible : une seule action. Éviter les notifications en continu pendant que le doigt reste posé.
- Glissement horizontal dans le bloc central : carte Helldivers suivante/précédente. Appui sur la carte : détail puis retour. Appui long : réglages rapides / réglages de l'écran, sans chevaucher les appuis simples.
- Bloc musique : zones précédent, pause/lecture, suivant ; barre déplaçable seulement si cette action est prise en charge par le client.
- Bloc Discord : mute/deafen seulement lorsque la connexion de contrôle est réellement opérationnelle. Afficher l'état confirmé.
- Gérer seuil de mouvement, durée, annulation et anti-rebond ; distinguer un glissement d'un appui. Inhiber les gestes de l'interface pendant le GIF.
- Les coordonnées FT6336U sont brutes : vérifier bornes, orientation, permutation X/Y et miroir sur le matériel. Prévoir calibration/configuration persistante plutôt que supposer un mapping correct à 320 × 480. Aucun accès SPI dans les callbacks BLE.

## Liaison PC ↔ firmware

Le protocole actuel ne suffit pas : la caractéristique `6e400003-b5a3-f393-e0a9-e50e24dcca9e` ne transmet que les événements physiques vers le PC, au format trois octets. Conserver les types 0x01 et 0x02 et leur interprétation dans le client.

Ajouter un canal d'écriture Windows → ESP32 pour réglages et données et un format versionné pour les actions tactiles vers Windows, sans ambiguïté avec les macros physiques. Une caractéristique RX séparée, par exemple le UUID UART `6e400002-b5a3-f393-e0a9-e50e24dcca9e`, est une option à valider en implémentation.

Le protocole doit gérer le MTU réellement disponible, la fragmentation, la taille maximale des messages, la validation des chaînes/champs, les messages partiels, la reconnexion, une resynchronisation complète, et des accusés ou états de commande pour ne pas afficher de succès fictif. Coalescer les mises à jour et limiter leur cadence. Les callbacks déposent des données dans une structure/queue bornée ; l'affichage se fait depuis son propriétaire existant. Ne pas dessiner depuis NimBLE, le thread UI Windows ni pendant que la tâche GIF possède le SPI.

## Client Windows

Mettre à jour l'application existante, pas uniquement le sketch. Ajouter une page/section « Écran tactile » avec aperçu 320 × 480, blocs visibles, configuration Helldivers, choix musique, état Discord, gestes et calibration. Sauvegarder ces préférences séparément des macros existantes. Reconnexion et relance du client doivent resynchroniser les réglages et les données.

Préserver les macros, l'éditeur des affectations, les rotations/appuis des trois encodeurs, la publication Windows et le fonctionnement en zone de notification. Séparer acquisition réseau/média, état d'affichage, BLE et vue WPF pour garder l'application réactive.

## Vérification attendue et livraison

1. Compiler le firmware ESP32-C6 (Flash 16 Mo) et le client Windows ; mettre à jour le protocole et la documentation.
2. Tests utiles du cadrage BLE : messages fragmentés/tronqués/trop longs, MTU minimal, reconnexion, commandes anciennes et tactiles distinguées. Vérifier les gestes : appui unique, glissement sans appui parasite, appui long, limites de l'écran.
3. Vérifier sans réseau, sans Spotify, sans Discord autorisé, sans SD/GIF, et sans ordre Helldivers : états explicites et aucune donnée inventée hors aperçu.
4. Sur matériel : couleurs, calibration aux quatre coins, annonces BLE pendant le GIF, minimum 8 s et arrêt après connexion tardive, non-répétition à la reconnexion, conservation des commandes physiques et réactivité pendant les mises à jour.
5. Mesurer temps de transfert et RAM libre en fonctionnement ; décors fixes et zones modifiées seulement, pas de framebuffer plein écran ni d'animation de crâne.
6. Livrer sources, binaires et instructions de publication/téléversement. Distinguer les contrôles effectivement exécutés des validations matérielles et permissions Discord encore nécessaires.

L'utilisateur a demandé de transmettre ce travail à Codex et de mettre à jour les deux côtés. Commencer par inspecter les modifications locales existantes et ne pas les écraser. Ce document et la maquette sont un cadrage de réalisation, pas une déclaration de fonctionnalités déjà livrées.
