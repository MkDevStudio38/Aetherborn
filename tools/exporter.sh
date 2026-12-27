#!/usr/bin/env bash
# Produit build/Aetherborn-windows.zip et build/Aetherborn-linux.tar.gz.
# Prérequis : « godot » (4.7.2, version .NET), ses modèles d'exportation, et le SDK .NET 10.
set -euo pipefail
cd "$(dirname "$0")/.."
rm -rf build
mkdir -p build/windows/Aetherborn build/linux/Aetherborn
godot --headless --import
godot --headless --export-release "Windows" build/windows/Aetherborn/Aetherborn.exe
godot --headless --export-release "Linux" build/linux/Aetherborn/Aetherborn.x86_64
test -s build/windows/Aetherborn/Aetherborn.exe
test -s build/linux/Aetherborn/Aetherborn.x86_64
# Godot peut terminer sans erreur alors que le code C# manque : on le vérifie.
ls build/windows/Aetherborn/data_*/Aetherborn.dll build/linux/Aetherborn/data_*/Aetherborn.dll
(cd build/windows && zip -qr ../Aetherborn-windows.zip Aetherborn)
tar -C build/linux -czf build/Aetherborn-linux.tar.gz Aetherborn
ls -lh build/*.zip build/*.tar.gz
# Fichiers des mises à jour automatiques, dans build/publication.
dotnet build -v quiet
godot --headless -- --publier=build
test -s build/publication/version.json
