# Développement

## Branches

- `main` contient la version de référence.
- `develop` reçoit le travail d’intégration.
- Pour une évolution, créer une branche à partir de `develop` et ouvrir une pull request vers `develop`. Pour livrer une version, ouvrir une pull request de `develop` vers `main`.

```powershell
git switch develop
git pull --ff-only
git switch -c feature/nom-court
```

Le [workflow de vérification](../.github/workflows/build.yml) compile Windows x64 et le firmware ESP32-C6. Pour construire l’installateur localement avec PowerShell 7.3 ou ultérieur et le SDK .NET 10 :

```powershell
./Windows/Installer/Build-Setup.ps1 -Version 0.1.0
```

Le fichier `dist/installer/MPAD-Setup-0.1.0-win-x64.exe` contient le MSI WiX et l’application autonome. Vérifier l’installation, le lancement depuis le menu Démarrer et la désinstallation avant publication. Pour livrer la version, créer un tag au format `v0.1.0` et joindre l’EXE d’installation à la release GitHub. L’artefact **MPAD-win-x64** du workflow contient les versions installable et portable. Les binaires Arduino sont dans un artefact séparé.

## Compiler le firmware depuis Arduino CLI

La configuration ci-dessous reprend les versions utilisées pour la validation. Le sketch reste utilisable depuis Arduino IDE.

```powershell
arduino-cli core update-index --additional-urls https://espressif.github.io/arduino-esp32/package_esp32_index.json
arduino-cli core install esp32:esp32@3.3.12 --additional-urls https://espressif.github.io/arduino-esp32/package_esp32_index.json
arduino-cli lib install "NimBLE-Arduino@2.6.0" "Adafruit MCP23017 Arduino Library@2.3.2" "Adafruit BusIO@1.17.4" "GFX Library for Arduino@1.6.9" "AnimatedGIF@2.2.0"
arduino-cli compile --fqbn esp32:esp32:esp32c6:CDCOnBoot=cdc,FlashSize=16M --output-dir dist/esp32-c6 Firmware/MPAD
```

Pour Windows, utiliser la [commande de compilation du README](../README.md#2-compiler-et-ouvrir-lapplication-windows). Quitter l’instance déjà lancée avant de remplacer les DLL du dossier de publication.

## Contrôles sur matériel avant une livraison

1. Confirmer l’adresse I²C et l’annonce BLE au démarrage.
2. Vérifier les six touches, les trois appuis et les deux sens de rotation de chaque encodeur.
3. Affecter un raccourci, fermer et rouvrir l’application, puis vérifier que l’affectation persiste.
4. Tester le défilement dans les deux sens avec au moins deux sorties audio Windows actives.
5. Redémarrer l’ESP32 et vérifier que l’application se reconnecte.
6. Après intégration du TFT ou du ruban, mesurer la RAM réellement libre et tester les commandes pendant une animation.

Les caches .NET/Arduino, les sorties `bin`, `obj`, `dist` et le profil utilisateur restent locaux. Pour modifier le protocole, mettre à jour le firmware, le client Windows et la [spécification BLE](protocole-ble.md) dans la même proposition.
