# Décisions de conception

Ce qui a été décidé, par qui et pourquoi. Une entrée ajoutée ne se réécrit pas : une décision qui change en reçoit une
nouvelle.

## Demandé par le mainteneur (2027-01-01)

- Ajouter des **marqueurs et des quêtes pour récupérer toutes les way stones** de Hunt For The Way Stones, dans l'esprit
  de Skyshards Quest Markers et de Ducky Quest Markers.
- **Regrouper par région géographique.** Dès qu'une way stone d'une région est débloquée, la quête de cette région se
  déverrouille et montre les autres autour.
- Un MCM **configurable, activable et désactivable**.
- Pouvoir **déverrouiller depuis le MCM la quête d'une région où aucune way stone n'a été trouvée**, pour que le joueur ne
  soit pas bloqué.
- Publier sur GitHub. Pas de brouillon Nexus pour le moment.

## Choix de réalisation

Faits pendant le développement pour répondre à ces demandes. Ils n'ont pas été arbitrés par le mainteneur et restent
ouverts.

| Choix | Raison |
|---|---|
| 5 régions : Haafingar ; Hjaalmarch et le Clos ; la Crevasse et Blancherive ; Épervine ; Estemarche et la Brèche | Une quête par châtellerie aurait donné des quêtes d'une seule way stone. Deux châtelleries voisines en partagent une quand l'une des deux en a trop peu. |
| Une way stone est trouvée quand son coffre est ouvert | Le mod d'origine n'a ni script, ni quête, ni compteur. L'état de ses coffres est la seule trace laissée. |
| Déverrouillage par la première trouvaille activé d'office, réglable | C'est le fonctionnement demandé. L'interrupteur sert à qui veut tout choisir à la main. |
| Un choix fait dans le menu l'emporte sur les trouvailles, jusqu'à « Oublier mes choix » | Une région masquée à la main ne doit pas revenir à la trouvaille suivante. |
| Les lieux d'une région non déverrouillée restent cachés dans le menu | La page ne doit pas vendre la mèche avant la première trouvaille. |
| Chaque way stone se coche à la main | Recours si une trouvaille d'avant l'installation n'est pas reconnue. |
| Les objectifs nomment un lieu proche, par un alias | Les way stones n'ont pas de nom. Le lieu s'affiche dans la langue du jeu sans reconstruire le mod. |
| Aucun enregistrement du mod d'origine ni du jeu remplacé | Compatible avec les autres mods et avec les traductions. |
| Copies du mod d'origine converties en ESL ou ESM refusées, avec un message en jeu | Une conversion en ESL renumérote les coffres, certains FormID dépassant `0xFFF`. En ESM, le moteur ne garde en mémoire que les références marquées persistantes, ce que ces coffres ne sont pas. |
| SKSE et SkyUI obligatoires | Le choix des régions est au cœur de la demande. `GetName`, de SKSE, donne au menu les noms du jeu. |
| Version 0.1.0 d'abord | La 1.0.0 attend la validation en jeu par le mainteneur. |

L'ordre des way stones, leurs régions et leurs lieux sont dans les propriétés d'un script, donc figés dans les
sauvegardes à partir de la première version publiée.

## Alternatives écartées

- **Une seule quête pour les 16** : rien à déverrouiller région par région, et tout marqué d'un coup.
- **Une quête par châtellerie** : des quêtes d'une seule way stone, terminées au moment où elles se déverrouillent.
- **Rendre les coffres persistants par un override** : conflit avec tout patch du mod d'origine. À reprendre si le compte
  « Way stones reconnues » n'atteint pas 16 avec le fichier d'origine.

## Essais en jeu

2027-01-02, version 0.1.0, essayée par le mainteneur dans sa partie : « ça marche, il détecte bien les waystones qu'on a
déjà faits ». Il a demandé de passer en 1.0.0. Il n'a pas rapporté le compte de la ligne « Way stones reconnues », ni le
détail des autres points de la liste.

La liste à dérouler avant la 1.0.0 est dans [nexus/README.md](nexus/README.md). Les contrôles de
[verification.md](verification.md) portent sur les fichiers.
