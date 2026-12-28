#!/usr/bin/env bash
# Vérifie les règles du jeu, puis joue une partie complète sans affichage.
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet build -v quiet
godot --headless --import >/dev/null
godot --headless -- --tests
godot --headless --fixed-fps 60 -- --essai
godot --headless --fixed-fps 60 -- --essai --escalade --graine=1234
godot --headless --fixed-fps 60 -- --essai --allure
godot --headless --fixed-fps 60 -- --essai --donjon
for n in 0 1 2 3 4 5 6 7; do
  godot --headless --fixed-fps 60 -- --essai --epreuves --numero=$n
  godot --headless --fixed-fps 60 -- --essai --gardiens --numero=$n --manches=2
done
godot --headless --fixed-fps 60 -- --essai --village
godot --headless --fixed-fps 60 -- --essai --foyers
godot --headless --fixed-fps 60 -- --essai --metiers
godot --headless --fixed-fps 60 -- --essai --bouclier
godot --headless --fixed-fps 60 -- --essai --arc
godot --headless --fixed-fps 60 -- --essai --usure
godot --headless --fixed-fps 60 -- --essai --savoirs
godot --headless --fixed-fps 60 -- --essai --recettes
godot --headless --fixed-fps 60 -- --essai --carte
godot --headless --fixed-fps 60 -- --essai --manette
godot --headless --fixed-fps 60 -- --essai --coffres
godot --headless --fixed-fps 60 -- --essai --quetes
for n in 0 1 2 3 4; do
  godot --headless --fixed-fps 60 -- --essai --recits --numero=$n
  godot --headless --fixed-fps 60 -- --essai --recits --numero=$n --choix=1
done
godot --headless --fixed-fps 60 -- --essai --chateau
godot --headless --fixed-fps 60 -- --essai --chateau --nom
godot --headless --fixed-fps 60 -- --essai --preambule
godot --headless --fixed-fps 60 -- --essai --ferme
godot --headless --fixed-fps 60 -- --essai --maison
godot --headless --fixed-fps 60 -- --essai --monture
godot --headless --fixed-fps 60 -- --essai --nature
godot --headless -- --essai --bruits
godot --headless -- --essai --musique          # en temps réel : le son ne s'accélère pas
