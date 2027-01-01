<p align="center"><img src="docs/images/banner.png" alt="Way Stones Quest Markers : des quêtes et des marqueurs pour les 16 way stones de Hunt For The Way Stones" width="100%"></p>

# <img src="docs/images/logo.png" alt="" width="48" align="top"> Way Stones Quest Markers

[English](README.md) | **Français**

[![Licence : GPL-3.0-or-later](https://img.shields.io/badge/licence-GPL--3.0--or--later-blue.svg)](LICENSE)

Des quêtes de journal pour [Hunt For The Way Stones](https://www.nexusmods.com/skyrimspecialedition/mods/18447) de
mrstiffy, sur Skyrim Special Edition. Ses 16 way stones sont réparties en 5 régions. Ouvrez la première d'une région :
une quête démarre et marque les autres sur la carte et la boussole.

> **La version 0.1.0 est une première version.** Gardez une sauvegarde d'avant l'installation.

## Fonctionnalités

- 5 quêtes, une par région, avec un objectif et un marqueur par way stone.
- La première way stone ouverte dans une région déverrouille sa quête.
- Aucune way stone trouvée dans une région ? Cochez-la dans le menu : sa quête démarre aussitôt.
- Chaque région peut être masquée, et un interrupteur coupe toutes les quêtes et tous les marqueurs du mod. Les way
  stones restent comptées.
- Une page qui liste les 16 way stones. Les lieux d'une région restent cachés tant qu'elle n'est pas déverrouillée.
- Fonctionne sur une partie en cours : les coffres déjà vidés sont reconnus.

<p align="center"><img src="docs/images/region-unlock.png" alt="Une way stone ouverte, puis les trois autres de sa région marquées sur la carte" width="100%"></p>

## Prérequis

- Skyrim Special Edition ou Anniversary Edition.
- [Hunt For The Way Stones](https://www.nexusmods.com/skyrimspecialedition/mods/18447), son fichier d'origine, **non
  converti en ESL ou ESM**.
- [SKSE64](https://www.nexusmods.com/skyrimspecialedition/mods/30379) et
  [SkyUI](https://www.nexusmods.com/skyrimspecialedition/mods/12604).

Le plugin est léger (drapeau ESL) : il n'occupe pas d'emplacement de plugin ordinaire.

## Installation

1. Installez Hunt For The Way Stones, puis l'archive de la
   [dernière version](https://github.com/LINDECKER-Charles/skyrim-hunt-waystone-questmarker/releases/latest), avec MO2
   ou Vortex.
2. Activez `WayStonesQuestMarkers.esp` et chargez-le **après** `HuntForTheWayStones.esp`, son master.
3. En jeu, ouvrez le coffre d'une way stone, ou choisissez vos régions dans le menu de configuration des mods,
   **Way Stones Quest Markers**.

Quelques secondes après le premier chargement, ou dès que l'introduction d'une nouvelle partie vous rend les commandes,
un message renvoie au menu.

## Le menu

Les changements s'appliquent à la fermeture du menu. Ils sont enregistrés avec la partie.

| Page Régions | Effet |
|---|---|
| Quêtes et marqueurs | Activé par défaut. Désactivé : les quêtes de ce mod encore en cours quittent le journal, avec leurs marqueurs. Vos choix sont gardés. |
| Déverrouiller à la première trouvée | Activé par défaut. Désactivé : seules les régions que vous cochez ont une quête. |
| Déverrouiller toutes les régions, masquer toutes les régions | Coche ou décoche les 5 régions. |
| Oublier mes choix | Les régions cochées ou décochées à la main suivent de nouveau vos découvertes. |
| Way stones reconnues | Combien des 16 le mod a trouvées dans votre jeu. Doit indiquer *16 / 16*. |
| Régions | Une case par région, avec son compte. Une région finie indique *Terminée*. |

La page **Way stones** liste les 16 way stones par région, chacune nommée d'après un lieu proche. Cochez vous-même
celle que le jeu aurait manquée. La dernière d'une région termine sa quête pour de bon.

<p align="center"><img src="docs/images/illustration-mcm.png" alt="Illustration de la page des régions, en anglais : Falkreath cochée à la main avant d'y avoir trouvé une way stone" width="80%"></p>

## Où elles sont

<details>
<summary>Spoiler : carte des 16 way stones</summary>
<p align="center"><img src="docs/images/way-stones-map.png" alt="Les 16 way stones sur la carte de Bordeciel, par région" width="100%"></p>
</details>

## Langues

- Les noms des lieux viennent de votre jeu, dans sa langue.
- Les textes de ce mod sont en anglais et en français. Les autres langues du jeu reçoivent l'anglais.

Pour en ajouter une : [CONTRIBUTING](.github/CONTRIBUTING.md) (en anglais).

## Compatibilité

- **Rien n'est modifié** : aucun enregistrement de Hunt For The Way Stones, ni du jeu, n'est remplacé. Ses coffres, leurs
  serrures et leur butin restent tels quels.
- **Les traductions de Hunt For The Way Stones** sont compatibles tant qu'elles gardent ses FormID.
- **Les copies converties en ESL ou ESM ne sont pas prises en charge** : une conversion en ESL renumérote les coffres, et
  le jeu ne garde pas en mémoire ceux d'un ESM. Un message indique combien de way stones manquent.

## Limites

- Si la dernière way stone d'une région est ouverte pendant que sa quête est masquée, cette quête n'apparaîtra pas parmi
  les terminées. Le menu indique *Terminée*.
- Sur une partie en cours, une way stone compte comme trouvée si son coffre ne contient plus sa note. Si vous portez moins
  de notes qu'il n'y a de coffres vidés, le coffre doit aussi être déverrouillé. Cochez à la main celles qui
  manqueraient.
- Comme pour tout mod à scripts, la désinstallation en cours de partie est déconseillée.

## En cas de problème

1. Le menu dit qu'il compte les way stones : fermez-le et revenez quelques secondes plus tard.
2. Le nombre de way stones reconnues est inférieur à 16 : réinstallez le fichier d'origine de Hunt For The Way Stones.
3. Une région est cochée mais sans marqueur : ouvrez le journal et vérifiez que sa quête est active.
4. Le menu n'apparaît pas : SkyUI ou SKSE ne tourne pas.
5. Sinon, [ouvrez un ticket](https://github.com/LINDECKER-Charles/skyrim-hunt-waystone-questmarker/issues/new/choose) avec
   les lignes de votre journal Papyrus qui contiennent `WayStonesQM`.

## Fonctionnement

Le plugin ajoute 7 quêtes et 2 messages, générés par un programme C# bâti sur
[Mutagen](https://github.com/Mutagen-Modding/Mutagen) à partir de [`data/waystones.csv`](data/waystones.csv) et de
[`data/texts/`](data/texts), puis contrôlés contre le Hunt For The Way Stones installé avant leur publication dans
`dist/`. Les quatre scripts Papyrus sont dans [`src/Papyrus`](src/Papyrus). Détails :
[docs/TECHNICAL.md](docs/TECHNICAL.md) (en anglais).

## Licence et crédits

[GPL-3.0-or-later](LICENSE) pour ce dépôt. Hunt For The Way Stones est l'œuvre de mrstiffy ; aucun de ses fichiers n'est
ici. Les images montrent du contenu de Skyrim : il reste celui de Bethesda, voir
[docs/images/CREDITS.md](docs/images/CREDITS.md).
