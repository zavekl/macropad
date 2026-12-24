# M’PAD

**Un macropad Bluetooth pour Windows, avec six touches, trois encodeurs et une console de configuration.** Le prototype repose sur un ESP32-C6 et un MCP23017. Les touches et molettes sont configurables directement sur le dessin dans l’application Windows.

![Console M’PAD avec le dessin du macropad et le récapitulatif des affectations](docs/images/console-mpad.png)

## Ce qui fonctionne

| Disponible dans cette version | Prévu pour une prochaine version |
| --- | --- |
| Détection et reconnexion Bluetooth Low Energy de l’ESP32-C6 | Affichage du morceau en cours via les sessions média de Windows |
| Capture d’un raccourci en pressant directement ses touches | Autres animations locales personnalisables |
| Actions distinctes pour les rotations gauche et droite et l’appui de chaque encodeur | |
| Pilotage du ruban WS2812B 5 V sur GPIO6 depuis **Paramètres → Éclairage** | |
| Volume, lecture, changement de piste et défilement des sorties audio Windows | |
| Retour visuel sur le dessin, sauvegarde locale et exécution en zone de notification | Mise en cohérence du plan matériel à quatre encodeurs avec un futur firmware |

L’écran affiché **dans l’application** montre la dernière action reçue. Le TFT **physique** affiche l'attente BLE, l'animation de démarrage depuis la microSD, puis la console des commandes.

## Aperçu du boîtier

![Rendu 3D de face du macropad, avec écran, six touches et trois encodeurs](docs/images/macropad-rendu-3d.png)

Le rendu montre le boîtier transmis pour ce projet. Voir aussi la [grande planche de câblage](docs/materiel/schema_macropad_grande_planche.svg) et l’[index matériel](docs/materiel/README.md).

## Démarrer

### 1. Récupérer le projet

```powershell
git clone https://github.com/zavekl/macropad.git
Set-Location macropad
```

Pour installer M’PAD sur Windows 11 x64, télécharger **MPAD-Setup-…-win-x64.exe** dans les fichiers de la [dernière release GitHub](https://github.com/zavekl/macropad/releases/latest). Double-cliquer sur l’installateur, puis ouvrir **M’PAD** depuis le menu Démarrer. L’installateur contient l’application et .NET et fonctionne hors ligne. Il installe M’PAD pour le compte Windows courant. Pour le retirer, utiliser **Paramètres → Applications → Applications installées**.

**MPAD.exe**, lorsqu’il est proposé séparément, est la version portable. Le firmware ESP32 s’installe séparément sur la carte en suivant les étapes plus bas.

### 2. Compiler et ouvrir l’application Windows

1. Installer le [SDK .NET 10 x64](https://dotnet.microsoft.com/download/dotnet/10.0) pour compiler, puis rouvrir le terminal. `dotnet --list-sdks` doit afficher une version `10.x`.
2. À la racine du dépôt, lancer `.\Compiler.cmd` ou double-cliquer sur **Compiler.cmd**.
3. Ouvrir `dist/win-x64/MPAD.exe`. Sur un autre PC, copier ou extraire **tout le dossier** de publication. Il contient déjà le runtime .NET.

Pour développer et lancer directement la version locale :

```powershell
dotnet run --project .\Windows\MPAD.csproj -c Release
```

Pour publier manuellement l’équivalent de `Compiler.cmd` :

```powershell
dotnet publish .\Windows\MPAD.csproj -c Release -r win-x64 --self-contained true -o .\dist\win-x64
```

L’application cible Windows 11 x64 avec Bluetooth LE. Elle se lance en utilisateur normal. Fermer sa fenêtre la laisse active dans la zone de notification. Un double-clic sur l’icône la rouvre et le menu **Quitter** arrête le logiciel.

### 3. Préparer l’ESP32-C6

1. Suivre le [brochage du firmware actuel](docs/materiel/prototype.md). Les plans à quatre encodeurs décrivent une autre configuration matérielle.
2. Dans Arduino IDE, installer le cœur [ESP32 par Espressif](https://docs.espressif.com/projects/arduino-esp32/en/latest/installing.html) et choisir **ESP32C6 Dev Module**.
3. Installer **NimBLE-Arduino 2.x**, **Adafruit MCP23017 Arduino Library**, **Adafruit BusIO**, **GFX Library for Arduino 1.6.9** et **AnimatedGIF 2.2.0**. Choisir **Flash Size : 16 MB**. La compilation automatique fixe les versions [dans le workflow](.github/workflows/build.yml).
4. Ouvrir [MPAD.ino](Firmware/MPAD/MPAD.ino), sélectionner le port COM de la carte, puis activer **USB CDC On Boot** si le câble est branché sur l’USB natif de l’ESP32. Téléverser pour que ce réglage soit pris en compte.
5. Ouvrir le moniteur série à **115200 bauds**. Le firmware indique l’adresse du MCP23017 détecté et répète `M'PAD BLE pret` quand il annonce son service.
6. Activer le Bluetooth sur le PC et attendre **Connecté** dans M’PAD. L’application découvre le périphérique automatiquement, en principe sans appairage manuel.

Sur le prototype utilisé pour le diagnostic, le MCP23017 répondait à **`0x27`**. Le firmware recherche toutes les adresses de `0x20` à `0x27`.

L'écran physique joue `/animations/super_earth_boot.gif` depuis la microSD pendant l'attente BLE, avec des cycles de huit secondes. Il passe à la console dès que le PC est connecté et que les huit premières secondes sont écoulées. Après une déconnexion, le GIF revient pendant l'attente et s'arrête dès que le PC se reconnecte. Sans carte ou GIF lisible, la console apparaît après connexion. Voir la [préparation de la carte et les essais](docs/animation-demarrage.md).

## Affecter les commandes

1. Cliquer sur une touche **B1 à B6** ou une molette **E1 à E3** dans le dessin. Pour une molette, choisir **Rotation gauche**, **Rotation droite** ou **Appui**.
2. Cliquer sur **Enregistrer un raccourci clavier**, puis appuyer sur la combinaison réelle. Les touches capturées apparaissent à l’écran.
3. Autre possibilité, ouvrir **Actions intégrées** et choisir par exemple **Sortie audio suivante**.
4. Cliquer sur **Appliquer**, puis tester sur le macropad. La commande reçue allume brièvement le contrôle correspondant dans le dessin.

Les panneaux **Switchs** et **Encodeurs** sous le dessin servent de récapitulatif. Les réglages sont conservés dans `%LOCALAPPDATA%\MPAD\macros.json`.

| Commande | Profil neuf |
| --- | --- |
| B1 | Ouvrir Discord |
| B2 | Ouvrir YouTube dans le navigateur par défaut |
| B3 | Ouvrir Deezer |
| B4 | Ouvrir Google Chrome |
| B5 | Ouvrir l’Explorateur |
| B6 | Afficher le bureau |
| E1 gauche / droite / appui | Baisser le volume / monter le volume / couper le son |
| E2 gauche / droite / appui | Piste précédente / suivante / lecture ou pause |
| E3 gauche / droite / appui | Sortie audio précédente / suivante / `Ctrl+0` |

M’PAD réutilise une fenêtre ouverte de Discord, Deezer, Chrome ou de l’Explorateur. Pour YouTube et les versions web de Discord et Deezer, il sélectionne l’onglet existant lorsqu’il peut le reconnaître. Discord et Deezer privilégient l’application installée. Ces actions sont disponibles dans **Actions intégrées** et les profils existants conservent leurs affectations, sauf B3 qui passe à Deezer si son unique action était « Ouvrir Spotify ».

Le défilement utilise les **sorties de lecture actives** de Windows. Le nom de la sortie choisie s’affiche dans l’écran du dessin et les affectations d’un profil existant restent prioritaires.

### Macros avancées

Le format historique accepte une action par ligne. Quitter M’PAD avant de modifier manuellement le fichier JSON, puis le rouvrir. Une affectation faite dans l’interface remplace la macro de la commande concernée.

| Action | Exemple |
| --- | --- |
| Touche ou combinaison | `key:Ctrl+Shift+S` |
| Insérer du texte | `text:Bonjour` |
| Ouvrir une application ou un fichier | `open:notepad.exe` |
| Attendre en millisecondes | `wait:200` |
| Volume | `volume+`, `volume-`, `mute` |
| Lecture et pistes | `play`, `previous`, `next` |
| Sortie de lecture | `audio-`, `audio+` |

```json
{
  "B1": "key:Ctrl+L\nwait:200\ntext:Bonjour"
}
```

Les frappes partent vers l’application au premier plan. Le Bloc-notes est un bon point de départ pour les tester. Windows peut bloquer l’envoi à une application lancée avec des droits plus élevés.

## Dépannage

| Symptôme | Vérification |
| --- | --- |
| `dotnet` affiche « No SDKs were found » | Installer le **SDK** .NET 10 x64 puis rouvrir le terminal. |
| `Compiler.cmd` échoue car MPAD.dll est utilisée | Choisir **Quitter** dans la zone de notification, puis relancer la compilation. |
| Aucun texte dans le moniteur série | Vérifier le port COM, activer USB CDC On Boot pour l’USB natif et téléverser à nouveau. À 115200 bauds, redémarrer la carte. |
| `MCP23017 introuvable` | Vérifier 3,3 V, masse, SDA GPIO16, SCL GPIO17 et les ponts d’adresse. Le firmware n’annonce alors aucun service BLE. |
| `M'PAD BLE pret` mais connexion impossible | Vérifier le Bluetooth Windows, ouvrir la version récente de M’PAD, rapprocher la carte et relever le message affiché dans la console. |
| Un cran d’encodeur sur deux est reconnu | Vérifier A/B et essayer `stepsPerClick = 2` dans le firmware si le modèle d’encodeur le nécessite. |
| Un bouton ou un axe d’encodeur réagit mal | Vérifier le [brochage réellement compilé](docs/materiel/prototype.md), en particulier la restriction Microchip sur GPA7 et GPB7. |
| Le changement de sortie ne fait rien | Vérifier que Windows a au moins deux sorties **actives** et que le geste est affecté à la sortie suivante ou précédente. |

## Organisation du dépôt

| Chemin | Contenu |
| --- | --- |
| [Windows/](Windows/) | Application WPF, façade interactive, capture, client BLE et actions Windows |
| [Firmware/MPAD/](Firmware/MPAD/) | Firmware Arduino ESP32-C6 |
| [examples/](examples/) | Essai indépendant du MCP23017 avec un interrupteur |
| [docs/materiel/](docs/materiel/) | Brochage, schémas, plan de soudure et notes sur les composants |
| [docs/protocole-ble.md](docs/protocole-ble.md) | Service Bluetooth et format des notifications |
| [docs/interface-tactile.md](docs/interface-tactile.md) | Installation du client tactile, calibration et données d’écran |
| [docs/developpement.md](docs/developpement.md) | Compilation reproductible, contrôles et flux Git |
| [docs/images/](docs/images/) | Rendu 3D fourni et aperçu de la console Windows |

`main` est la branche de référence. `develop` sert à intégrer les prochains changements. Voir le [guide de développement](docs/developpement.md) pour le flux de branches et les vérifications.

## État du prototype

La connexion BLE a été observée sur l’ESP32-C6 du projet et la publication Windows x64 a été vérifiée. Le câblage et chaque action doivent être retestés sur l’assemblage complet. Le firmware actuel n’implémente pas l’authentification BLE ni le choix entre plusieurs périphériques M’PAD. Tester avec une seule carte dans un environnement de confiance.
