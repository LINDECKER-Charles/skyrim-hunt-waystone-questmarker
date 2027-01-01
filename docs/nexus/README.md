# Publication sur Nexus Mods

Aucune page ni aucun brouillon n'existe. Ce dossier tient ce qui va dans chaque champ du formulaire.

| Fichier | Champ Nexus |
|---|---|
| `summary.txt` | *Brief overview* (350 caractères au plus) |
| `description.bbcode` | *Description*, éditeur en BBCode |
| `file-description.txt` | Description du fichier (255 caractères au plus) |
| `requirements.md` | Prérequis, catégorie, tags |
| `permissions.md` | *Permissions & credits* |
| `../../.github/CHANGELOG.md` | *Changelogs* |
| `../images/*.png` | *Images* : couverture `nexus-cover.png`, en-tête `nexus-header.png` |

Aucune image n'est une capture du jeu : le dire en légende, et en ajouter prises en jeu.

## Avant la première publication

1. Dérouler les essais en jeu ci-dessous, et corriger ce qui doit l'être.
2. Relire les permissions de Hunt For The Way Stones et écrire à son auteur : [permissions.md](permissions.md).
3. Passer `ModInfo.Version` et `WayStonesQM_Tracker.Version()` à `1.0.0`, puis `build`.
4. Dater une section `1.0.0` dans `.github/CHANGELOG.md`, retirer l'avertissement des deux README, puis fusionner dans
   `main` : la CI publie la release GitHub `v1.0.0` et son archive.
5. Créer la page, y déposer l'archive **de cette release**, et remplir la déclaration de contenu du formulaire, exacte et
   complète. Publier.
6. Reporter l'adresse de la page et les identifiants dans `release/nexus.json`, poser le secret `NEXUS_API_KEY` dans
   l'environnement `nexus-mods`, puis la variable `NEXUS_PUBLISH=true` : les versions suivantes partent seules.

## Essais en jeu

D'abord, sur une sauvegarde faite exprès :

- [ ] Page Régions du menu : « Way stones reconnues » indique **16 / 16**, même loin des coffres.
- [ ] Cocher une région sans y avoir trouvé de way stone : sa quête entre au journal, un marqueur par way stone, au bon
  endroit sur la carte et la boussole.

Puis :

- [ ] Ouvrir un coffre : la way stone est trouvée, la quête de sa région démarre, les autres sont marquées.
- [ ] Ouvrir le coffre sans prendre la note : elle est trouvée aussi.
- [ ] Décocher la région, puis la recocher : la quête quitte le journal, revient avec son texte, garde ce qui est trouvé.
- [ ] Couper « Quêtes et marqueurs », puis le remettre : mêmes quêtes qu'avant.
- [ ] Couper le déverrouillage à la première trouvée, puis ouvrir un coffre : aucune quête ne démarre, le compte monte.
- [ ] « Déverrouiller toutes les régions » : la file de messages à l'écran reste supportable.
- [ ] « Oublier mes choix » : seules restent les régions où une way stone est trouvée.
- [ ] Menu, les deux pages : chaque région affiche son nom et son compte, par exemple « Haafingar (1/3) ».
- [ ] Page Way stones : les lieux d'une région verrouillée sont cachés ; cocher une way stone à la main termine son
  objectif.
- [ ] Finir une région : sa quête passe dans les quêtes terminées, le menu indique « Terminée ».
- [ ] Sauvegarde avec des coffres déjà vidés : ils sont comptés, notes gardées comme notes jetées.
- [ ] Nouvelle partie : le message d'accueil attend la fin de l'introduction.
- [ ] Jeu en français : textes, accents, noms des lieux.

Pour aller vite, à la console : `player.moveto <référence du coffre>`. Les références sont dans `data/waystones.csv`.
