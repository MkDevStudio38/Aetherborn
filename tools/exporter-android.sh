#!/usr/bin/env bash
# Produit build/Aetherborn-android.apk, et les fichiers de sa mise à jour intégrée dans build/publication-android.
# Prérequis : ceux de exporter.sh, le modèle android_release.apk, un SDK Android (ANDROID_HOME) et Java 17 (JAVA_HOME).
# La clé de signature reste hors du dépôt, qui est public :
#   GODOT_ANDROID_KEYSTORE_RELEASE_PATH, GODOT_ANDROID_KEYSTORE_RELEASE_USER, GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD
# Sans la même clé, Android refuse d'installer une version par-dessus la précédente.
# Pour un essai dans un Android simulé : un argument (x86_64) vise une autre architecture, et ARGUMENTS s'ajoute à la ligne de commande du jeu.
set -euo pipefail
cd "$(dirname "$0")/.."
: "${ANDROID_HOME:?}" "${JAVA_HOME:?}" "${GODOT_ANDROID_KEYSTORE_RELEASE_PATH:?}" "${GODOT_ANDROID_KEYSTORE_RELEASE_USER:?}" "${GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD:?}"
arch=${1:-arm64-v8a}
version=$(sed -n 's/^config\/version="\(.*\)"$/\1/p' project.godot)
sdk="$(ls -d "$ANDROID_HOME"/build-tools/* | sort -V | tail -1)"
out="$PWD/build/Aetherborn-android.apk"
# On travaille sur une copie : les textures d'Android (ETC2) et ses réglages ne touchent ni au projet ni aux versions d'ordinateur.
copy=$(mktemp -d)
trap 'rm -rf "$copy"' EXIT
git ls-files -z --cached --others --exclude-standard | xargs -0 cp --parents -t "$copy"
# Ces textures ne servent qu'à la qualité ultra, réservée aux ordinateurs.
rm "$copy"/assets/textures/sol_relief.png* "$copy"/assets/textures/village_riche.png* "$copy"/assets/textures/village_relief.png* "$copy"/assets/textures/pre.png*
cat tools/android/preset.cfg >> "$copy/export_presets.cfg"
sed -i "s/^version\/code=0/version\/code=$(date -u +%y%m%d%H)/; s/^version\/name=\"\"/version\/name=\"$version\"/; s/^\(architectures\/.*\)=true/\1=false/; s/^architectures\/$arch=false/architectures\/$arch=true/; s|^command_line/extra_args=\"\"|command_line/extra_args=\"${ARGUMENTS:-}\"|" "$copy/export_presets.cfg"
sed -i 's/^\[rendering\]$/&\n\ntextures\/vram_compression\/import_etc2_astc=true/; s/^\[display\]$/&\n\nwindow\/handheld\/orientation=4/' "$copy/project.godot"
mkdir -p "$copy/.config/godot" build
cat > "$copy/.config/godot/editor_settings-4.7.tres" <<FIN
[gd_resource type="EditorSettings" format=3]

[resource]
export/android/java_sdk_path = "$JAVA_HOME"
export/android/android_sdk_path = "$ANDROID_HOME"
FIN
rm -rf "$out" build/android build/publication-android
(
  cd "$copy"
  export XDG_CONFIG_HOME="$copy/.config" DOTNET_NOLOGO=1
  godot --headless --import
  godot --headless --export-release "Android" "$copy/brut.apk"
)
# Godot peut terminer sans erreur alors que le code C# manque : on le vérifie.
unzip -l "$copy/brut.apk" | grep 'mono/publish/.*/Aetherborn.dll' >/dev/null
python3 tools/android/alleger.py "$copy/brut.apk" "$copy/leger.apk"
"$sdk/zipalign" -P 16 4 "$copy/leger.apk" "$out"
"$sdk/apksigner" sign --ks "$GODOT_ANDROID_KEYSTORE_RELEASE_PATH" --ks-key-alias "$GODOT_ANDROID_KEYSTORE_RELEASE_USER" \
  --ks-pass env:GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD --key-pass env:GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD --v4-signing-enabled false "$out"
"$sdk/apksigner" verify --print-certs "$out"
# Sans cette permission, la mise à jour intégrée se télécharge mais ne s'installe pas.
"$sdk/aapt2" dump permissions "$out" | grep REQUEST_INSTALL_PACKAGES
ls -lh "$out"
# Fichiers de la mise à jour intégrée.
mkdir -p build/android/Aetherborn
cp "$out" build/android/Aetherborn/base.apk
dotnet build -v quiet
godot --headless -- --publier-android=build
test -s build/publication-android/android.liste
