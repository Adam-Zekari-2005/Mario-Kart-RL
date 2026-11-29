# Vitesse du rival — 28 novembre 2026

Historique de l'amélioration de la pédale à vitesse égale. Le [mode expert ajouté ensuite](06-mode-expert.md) conserve cette aide et augmente désormais la vitesse du rival de 35 %.

## Ce qui change

Dans `Player`, la pédale analogique fixe une vitesse cible (`max_speed * Throttle`). Le rival roulait donc souvent sous sa vitesse disponible. L'ancienne aide se limitait à une pédale de 0,85 sur une ligne droite presque parfaitement alignée, sans drift et uniquement si PPO demandait déjà au moins 0,3.

`RivalRaceTactics` autorise maintenant une pédale complète sur un couloir dégagé : direction de route à moins d'environ 18 degrés du kart, sol routier vérifié à 18 et 30 unités devant, au centre et sur les deux côtés, et aucun obstacle vertical détecté à 35 unités sur trois rayons. Cette aide peut aussi maintenir l'accélération pendant un drift bien aligné. Elle ne s'applique pas dans le gazon, en vol, après un choc ou lorsque les vérifications échouent ; PPO garde alors sa pédale.

La vitesse maximale, la puissance des boosts et la physique du joueur humain restent inchangées. Le modèle ONNX n'est pas réentraîné : il s'agit d'une amélioration explicite de l'aide d'accélération autour de PPO, qui continue à choisir la direction et le drift. Aucun gain de niveau face à toutes les stratégies humaines n'est garanti.

## Mesures

La vraie scène Moo Moo Meadows sert au test : trois tours et 63 checkpoints, sans secours, avec un humain qui accélère pendant cinq secondes puis roule librement. Chaque série utilise des sorties CSV séparées. Les secondes indiquées sont celles du jeu ; les vitesses du compteur sont des unités Unity par seconde, pas des km/h.

Les séries initiales à 60 images/s, graines 81042–81044, donnent :

| Réglage | Courses terminées | Temps moyen sur trois tours | Gazon moyen |
|---|---:|---:|---:|
| Ancienne aide, pédale 0,85 | 3/3 | 131,09 s | 8,61 s |
| Ancienne zone d'aide, pédale 1 | 3/3 | 122,22 s | 8,34 s |
| Nouvelle aide et pédale 1 | 3/3 | 112,11 s | 9,33 s |

Le nouveau réglage réduit le temps d'environ 14,5 % sur cette comparaison, soit environ 19 secondes sur trois tours. Des passages sur le gazon persistent, en particulier dans les derniers virages ; gagner du temps ne signifie pas une conduite parfaite.

Validation du nouveau réglage : **9 courses terminées sur 9, aucun secours, aucune exception dans les journaux**. À 30 images/s (graines 82042–82044), le temps moyen est 112,71 secondes ; à 144 images/s (83042–83044), il est 113,96 secondes. À 60 images/s, les chocs passent de 3,00 à 2,67 en moyenne ; le gazon passe de 8,61 à 9,33 secondes. La vitesse longitudinale moyenne mesurée du nouveau réglage à 60 images/s est 59,95 unités/s.

Une contre-vérification de l'ancienne aide dans le même exécutable instrumenté (`--duel-pace=0`, mêmes trois graines) termine 3/3 courses, en 130,85 secondes en moyenne. Sa vitesse moyenne est 50,81 unités/s et sa pédale moyenne 0,62, contre respectivement 59,95 et 0,75 pour la nouvelle aide. Les petits écarts entre répétitions restent possibles avec la physique et les objets de course.

Le banc de mesure enregistre désormais la vitesse moyenne, la pédale moyenne, le temps de boost et la vitesse moyenne sur route. `--duel-pace=0` permet de retrouver l'ancienne aide pour les comparaisons ; le nouveau réglage est actif par défaut. `--duel-cruise=...` conserve son rôle de réglage de pédale.

Les données brutes sont conservées dans [speed-data](speed-data/). Le rapport précédent sur les objets décrit une ancienne version de l'aide d'accélération.
