# Modele PPO unique : six bots et 1V1 (1er decembre 2026)

PPO model-free, 31 observations, sans superviseur de trajectoire ni secours. Le kart garde son moteur +35 % et les objets restent scriptes. Les bots sont ceux du projet Unity, pas ceux de Nintendo.

## Apprentissage

Depart : `mixed-throttle-refine-16384` (candidat precedent, dont l'initialisation manuelle +1 du biais de pedale est documentee dans le rapport de regularite). Deux apprentissages de 160 000 decisions, quatre jeux paralleles, reglages `kart_competition_long_ppo.yaml` : `long-forward-160k` (sans frein) et `long-brake-160k` (frein/recul appris). Deux erreurs rares du jeu sont apparues pendant ces apprentissages, puis ont ete corrigees avant toute mesure : banane modele detruite en course, collision lue apres destruction de l'objet. L'apprentissage lui-meme a donc eu lieu avec ces erreurs (build7).

## Selection (graines 700-719, 20 courses par modele, build8)

| | Candidat precedent | Sans frein 160k | Frein 120k | Frein 160k |
|---|---:|---:|---:|---:|
| Victoires | 6 | 4 | 5 | 8 |
| Terminees | 18 | 19 | 19 | 19 |
| Podiums | 11 | 8 | 16 | 12 |
| Rang moyen (abandon = 8) | 3,85 | 3,85 | 2,80 | 3,00 |

Le PC s'est mis en veille quelques minutes pendant ces series ; les quatre processus ont repris seuls et le temps de course est simule. Aucune exception dans les logs.

## Validation (graines neuves 800-839, 40 courses par modele, build8)

| | Candidat precedent | Modele actif (frein 160k) |
|---|---:|---:|
| Victoires | 10 | 14 |
| Terminees | 38 | 39 |
| Podiums | 20 | 27 |
| Rang moyen (abandon = 8) | 3,55 | 3,08 |
| Temps moyen des courses terminees | 86,6 s | 84,7 s |
| Chocs par course | 10,3 | 9,7 |
| Temps presque immobile par course | 1,22 s | 1,21 s |

Les resultats vont dans le meme sens, mais l'ecart de victoires (14 contre 10 sur 40) n'est pas une preuve statistique forte. Sur les graines 800-819 le rang moyen du modele actif est moins bon (3,75 contre 3,15). Des graines communes ne signifient pas une physique identique. Le modele peut encore heurter des obstacles, rester bloque (graine 819) ou finir 7e.

Donnees : CSV de ce dossier et `comparison.json`, regenerables avec `Training/archive_unified.py`.

## Integration de l'ONNX installe (build9, profil du jeu, aucune option forcee)

- Six bots, 20 courses, graines 900-919 : 5 victoires, 13 podiums, 19 terminees, rang moyen 3,30, temps moyen 86,8 s, 10,4 chocs. Une course (graine 912) reste bloquee 242 s jusqu'a la limite de 300 s : aucun secours n'est actif en jeu.
- 1V1, graines 950-959, humain arrete : 10/10 courses de trois tours terminees, 0 remise sur piste, 74,0 a 89,2 s.
- 1V1, graines 970-979, humain qui accelere au depart : 10/10 terminees, 0 remise sur piste, 78,2 a 98,6 s.

Ces essais de 1V1 verifient la conduite et le profil, pas une victoire contre un humain qui joue vraiment. Aucune exception dans les trois logs.

Tests Unity : `KartModelValidation.Run` (ONNX + profil), `FairStartCheck.Run` (six bots) et `FairStartCheck.RunDuel` (1V1) verifient modele unique, boost egal, banane protegee, absence de superviseur ; `OriginalBotsCheck.RunRedShellRegression` / `RunRewardRegression` ; `BlueShellPathCheck` : PASS. La correction de collision de `ComputerDriver` n'a pas de test dedie. Les anciens tests de duel assistes forcent `LEGACY_ASSISTS=1` et n'ont pas ete rejoues.

## Essai suivant, non retenu : mises en situation de blocage (2 decembre, build11)

`StuckPractice` (opt-in `--stuck-practice`, apprentissage et mesure seulement) place le kart face a un obstacle sans choisir d'action. Deux suites de 200 000 decisions depuis le modele actif : A (`brakeStart` -0,6) et B (-0,3).

| Deterministe | Modele actif | A 200k | A 160k | B 200k | B 160k |
|---|---:|---:|---:|---:|---:|
| Victoires, graines 1100-1119 | 10 | 7 | 5 | 4 | 2 |
| Courses terminees sur 20 | 20 | 18 | 19 | 18 | 20 |
| Rang moyen (abandon = 8) | 2,50 | 3,15 | 3,05 | 3,85 | 4,25 |
| Degagements, graines 1200-1219 | 27/36 | 25/33 | 21/35 | 27/37 | 16/29 |

Aucun candidat n'ameliore le degagement ni les victoires : rien n'est installe. La mesure de degagement est bruitee (le meme modele actif : 15/31 sur les graines 1000-1019). Une degagement est compte quand le kart s'eloigne de 15 unites en 10 s.

La premiere correction de `ComputerDriver.OnCollisionEnter` etait incomplete (l'exception s'est reproduite dans l'apprentissage B, build10) : garde ajoutee avant le test `Trolley`, build11. Aucune exception dans les dix series de mesure, mais pas de test dedie.

Correction d'une affirmation anterieure : en mode pur, `CanPerformTrick` bloque encore le derapage sur la rampe a booster tant que la plaque n'est pas touchee (regle conservee a la demande d'Adam, presente aussi a l'apprentissage).

## Essai suivant, non retenu : PPO plus prudent (2 decembre, build12)

Deux suites de 300 000 decisions depuis le modele actif, sans mise en situation : C (`kart_competition_slow_ppo.yaml`, LR 3e-5, clip 0,1, graine 10000) et D (`kart_competition_moderate_ppo.yaml`, LR 5e-5, clip 0,15, graine 11000).

| Deterministe | Modele actif | C 300k | C 160k | D 300k | D 160k |
|---|---:|---:|---:|---:|---:|
| Victoires, selection 1300-1319 | 10 | 2 | 8 | 10 | 10 |
| Podiums | 14 | 7 | 14 | 17 | 12 |
| Terminees sur 20 | 18 | 20 | 20 | 18 | 18 |
| Rang moyen (abandon = 8) | 2,75 | 4,20 | 2,95 | 2,30 | 3,15 |

Validation 1400-1439 (40 courses) : actif 15 victoires, 26 podiums, 38 terminees, rang 2,98, 9,6 chocs ; D 300k 16, 28, 39, 2,90, 11,1 chocs. L'ecart (une victoire sur 40) est dans le bruit et D a plus de chocs : rien n'est installe. Checkpoints gardes dans `results/slow-c-300k` et `results/moderate-d-300k`.

Correction : la meme exception de collision detruite existait dans `Player.OnCollisionEnter` (vue dans l'apprentissage C) ; gardes ajoutees, build12.

## Essai suivant, non retenu : meme recette, 300 000 decisions de plus (2 decembre, build12)

E (graine 12000) et F (graine 13000) : `kart_competition_long_ppo.yaml`, depuis le modele actif, aucune exception dans les journaux.

| Deterministe, selection 1500-1519 | Actif | E 300k | E 160k | F 300k | F 160k |
|---|---:|---:|---:|---:|---:|
| Victoires | 6 | 7 | 5 | 4 | 3 |
| Podiums | 11 | 14 | 8 | 12 | 9 |
| Terminees sur 20 | 19 | 20 | 19 | 20 | 20 |
| Rang moyen | 3,30 | 2,75 | 3,70 | 3,35 | 3,85 |

Validation 1600-1639 (40 courses) : actif 18 victoires, 27 podiums, 39 terminees, rang 2,75, 9,5 chocs ; E 300k 17, 26, 40, 2,60, 12,0 chocs. Pas plus de victoires et plus de chocs : rien n'est installe. Trois series d'essais (C/D, E/F) plafonnent au niveau du modele actif.

## Nouveau modele actif : penalite de choc (2 decembre, build14)

Option d'apprentissage `--collision-penalty` (env `COLLISION_PENALTY`, 4 par defaut, seulement dans la course d'apprentissage contre les bots). Depuis le modele actif, `kart_competition_long_ppo.yaml`, 300 000 decisions : G (penalite 8, graine 14100) et H (12, graine 15100). Un premier lancement (`chocs-g8/h12-300k`) a ete coupe vers 55 000 decisions a la fermeture de l'app et n'est pas utilise.

| Deterministe, selection 1700-1719 | Ancien actif | G 300k | G 160k | H 300k | H 160k |
|---|---:|---:|---:|---:|---:|
| Victoires | 7 | 8 | 9 | 3 | 4 |
| Podiums | 14 | 15 | 16 | 12 | 9 |
| Terminees sur 20 | 20 | 18 | 20 | 19 | 20 |
| Rang moyen | 3,10 | 2,70 | 2,40 | 3,50 | 3,65 |
| Chocs par course | 10,4 | 10,6 | 11,6 | 8,8 | 9,8 |

Validation 1800-1839 (40 courses) : ancien actif 11 victoires, 22 podiums, 39 terminees, rang 3,40, 10,5 chocs ; **G 160k (`chocs-g8b-300k/Kart-159755`) 17, 27, 39, 2,70, 10,8 chocs**. Installe. La penalite plus forte n'a pas reduit les chocs mesures ; le gain porte sur les victoires. H reduit les chocs mais gagne beaucoup moins.

Integration, ONNX installe dans build14 : bots, graines 1900-1919 : 9 victoires, 15 podiums, 20/20 terminees, 10,7 chocs. 1V1 : 20/20 terminees, aucune remise sur piste (1950-1959 humain immobile, 1970-1979 humain qui demarre), 73 a 89 s. `KartModelValidation`, `FairStartCheck.Run/RunDuel`, `RunRewardRegression` : PASS.

Ancien modele archive : `Training/Models/previous-active-long-brake-160k*` (ONNX 638f6a25...). Total d'apprentissage du modele actif : environ 583 000 decisions (courbes enregistrees a partir de 189 334).
