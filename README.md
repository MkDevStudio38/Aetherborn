# Aetherborn

Jeu d'aventure heroic fantasy en 3D, solo, en vue à la troisième personne. Chaque partie génère une île différente.
Les formes sont lisses et texturées, et le jeu vise les PC modestes, sous Windows et Linux.

## Jouer

1. Décompresse l'archive de ton système.
2. Lance `Aetherborn.exe` (Windows) ou `Aetherborn.x86_64` (Linux).

| Touche (clavier AZERTY) | Action |
| --- | --- |
| Z Q S D | Se déplacer |
| Espace, Maj | Sauter, courir |
| Clic gauche | Frapper, récolter, creuser avec la pioche |
| Clic droit | Manger ou se soigner |
| E | Ramasser |
| Tab | Sac et fabrication |
| F | Allumer la torche |
| 1 à 8, molette | Choisir un objet |
| Avancer contre une paroi | Grimper |
| F3 | Afficher les images par seconde |

Les touches suivent leur position : un clavier QWERTY utilise W A S D.

## Ce que contient cette étape

- Une île d'environ 2 km de large : prairie, forêt, marais, désert, toundra, montagnes et plages.
- Des grottes avec charbon, fer et cristaux, et un terrain que l'on peut creuser.
- La récolte, neuf recettes, la faim, l'énergie, le cycle jour et nuit.
- Un premier monstre, le gobelin, et une suite d'objectifs pour débuter.
- Des sauvegardes automatiques.
- Une finesse d'image qui s'ajuste seule pour rester fluide.

À venir : donjons, magie, villages, métiers, quêtes, puis le château.

## Limites du creusage

- La roche mère, 35 m sous le niveau de la mer, est incassable.
- On ne creuse pas au bord de l'eau, car l'eau ne coule pas.
- On retire de la matière, mais on ne peut pas en reposer.

## Développer

Il faut [Godot 4.7.2, version .NET](https://godotengine.org/download/archive/4.7.2-stable/) et le SDK .NET 10.
Ouvre `project.godot` dans l'éditeur, puis appuie sur F5.

- `tools/tester.sh` vérifie les règles et joue une partie complète sans affichage.
- `tools/exporter.sh` produit les archives Windows et Linux dans `build/`.

| Dossier | Rôle |
| --- | --- |
| `src/World` | Génération de l'île, terrain, végétation, jour et nuit |
| `src/Entities` | Héros, gobelin, personnages animés |
| `src/Items` | Objets, recettes, sac |
| `src/Art` | Modèles 3D construits par code |
| `src/UI` | Menus et affichage en jeu |
| `src/Core` | Déroulement de la partie, sauvegardes, options, sons |
| `src/Dev` | Essais automatisés, absents de la version distribuée |

### Fonctionnement du terrain

Le terrain est une densité calculée à partir de la graine, puis transformée en surface lisse (« surface nets »).
Il est détaillé et creusable autour du joueur. Au loin, un relief simplifié le remplace.
Une sauvegarde ne contient que la graine, les trous creusés et les éléments récoltés.

`GameEvents` annonce ce qui se passe (objet gagné, monstre vaincu, biome atteint).
Les quêtes, les métiers et les compétences pourront s'y brancher.

## Licences

Les polices Cinzel et Alegreya Sans sont sous licence SIL OFL 1.1 (`assets/fonts`).

## Textures

Les images de `assets/textures` sont dessinées par `tools/textures.py` (Python, avec numpy et Pillow). Relance ce script après l'avoir modifié. La couleur vient toujours des modèles et du terrain : les textures ne portent que le détail et la découpe des feuilles.

## Fluidité

En jeu : Échap, Options, « Chercher ce qui ralentit le jeu ». La mesure dure une vingtaine de secondes et affiche ce que coûte chaque partie de l'image.
