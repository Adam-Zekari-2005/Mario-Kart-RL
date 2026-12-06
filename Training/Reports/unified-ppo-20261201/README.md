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

## Nouveau modele actif : penalite de choc 10 (2 decembre, build15)

Depuis G 160k (`chocs-g8b-300k/Kart-159755`), `kart_competition_long_ppo.yaml`, 300 000 decisions, quatre jeux paralleles : I (penalite 8, graine 16100) et J (penalite 10, graine 17100).

| Deterministe, selection 2000-2019 | Ancien actif | I 160k | I 300k | J 160k | J 300k |
|---|---:|---:|---:|---:|---:|
| Victoires | 6 | 8 | 11 | 7 | 12 |
| Podiums | 9 | 15 | 14 | 14 | 15 |
| Terminees sur 20 | 19 | 18 | 19 | 18 | 19 |
| Rang moyen | 3,45 | 2,65 | 2,90 | 3,20 | 2,50 |
| Chocs par course | 11,3 | 10,4 | 11,1 | 11,4 | 11,9 |

Validation 2100-2139 (40 courses) : ancien actif 10 victoires, 25 podiums, 37 terminees, rang 3,23, 11,1 chocs ; I 300k 15, 27, 39, 2,83, 11,2 ; **J 300k (`chocs-j10-300k/Kart-300163`) 24, 33, 39, 2,23, 11,9 chocs**. Installe. Les chocs ne baissent toujours pas.

Integration, ONNX installe dans build15 : bots, graines 2200-2219 : 11 victoires, 16 podiums, 19/20 terminees (graine 2211 bloquee jusqu'a la limite de 300 s, 29 chocs), 13,3 chocs. 1V1 : 20/20 terminees, aucune remise sur piste (2250-2259 humain immobile, 2270-2279 humain qui demarre), 71 a 87 s. `KartModelValidation` : PASS.

Ancien modele archive : `Training/Models/previous-active-chocs-g8b-160k*` (ONNX d5e0ed0d...). Total d'apprentissage du modele actif : environ 883 000 decisions (courbes enregistrees a partir de 189 334).

## Essai suivant, non retenu : encore 300 000 decisions (2 decembre soir, build15)

Depuis J 300k : K (penalite 10, graine 18100) et L (penalite 12, graine 19100). Selection 2300-2319 : actif 11 victoires, 17 podiums, 19 terminees, rang 2,10, 10,6 chocs ; K 160k 9, 15, 18, 2,75 ; K 300k 10, 17, 18, 2,20 ; L 160k 10, 13, 19, 2,70 ; L 300k 11, 15, 18, 2,50. Aucun candidat ne depasse l'actif : pas de validation, modele inchange.

## Essai suivant, non retenu malgre les bots : bonus de classement (3 decembre, build16)

Option `--rank-bonus` (env `RANK_BONUS`) : bonus de fin pour la 1re place, la derniere vaut 0 (100 par defaut). Depuis J 300k, penalite de choc 10 : M (bonus 250, graine 20100) et N (500, graine 21100). Selection 2400-2419 : actif 7 victoires, 16 podiums, 19 terminees, rang 2,55 ; M 300k 10, 14, 18, 2,75 ; N 300k 14, 15, 17, 2,75. Validation 2500-2539 : actif 17, 31, 39, 2,55, 82,6 s ; **N 300k 29, 34, 37, 2,00, 79,5 s**.

Integration build16 de N 300k : bots 2600-2619 14 victoires, 18 podiums, 19/20 ; mais **1V1 humain qui demarre (2670-2679) : 5/10 seulement, 5 blocages** (humain immobile 10/10). Avec J 300k sur le meme build16 : 1V1 10/10 et 10/10, bots 10 victoires, 18/20. Le blocage vient donc du modele N, pas du code. N n'est pas installe ; il est garde dans `Training/Models/candidate-rang-n500-300k*`. Regle ajoutee : un candidat doit aussi passer le 1V1 avant d'etre installe.

## Changements de jeu (3 decembre, build16)

- Moo Moo Meadows depuis le menu normal du jeu = 1V1 contre le PPO (`--race-opponents`, 1 par defaut, 7 pour la grille complete).
- En 1V1 joue (pas contre les bots, ni en apprentissage ou mesure), l'humain recoit le meme moteur que le PPO (x1,35 : vitesse 121,5, boost 148,5). Le boost de depart reste 110 pour tous. `FairStartCheck.Run/RunDuel` : PASS.
- Nouvelles options d'apprentissage : `--time-penalty` (0,5/s par defaut) et `--stationary-penalty` (2/s par defaut).

## 3 decembre : vite-p 300k installe, mode difficile en 1V1

Depuis J 300k, deux entrainements de 300 000 pas avec `--collision-penalty 10 --stationary-penalty 8 --time-penalty 1.0` (vite-p : bonus de classement 100, graine 22100 ; vite-q : 250, graine 23100).

| Mesure | J 300k (ancien actif) | vite-p 300k (installe) |
|---|---|---|
| Selection 2700-2719 (20 courses) | 9 V, 15 terminees, rang 3,70 | 10 V, 19 terminees, rang 2,65 |
| Validation 2800-2839 (40 courses) | 15 V, 29 podiums, 35 terminees, rang 3,10 | 19 V, 29 podiums, 39 terminees, rang 2,55 |
| Build17, bots 2900-2919 | 7 V, 20 terminees, rang 3,35 | 11 V, 19 terminees, rang 2,65 |
| Build17, 1V1 2950-2979 (idle + launch) | 18/20 terminees | 19/20 terminees |
| Arrets enregistres (validation) | 303 | 247 |

Aucun des deux ne fait 10/10 en 1V1 sur ces graines : la regle d'installation compare donc maintenant le candidat a l'actif sur les memes graines. La vitesse moyenne reste proche (environ 80 a 86) : cet entrainement n'a pas rendu le PPO nettement plus rapide.

Mode difficile du 1V1 joue : l'humain a un moteur x1,15, le PPO x1,35 (`--human-motor=1.35` pour des moteurs egaux). C'est un avantage de moteur donne a Luigi, pas une competence apprise.

## 4 decembre : entrainement chrono, chrono-a 1000k installe

Nouvelle option `--chrono-share p` : une part p des courses d'apprentissage se fait sans les six bots, le PPO seul contre le temps. Deux entrainements de 1,5 million de pas depuis vite-p 300k, `--time-penalty 2.0 --collision-penalty 10 --stationary-penalty 8` : chrono-a (p = 0,5, graine 31100) et chrono-b (p = 0,75, graine 32100). Pendant l'apprentissage, une course seule passe d'environ 81,6 s a 74,8 s (chrono-b).

| Mesure | vite-p 300k (ancien actif) | chrono-a 1000k (installe) |
|---|---|---|
| Selection 3000-3019 | 6 V, 18 terminees, 84,0 s | 16 V, 20 terminees, 78,3 s |
| Validation 3100-3139 (40) | 18 V, 39 terminees, 83,1 s | 31 V, 37 terminees, 80,6 s |
| Build19, bots 3200-3219 | 13 V, 20 terminees, 82,3 s | 14 V, 19 terminees, 78,1 s |
| Build19, 1V1 3250-3279 | 20/20, launch 79,8 s, vitesse 85,2 | 20/20, launch 74,1 s, vitesse 91,6 |

Le PPO est nettement plus rapide (environ 5 s par course) et gagne plus souvent ; en contrepartie il se bloque un peu plus souvent contre les bots (3 abandons sur 40 en validation contre 1). chrono-a 1500k etait encore un peu plus rapide mais se bloquait davantage (2 blocages sur 20 au build19).

## 6 decembre : glide-b (5 millions de pas), le PPO prend la pente bleue

Nouvelle option d'apprentissage `--glide-bonus b` : recompense quand Luigi atteint la zone de vol de la pente bleue. Le reste de la recompense ne change pas (progression, tours, classement, penalite de temps 2/s, choc 10, arret 8/s, herbe) et la moitie des courses se fait sans les bots. Deux entrainements de 5 millions de pas depuis chrono-a 1000k : glide-a (bonus 30, graine 34100) et glide-b (bonus 60, graine 35100). Un redemarrage de Windows les a arretes a 2,25 M ; ils ont repris depuis leur sauvegarde (`glide-*-5m-r2`, graines 34200 / 35200). Installe : glide-b a 3,5 M pas (2,25 M + 1,25 M).

| Mesure | chrono-a 1000k (ancien actif) | glide-b 3,5 M (installe) |
|---|---|---|
| Selection 3300-3319 | 14 V, 20 terminees, 81,5 s, 11,9 chocs | 20 V, 20 terminees, 73,8 s, 5,0 chocs |
| Validation 3400-3439 (40) | 27 V, 36 terminees, 85,4 s, 11,1 chocs | 37 V, 39 terminees, 73,5 s, 5,3 chocs |
| Build21, bots 3500-3519 | 13 V, 16 terminees, 78,5 s | 18 V, 19 terminees, 75,0 s, 6,0 chocs |
| Build21, 1V1 idle 3550-3559 | 10/10, 75,1 s, 6,1 chocs | 10/10, 74,6 s, 3,8 chocs |
| Build21, 1V1 launch 3570-3579 | 10/10, 75,9 s, 6,7 chocs | 10/10, 72,2 s, 4,2 chocs |
| Vols sur la pente bleue | 21 / 120 tours (validation), 8 / 60 (1V1) | 114 / 120, 60 / 60 |

glide-b 5 M etait aussi tres bon (validation 40/40 terminees, 4,9 chocs) mais s'est bloque une fois en 1V1 launch (graine 3575) : non installe, build gardee dans `Builds/Competition-build21-b5000`. Les vaches restent un point faible : le PPO ne voit que des distances, pas leur mouvement.

### Correction des bananes (build22, meme modele)

Adam voyait Luigi « se prendre une banane tout seul ». Mesure : il roulait sur sa propre banane 1,4 fois par course en 1V1. Cause : le script d'objets (pas le PPO) lachait toute banane au dernier tour, et Luigi la reprenait moins de 3 s plus tard. Regle supprimee dans `RivalRaceTactics.CanUseAutomaticItem` : la banane reste derriere lui (protection contre les carapaces) et n'est lachee que sur un poursuivant proche. Journal ajoute : `BANANA DROP` et `OWN BANANA HIT`.

| 1V1, graines 3550-3579 | build21 | build22 |
|---|---|---|
| Courses finies | 20/20 | 20/20 |
| Propres bananes reprises | 28 | 0 |
| Temps idle / launch | 74,6 / 72,2 s | 70,5 / 69,0 s |
| Bots 3500-3519 | 18 V, 19 finies | 17 V, 20 finies |
