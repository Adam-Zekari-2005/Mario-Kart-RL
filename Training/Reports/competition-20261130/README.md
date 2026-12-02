# Validation competition du 30 novembre 2026

PPO model-free affine pendant 8 319 decisions depuis le checkpoint historique. Architecture conservee : 31 observations, deux couches de 128 neurones. Entrainement contre six bots du projet Unity, pas des bots Nintendo.

## Protocole

20 courses par modele, graines 42 a 61, trois tours de Moo Moo Meadows, sans joueur humain. Actions deterministes, time scale 1, capture 60 Hz. Meme version de simulation pour les deux series. La physique Unity n'est pas parfaitement deterministe.

Boost de depart commun : 1 seconde, vitesse cible 110. Objets scripts actifs, moteur expert PPO +35 % conserve : les moteurs ne sont donc pas identiques. Aucun superviseur predictif de trajectoire, correction automatique d'acceleration, marche arriere de secours ou teleportation de secours pour le PPO dans ce mode.

| Mesure | Reference | Candidat |
| --- | ---: | ---: |
| Courses terminees | 18/20 | 20/20 |
| Victoires | 0/20 | 0/20 |
| Rang moyen, courses terminees | 6,39 | 5,95 |
| Rang moyen, abandon compte 8e | 6,55 | 5,95 |
| Temps moyen, courses terminees | 101,74 s | 95,65 s |
| Collisions par course | 8,30 | 9,40 |
| Temps sur gazon par course | 5,47 s | 5,00 s |
| Temps quasi immobile par course | 2,76 s | 1,40 s |

Le candidat termine davantage de courses et ameliore le temps et le classement sur cette serie. Les collisions augmentent et aucune victoire n'est observee. Ce resultat preliminaire ne demontre ni une superiorite statistique ni l'objectif de battre les bots. Il faut poursuivre l'apprentissage et refaire une validation independante, notamment sur d'autres graines.

Les CSV `reference.csv` et `candidate.csv` conservent les echecs. Les fichiers `.sectors.csv` donnent les mesures par secteur ; les `.summary.json` donnent les agregats. Les temps moyens excluent les abandons, contrairement au taux de fin et au classement penalise.

Le candidat est integre uniquement dans `Assets/Resources/KartCompetition.onnx`. Le modele historique `Kart.onnx` est conserve. Provenance et empreintes : `Training/Models/competition-model-manifest.json`. Import et inference CPU Unity : `Training/Reports/competition-model-validation.json`.

Voir `Training/COMPETITION.md` pour reproduire l'entrainement et l'evaluation. L'amelioration mesuree concerne la conduite ; l'utilisation des objets reste programmee, pas apprise par PPO.

Verification finale de l'ONNX dans l'editeur Unity : une course terminee, rang 1/7, 89,808 s (onnx-smoke.csv). Ce test d'integration isole ne remplace pas les 20 courses comparatives et ne prouve pas une superiorite ; l'editeur et le standalone peuvent donner des trajectoires differentes avec ces bots sensibles a la cadence.
