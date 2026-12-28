#!/usr/bin/env bash
# Produit build/Aetherborn-essai.apk, la version d'essai pour Android. Séparé de exporter.sh : la publication automatique n'en sait rien.
# Prérequis : ceux de exporter.sh, le modèle android_release.apk, un SDK Android (ANDROID_HOME) et Java 17 (JAVA_HOME).
# La clé de signature reste hors du dépôt, qui est public :
#   GODOT_ANDROID_KEYSTORE_RELEASE_PATH, GODOT_ANDROID_KEYSTORE_RELEASE_USER, GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD
# Sans la même clé, Android refuse d'installer une version par-dessus la précédente.
# Avec un argument (x86_64), vise une autre architecture, pour un Android simulé.
set -euo pipefail
cd "$(dirname "$0")/.."
: "${ANDROID_HOME:?}" "${JAVA_HOME:?}" "${GODOT_ANDROID_KEYSTORE_RELEASE_PATH:?}" "${GODOT_ANDROID_KEYSTORE_RELEASE_USER:?}" "${GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD:?}"
arch=${1:-arm64-v8a}
version=$(sed -n 's/^config\/version="\(.*\)"$/\1/p' project.godot)
# On travaille sur une copie : les textures d'Android (ETC2) et ses réglages ne touchent ni au projet ni aux versions d'ordinateur.
copy=$(mktemp -d)
trap 'rm -rf "$copy"' EXIT
git ls-files -z --cached --others --exclude-standard | xargs -0 cp --parents -t "$copy"
cat tools/android/preset.cfg >> "$copy/export_presets.cfg"
sed -i "s/^version\/code=0/version\/code=$(date +%y%m%d%H)/; s/^version\/name=\"\"/version\/name=\"$version-essai\"/; s/^\(architectures\/.*\)=true/\1=false/; s/^architectures\/$arch=false/architectures\/$arch=true/" "$copy/export_presets.cfg"
sed -i 's/^\[rendering\]$/&\n\ntextures\/vram_compression\/import_etc2_astc=true/; s/^\[display\]$/&\n\nwindow\/handheld\/orientation=4/' "$copy/project.godot"
export XDG_CONFIG_HOME="$copy/.config" DOTNET_NOLOGO=1
mkdir -p "$XDG_CONFIG_HOME/godot" build
cat > "$XDG_CONFIG_HOME/godot/editor_settings-4.7.tres" <<FIN
[gd_resource type="EditorSettings" format=3]

[resource]
export/android/java_sdk_path = "$JAVA_HOME"
export/android/android_sdk_path = "$ANDROID_HOME"
FIN
out="$PWD/build/Aetherborn-essai.apk"
rm -f "$out"
cd "$copy"
godot --headless --import
godot --headless --export-release "Android" "$out"
# Godot peut terminer sans erreur alors que le code C# manque : on le vérifie, puis la signature.
unzip -l "$out" | grep 'mono/publish/.*/Aetherborn.dll' >/dev/null
"$(ls -d "$ANDROID_HOME"/build-tools/* | tail -1)/apksigner" verify --print-certs "$out"
ls -lh "$out"
