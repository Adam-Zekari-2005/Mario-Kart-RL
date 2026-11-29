# Correction locale de la sortie du booster

29 novembre 2026. Vidéo de référence : `Enregistrement de l'écran 2026-11-29 191925.mp4`.

## Modification retenue

Seul le contrôle `CanPerformTrick` de `RivalRaceTactics.cs` est modifié par rapport à la version du rapport 09. Dans le volume de la rampe associée à la plaque accélératrice près du moulin, la figure automatique attend désormais que le planificateur juge la sortie sûre. Une figure peut ajouter un turbo à l'atterrissage ; la refuser dans une sortie déjà dangereuse supprime cette accélération supplémentaire.

La règle exigeant le contact préalable avec la plaque reste active. Les figures sur les autres rampes, le modèle PPO, les vitesses maximales, les contrôles du joueur et les règles normales d'évitement du gazon sont conservés. Aucune exception permettant de traverser le gazon n'est active.

## Comparaison et validation

Le même binaire est utilisé pour la comparaison à 60 images/s : `--duel-safe-boost-trick=0` reproduit le comportement précédent, `1` active la correction. Les deux séries utilisent les graines 161042–161044, trois tours, les objets actifs, un départ humain automatique de cinq secondes et aucun repositionnement autorisé.

| Mesure | Référence, trois courses | Correction, trois courses |
|---|---:|---:|
| Courses terminées | 3/3 | 3/3 |
| Temps moyen | 88,42 s | 87,54 s |
| Total de collisions comptées | 2 | 0 |
| Total de contacts comptés avec les barrières | 2 | 0 |
| Temps moyen de gazon par course | 2,44 s | 0,85 s |
| Gazon dans la zone de sortie, par course | 2,00 s | 0,78 s |
| Activations de la plaque | 9/9 tours | 9/9 tours |

Trois courses supplémentaires en mode spectateur à 144 images/s, graines 191042–191044 : **3/3 terminées, zéro collision comptée, 9/9 activations et 87,13 secondes en moyenne**.

La correction totalise donc **6/6 courses terminées, zéro choc compté, 18/18 activations, aucun repositionnement, aucun recul et aucun dégât dû à ses propres bananes**. Le temps moyen est 87,34 secondes. Les compteurs d'impact ont la même définition que dans le rapport 09 ; ils ne comptent pas chaque frôlement.

**L'objectif de zéro gazon n'est pas atteint** : il reste en moyenne 0,92 seconde cumulée dans la zone de sortie sur une course de trois tours, soit environ 0,31 seconde par passage. La correction réduit ce contact et évite la barrière dans ces essais ; elle ne garantit pas une trajectoire parfaite dans toutes les parties. Une modification supplémentaire de ralentissement a été essayée puis retirée, car son bénéfice n'était pas régulier selon la cadence. Aucun réglage global plus agressif n'est conservé.

## Fichiers de vérification

- [Mesures individuelles et synthèse](boost-exit-data/).
- [Provenance du modèle et configuration actuelle](../Models/model-manifest.json).
- [Validation précédente de l'aide de trajectoire](09-anticipation-boosters.md).

Le binaire sans affichage est recompilé depuis les scripts retenus. Pour l'observation dans Unity : **Mario Kart > IA > Regarder Luigi (mode spectateur)**, après rechargement des scripts et redémarrage du mode Play.

Un essai supplémentaire du binaire final par défaut termine également les trois tours, en 88,87 secondes : zéro collision comptée, trois activations de la plaque, aucun repositionnement. Il est archivé séparément comme contrôle du binaire recompilé.
