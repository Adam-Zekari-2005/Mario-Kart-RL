# Anticipation des obstacles et ciblage des boosters

Validation du 29 novembre 2026, Unity 6000.6.4f1, Moo Moo Meadows.

Cette série précède la [correction locale de la sortie du booster](10-sortie-booster.md), qui conserve le même modèle.

## Problème observé

L'enregistrement fourni montre notamment Luigi près de la barrière sous la flèche rouge vers 21 secondes de vidéo, puis sur le gazon près du moulin vers 30 secondes. Ces défauts reviennent à plusieurs tours. Les passages près des rampes n'assurent pas leur activation.

Le réseau possède neuf rayons d'obstacles de 40 unités et une direction de route, mais aucune observation dédiée identifiant un booster. À grande vitesse, ces informations et les anciennes corrections du seul accélérateur ne suffisent pas à garantir une trajectoire sûre.

## Comportement livré

Le modèle reste le checkpoint **39814 de `expert-clean-v1`**, à 31 observations. Son empreinte ONNX reste `e0a52a8ad05179f3e156ae7b2ae70f689f1567095150cf2aef237baa4401a786`. Il n'y a pas de nouvel entraînement dans cette correction.

Le pilote de course est désormais **hybride : PPO propose les commandes, une aide programmée peut les corriger**. Le superviseur intervient sur environ 58,5 % des décisions contrôlées dans les neuf courses finales. Les résultats ci-dessous ne doivent donc pas être attribués au modèle ONNX seul.

- `RivalTrajectoryPlanner.cs` simule des arcs de conduite sur 0,72 seconde, à dix contrôles par seconde. Il vérifie le sol avec une marge pour le kart, les collisions prévisibles et le déplacement récent des vaches, des autres karts et des carapaces. Il peut corriger la direction, interrompre un drift et ralentir.
- La vitesse est préparée avant les virages, en tenant compte de la rotation possible et du ralentissement réel du moteur. La vitesse maximale expert reste 121,5 unités/s, et le turbo 148,5 ; les vitesses du joueur humain sont conservées.
- `RivalBonusRoute.cs` recherche un chemin sur la route autour des îlots d'herbe. Les deux rampes accessibles deviennent des cibles explicites. Une cible reste sélectionnée jusqu'à son passage ou son dépassement clair, pour éviter de l'abandonner juste à côté.
- Sur la rampe bleue, la figure attend le contact avec la plaque accélératrice. Cela évite qu'un saut trop précoce fasse manquer la plaque. Les commandes de figure du modèle respectent aussi cette règle.
- Le moteur impose sa vitesse de turbo même lorsque l'accélérateur est relâché. Si la trajectoire devient dangereuse, le rival peut abandonner le turbo restant. Aucun gain de vitesse ou passage de checkpoint n'est accordé artificiellement.
- Le mode spectateur affiche l'intention courante : préparation du virage, évitement, correction ou approche d'une rampe.

La référence publique consultée est la [description du pilote de SuperTuxKart](https://github.com/supertuxkart/stk-code/blob/master/src/karts/controller/skidding_ai.hpp), notamment pour la prédiction des collisions et la conservation d'une cible. L'implémentation est propre à ce projet ; aucun pilote Nintendo « 150cc » n'est intégré.

## Comparaison sur les mêmes trois graines

Courses natives, 60 images/s, graines 161042–161044, trois tours, joueur humain accélérant cinq secondes puis relâchant, objets actifs et repositionnement désactivé.

| Mesure | État avant cette correction | Version livrée |
|---|---:|---:|
| Courses terminées | 3/3 | 3/3 |
| Temps moyen des trois tours | 90,61 s | 88,42 s |
| Chocs significatifs moyens par course | 3,67 | 0,67 |
| Contacts moyens avec les barrières | 2,67 | 0,67 |
| Temps moyen sur le gazon | 6,55 s | 2,44 s |
| Activations de la plaque bleue | 5/9 tours | 9/9 tours |
| Repositionnements / reculs | 0 / 0 | 0 / 0 |

La référence est l'état local précédent, documenté au rapport 08, avec le même modèle neuronal. Unity et les événements d'animation peuvent varier entre exécutions : ces petites séries mesurent une amélioration observée, pas une garantie pour toute course.

## Validation finale élargie

| Série | Cadence | Graines | Tours complets | Temps moyen | Total de chocs | Plaque bleue |
|---|---:|---|---:|---:|---:|---:|
| Duel, départ humain de cinq secondes | 60 | 161042–161044 | 3/3 courses | 88,42 s | 2 | 9/9 tours |
| Duel, départ humain de cinq secondes | 30 | 181042–181044 | 3/3 courses | 86,73 s | 0 | 9/9 tours |
| Spectateur, humain désactivé | 144 | 191042–191044 | 3/3 courses | 86,93 s | 0 | 9/9 tours |

Au total : **9/9 courses terminées, 87,36 secondes en moyenne, deux chocs comptés, 27/27 activations de la plaque bleue, 54 passages de rampe, aucun repositionnement, aucun recul et aucun dégât dû à ses propres bananes**. Le temps moyen sur le gazon reste 1,56 seconde par course. Les deux contacts restants sont des barrières près de la sortie de la zone bleue. Le plus long arrêt physique mesuré est 0,15 seconde.

Un choc compté correspond à une entrée en collision avec une normale principalement horizontale et une vitesse relative normale d'au moins deux unités/s ; les impacts sont espacés d'au moins 0,75 seconde dans le compteur. Cela ne compte pas chaque frôlement.

Les neuf courses utilisent `--duel-rescue=0`. Les reculs sont possibles mais comptés séparément ; aucun n'a été nécessaire. Les six courses en duel ne représentent pas toutes les interactions avec un humain qui joue activement. Mario Circuit n'est pas validé par cette série.

## Vérifications et reproduction

- [Données individuelles et synthèse JSON](trajectory-data/).
- [Contrôle Play Unity](trajectory-play-check.txt) : trois tours, deux chemins de bonus, activations physiques de la plaque bleue, humain isolé et absence d'erreur. Le test vérifie aussi que le vrai contrôleur bloque la figure avant le contact avec la plaque et la permet ensuite. Il ne constitue pas une validation visuelle par capture d'écran.
- [Provenance et configuration du modèle](../Models/model-manifest.json).

Compiler avec `KartTrainingSetup.BuildHeadless`, puis lancer le binaire sans affichage ni son :

```powershell
& './Builds/TrainingHeadless/KartTrainingHeadless.exe' -batchmode -nographics -noaudio --kart-track=duel --kart-mode=model --duel-test=1 --duel-trials=3 --duel-human=launch --duel-rescue=0 --kart-seed=161042 --duel-output=Training/Results/replay.csv -logFile Logs/replay.log
```

`--duel-fps=30` ou `144` change la cadence ; `--kart-spectator=1 --duel-human=idle` retire l'humain de la simulation. `--duel-trace=Training/Results/replay.trace.csv` enregistre les positions, les commandes et les corrections. Utiliser un nouveau nom de sortie pour chaque série : les CSV sont ajoutés au fichier existant.

Les variantes intermédiaires archivées servent à expliquer la sélection. Une version très rapide manquait presque toujours la plaque bleue ; une autre atteignait les bonus mais provoquait davantage de contacts après le turbo. L'approche avec une sortie forcée trop rigide a aussi été écartée. Seuls les fichiers **`trajectory-release-*`** désignent la livraison finale.

En session Python d'apprentissage ou d'évaluation, l'aide de trajectoire est désactivée pour mesurer et entraîner PPO. Livrer uniquement l'ONNX sans les scripts de course ne reproduit pas le comportement décrit ici.
