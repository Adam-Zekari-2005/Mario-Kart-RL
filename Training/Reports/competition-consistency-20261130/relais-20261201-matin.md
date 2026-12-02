# Reprise du projet Mario Kart RL — 1er decembre 2026

## Consigne finale d’Adam — prioritaire sur les anciennes consignes de conservation

Adam veut **un seul modele PPO actif** : notre meilleur modele valide, utilise aussi bien pour affronter les six bots que pour jouer humain contre PPO en 1V1. Les deux modeles actuels sont une situation transitoire de comparaison, pas le produit final souhaite.

Apres validation du candidat, s’il est retenu, unifier le chargement du modele et son profil d’observation/actions dans les deux modes. Le duel doit utiliser le meme PPO valide, pas continuer a charger l’ancien modele du collegue ni ajouter silencieusement les anciennes aides de trajectoire. Tester les deux modes. Mettre a jour les menus, les outils d’entrainement/evaluation et la documentation pour ne plus entretenir deux modeles actifs divergents. L’ancien modele peut etre archive comme sauvegarde technique ; il ne doit plus etre utilise par le jeu. Ne pas supprimer arbitrairement les sauvegardes. Adam autorise ce remplacement une fois le nouveau modele valide ; ne pas lui redemander une confirmation de principe.

Les mentions ci-dessous demandant de conserver le modele historique intact decrivent l’etat et les consignes anterieures ; elles ne doivent pas empecher cette unification demandee ensuite. Aucun remplacement n’a encore ete effectue au moment de cette clarification.


Ce fichier est un passage de relais demande par Adam. Il decrit le travail reellement fait et ses limites. Lire l'etat courant des fichiers et des processus avant de reprendre : les evaluations ci-dessous etaient encore en cours a la redaction. Ne pas annoncer qu'un modele a ete remplace sans verifier les empreintes.

## Projet et attentes

- Projet Unity d'une equipe de trois a l'ENSISA. Adam s'occupe de l'integration du jeu et de l'agent ; son collegue travaille aussi sur le PPO, l'entrainement et les evaluations.
- Racine Git : `C:/Users/pulok/OneDrive/Desktop/projet Mario kart/Mario Kart Unity6`.
- Branche courante : `adam`. Beaucoup de modifications locales et de nouveaux fichiers, notamment tout le mode course mixte. Ne pas les effacer ni faire un reset. Pas de commit/push demande pour cette reprise.
- Unity `6000.6.4f1` : `C:/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Unity.exe`.
- PowerShell ; Python local : `./.venv-mlagents/Scripts/python.exe`.
- Adam a enregistre puis ferme Unity pour autoriser les tests. Les processus autonomes d'evaluation peuvent encore tourner.
- Repondre en francais, simplement et brievement. Faire le travail, pas seulement donner une marche a suivre.
- Contrainte absolue du projet : **PPO model-free, pas de model-based**. Adam a explicitement confirme cette contrainte apres une faute de frappe.
- Ne pas presenter les bots comme les bots officiels Nintendo : ce sont `ComputerDriver` et `OpponentItemManager`, repris du projet Unity d'origine.
- Circuit travaille actuellement : **MooMooMeadows**. Course jouable : Mario humain + Luigi PPO + six bots distincts, difficiles. Evaluation automatique : Luigi + six bots, humain retire pour ne pas perturber les mesures.
- Objectif actif : Luigi termine parfois premier puis dernier et reste parfois immobile. Corriger les bugs, ameliorer le PPO, mesurer sa regularite et ses victoires. Ne pas promettre une IA invincible ou zero blocage.

## Les deux modeles principaux (important)

1. **Modele historique du collegue / duel**
   - Unity : `Assets/Resources/Kart.onnx`.
   - Copies/provenance : `Training/Models/kart-ppo.onnx`, `kart-ppo-checkpoint.pt`, `model-manifest.json`.
   - Source `expert-clean-v1`, etape 39814 ; 31 observations, MLP deux couches de 128, deux actions continues et une branche discrete de taille 2.
   - ONNX SHA256 : `e0a52a8ad05179f3e156ae7b2ae70f689f1567095150cf2aef237baa4401a786`.
   - Checkpoint SHA256 : `90aa906f28d4f26b39eba63303651d26d79ee86977d973f96cf86036664cf947`.
   - **Conserve intact.** Les anciens modes ajoutent des aides programmees autour du reseau ; ne pas pretendre que ces modes sont sans assistance.

2. **Modele de competition contre les six bots**
   - Unity : `Assets/Resources/KartCompetition.onnx`.
   - Copies/provenance : `Training/Models/competition-ppo.onnx`, `competition-ppo-checkpoint.pt`, `competition-model-manifest.json`.
   - Au passage de relais, toujours l'ancien candidat `mixed-candidate-20261130`, 8319 decisions supplementaires.
   - ONNX SHA256 : `48f5536d849d7984fb831f81f722941dc5b73c68e1ad01df9d03382cbbe00502`.
   - Checkpoint SHA256 : `190ec8f4a4786b85e0638e8b9c63a1441b1c719400e22fb8d8b57480e4964b04`.
   - **Le nouveau candidat n'est PAS encore deploye.** Changer Kart.onnx seul ne change pas la competition.

Il existe en plus des sauvegardes historiques dans `Training/Models` et de nombreux checkpoints experimentaux dans `results/`. Les fichiers ONNX et PT d'un meme modele ne sont pas deux IA differentes : ONNX sert a jouer dans Unity, PT sert a reprendre l'entrainement. Les copies dans Resources/Models ne constituent pas non plus de nouveaux modeles.

## Contrat du mode competition

- `MooMooRival.PurePolicy` correspond a `OriginalBotRace.Enabled`.
- Pas de `RivalTrajectoryPlanner`, pas de correction automatique de pedale, pas de recul/teleportation de secours dans ce mode.
- Les objets restent utilises par des scripts, pas par une politique d'objets apprise.
- Le kart PPO conserve le moteur expert +35 % du modele initial ; bots difficiles a 90. Ce n'est pas une comparaison a motorisations identiques, et les rapports le disent.
- Boost de depart commun a tous : 1 seconde, vitesse 110 (`FairRaceStart`).
- Navigation possible par le parcours des objets historique ou par le parcours routier deja present dans la scene (`AI PATHS`, enfant 0). Le parcours routier fournit des observations ; il n'impose pas de direction et ne simule pas le futur.
- Decisions toutes les 5 etapes physiques, soit environ 10 Hz. Un essai a 25 Hz n'a pas convaincu.
- Support ajoute pour `Assets/Resources/KartCompetitionProfile.json` : `{ "roadRoute": true, "decisionPeriod": 5 }`. **Ce fichier n'a pas encore ete cree** : il doit accompagner le nouveau modele seulement s'il est retenu.
- `Training/competition.py` lit le profil pour le checkpoint actif, mais les checkpoints alternatifs necessitent des options explicites. Toujours donner `--item-route` / `--road-route` et `--decision-period 5` dans les comparaisons.

## Bugs reproduits et corriges

1. `Assets/Scripts/Player.cs` : en Bill Balle, le choc gauche appelait OpponentItemManager sur le Player, qui n'en possede pas. Appel corrige sur `collision.gameObject`.
2. `Assets/Scripts/OpponentItemManager.cs` : un leader conservant une carapace rouge depuis plus de 10 s court-circuitait les raycasts puis lisait une cible vide. Le delai libere maintenant l'objet sans dereferencer un hit absent ; reconnaissance des karts Player/PPO. Test Unity `OriginalBotsCheck.RunRedShellRegression` PASS, log parent `Tools/red-shell-timeout-check.log`.
3. `Assets/Scripts/KartEpisode.cs` et `TrackProgress.cs` : la distance recompensee pouvait continuer au quatrieme tour si l'arrivee etait manquee. Competition plafonnee a trois circuits ; detection de progression physique non plafonnee pour ne pas penaliser a tort une course qui avance. Test `OriginalBotsCheck.RunRewardRegression` PASS, log `Tools/competition-reward-check.log`.
4. `Assets/Scripts/Items/BlueShell.cs` : un bot lance avec `currentWayPoint + 1`, qui peut valoir `childCount` au dernier noeud. `OnTriggerEnter` levait `Transform child out of bounds`. Ajout de `NormalizePathNode` avant le suivi et les triggers, gestion des parcours absents/vides et des changements vers un parcours plus court. Test `Assets/Editor/Training/BlueShellPathCheck.cs`, methode `Run`, PASS. `VerifyAndBuild` a aussi reconstruit le jeu. Log parent `Tools/competition-build6.log`, sortie 0.

Dernier executable de test : `Builds/Competition/KartCompetition.exe`, **build6**, inclut les quatre corrections. Il embarque encore l'ancien ONNX, mais Python remplace les actions pendant les evaluations de checkpoints. Pour valider le futur ONNX deploye, utiliser l'editeur apres import ou reconstruire.

## Diagnostic des arrets et entrainement

- Telemetrie dans `MixedRaceMetrics` : `.csv`, `.sectors.csv`, `.stops.csv`. Ce dernier capture commandes, position, etourdissement, Bill Balle, obstacle frontal quand vitesse < 2.
- Blocage reel reproduit devant `ff109__mm_Fence`, secteur 13, avec acceleration non nulle et direction -1, sans objet incapacitant. Aussi des contacts avec les vaches.
- Le kart tourne peu sous une vitesse de 3. L'espace d'actions actuel ne comprend pas de marche arriere apprise. Plus de pedale ne suffit pas a sortir d'une barriere.
- La nouvelle politique a encore reproduit un blocage : graine 575 de `mixed-clean572-candidate`, abandon vers 53,5 s, secteur 13, meme barriere, pedale environ 0,56. **Ne pas annoncer que tous les blocages sont corriges.**
- Recompenses competition actuelles : temps -0,5/s, collision -4, herbe -1/s, immobilisation persistante -2/s, echec -20, bonus terminal de classement 0..100. Detection d'immobilisation par deplacement reel (< 2 unites pendant > 1 s), hors depart/etourdissement/saut/vol/Bill Balle. Limites : sans progression 12 s, course 300 s, trois tours.
- Les modes historiques ne recoivent pas ces nouvelles recompenses de competition.
- PPO : LR 5e-5, buffer 1024, batch 128, gamma .999, horizon 256, reseau normalise 2x128. `time_scale=1`, capture 60 Hz. L'ancien entrainement utilisait 3 et les bots sont sensibles a la cadence de rendu.

### Candidat actuel, provenance exacte

Depuis l'ancien checkpoint competition :
1. `mixed-consistent-32768` : 32779 nouvelles decisions, graine 2000, repere des objets, premiere version des recompenses.
2. `mixed-road-refine-16384` : 16558 decisions, graine 3000, repere routier, recompenses corrigees. Checkpoint SHA256 `a8f3a5a17019f00e7820177a015150a847421467f08e004d7c5f694c533fd0e5`.
3. Initialisation manuelle avec `Training/warm_start_throttle.py` : **+1 au biais de moyenne de sortie de l'acceleration**, soit au plus +1/6 de pedale initiale avant clipping. Tous les autres poids de politique sont verifies identiques, direction preservee ; optimiseur reinitialise. Source non ecrasee. Ce n'est ni une correction d'action a l'execution, ni du model-based. **Ne pas attribuer tout le gain au seul apprentissage PPO : cette initialisation manuelle fait partie du protocole.**
4. Nouvel apprentissage `mixed-throttle-refine-16384`, graine 4000, 16409 decisions, 18/18 episodes d'apprentissage termines, repere routier, periode 5.

Nouveau candidat a evaluer/deployer eventuellement :
- `results/mixed-throttle-refine-16384/Kart.onnx`.
- `results/mixed-throttle-refine-16384/Kart/checkpoint.pt` (SHA commence par `3606414a93e8`).
- ONNX valide avec onnx.checker, SHA256 `7dbd57d3b34db05bef11781f91e985522a0aaf34698932566c9340dba4d01649`.
- Initialisation intermediaire uniquement : `results/mixed-throttle-init/Kart/checkpoint.pt`, SHA commence par `8eadbf7716b3`. **Ne pas deployer cette initialisation a la place du candidat entraine.**

## Evaluations et processus en cours : PRIORITE DE REPRISE

Deux evaluations ont ete lancees simultanement sur build6 et peuvent encore tourner. Ce ne sont plus des entrainements. Elles s'arretent automatiquement apres 20 courses.

```powershell
./.venv-mlagents/Scripts/python.exe Training/competition.py evaluate --checkpoint Training/Models/competition-ppo-checkpoint.pt --run-id mixed-clean572-reference --episodes 20 --seed 572 --base-port 5020 --item-route --decision-period 5
./.venv-mlagents/Scripts/python.exe Training/competition.py evaluate --checkpoint results/mixed-throttle-refine-16384/Kart/checkpoint.pt --run-id mixed-clean572-candidate --episodes 20 --seed 572 --base-port 5010 --road-route --decision-period 5
```

**Ne pas relancer ces commandes si les processus tournent encore, ni reutiliser un run-id existant.** Les sessions Codex etaient 85043 (reference) et 95341 (candidat), mais un autre outil doit inspecter les processus/fichiers, pas compter sur ces identifiants.

Fichiers a surveiller :
- `Training/Results/mixed-mixed-clean572-reference.csv` et `mixed-mixed-clean572-candidate.csv`.
- Logs `Training/Results/mixed-clean572-reference.log` / `mixed-clean572-candidate.log`.
- Logs Unity `results/mixed-clean572-reference/run_logs/Player-0.log` et equivalent candidat : chercher les exceptions.
- Chaque CSV doit contenir exactement 20 lignes de donnees, graines 572 a 591. Echecs compris dans les statistiques ; un abandon a finish_rank=0, pas une victoire.
- Dernier constat avant redaction : les deux series avaient 13 courses enregistrees (essais 0..12). La serie candidat avait deja des victoires et un abandon. **Chiffres partiels, lire le resultat final.**

Pour archiver les series completes sans deployer le modele :
```powershell
./.venv-mlagents/Scripts/python.exe ../Tools/archive_consistency_results.py
```
Ce script verifie 20 graines identiques, sept concurrents, politique pure, absence de certaines exceptions Unity, puis copie mesures et metadonnees dans `Training/Reports/competition-consistency-20261130/final-*` et cree `final-comparison.json`. Lire aussi les logs complets pour d'autres erreurs. Le script est dans le dossier parent Tools, hors racine du depot ; les rapports eux sont dans Git.

### Resultats anterieurs a ne pas melanger

- Phase 2, series propres graines 272..291 (`validated-*` du rapport) : reference 19/20 terminees, 0 victoire, rang moyen avec abandon=6,40 ; candidat phase2 19/20, 2 victoires, rang6,00. Temps94,78 contre94,38 s, collisions7,2 contre8,4. Pas un gain suffisant pour annoncer une IA forte.
- Petite selection de l'initialisation +1 sur 3 graines : 2e,1er,1er. Screening uniquement, pas preuve finale.
- Series `mixed-final-road-validation` / `mixed-final-reference-validation` arretees apres 9 courses a cause du bug de carapace rouge ; fichiers `aborted-*`, exclus.
- Series `mixed-final572-reference` (20) / `mixed-final572-candidate` (10) invalidees par le bug de carapace bleue ; fichiers `blue-shell-invalidated-*`, exclus. **Ne pas utiliser ces series comme validation finale.**
- Les tableaux generiques generes par run.py melangent toutes ces experiences : utiliser le rapport dedie et les run-id exacts.

## Etapes restantes apres les deux series

1. Verifier fin des deux processus, vingt lignes chacun et logs sans exception. Archiver les resultats avec le script ci-dessus.
2. Comparer victoires, taux de courses terminees, classement incluant abandons, temps des courses terminees, collisions et arrets. Ne pas masquer une perte de fiabilite derriere la vitesse. Les graines communes ne rendent pas la physique Unity deterministe bit a bit. Repere routier contre repere objets : comparaison des profils complets, pas des seuls poids.
3. Si le nouveau candidat est retenu, sauvegarder l'ancien modele competition, son PT et son manifeste sous des noms explicites, puis copier le nouvel ONNX vers `Assets/Resources/KartCompetition.onnx` ET `Training/Models/competition-ppo.onnx`, et le PT vers `Training/Models/competition-ppo-checkpoint.pt`.
4. Creer alors `Assets/Resources/KartCompetitionProfile.json` avec roadRoute=true et decisionPeriod=5. Laisser Unity generer le .meta. Sans ce profil, les nouvelles observations de course ne correspondent pas a celles du candidat !
5. Mettre a jour `Training/Models/competition-model-manifest.json`, `Training/Models/README.md` et le rapport de regularite avec les vrais chiffres, hashes, les trois phases d'entrainement, l'initialisation manuelle, les limites, le SHA de l'Assembly-CSharp.dll de build6. Le manifeste actuel decrit encore l'ancien modele ; c'est normal tant qu'il n'est pas remplace.
6. Valider l'ONNX reel dans Unity : batchmode + nographics + quit, `-executeMethod KartModelValidation.RunCompetition`. Rapport `Training/Reports/competition-model-validation.json`. Puis 1 a 3 courses d'integration de l'ONNX deploye via `MixedRaceTools.EvaluateBatch`, sans `-quit`, `--mixed-trials=3`, `--mixed-output=<chemin CSV absolu>`, log dans parent Tools. Verifier que le log annonce `Competition PPO navigation=authored road; policy-only driving` sans option forcee, donc profil bien lu.
7. Tests Python : `./.venv-mlagents/Scripts/python.exe Training/test_mixed_summary.py` (PASS). L'invocation `python -m unittest Training/test_mixed_summary.py` depuis la racine echoue a cause de l'import relatif ; utiliser le script direct. `git diff --check` et compilation Unity.
8. Ne pas modifier le modele historique du collegue. Verifier son SHA. Pas de push/commit sans nouvelle demande.
9. Mettre ce fichier de relais a jour apres toute promotion et donner un bilan honnete a Adam, avec comment lancer.

## Menus pour Adam

- Jouer : **Mario Kart > IA > Jouer avec le PPO contre 6 bots difficiles**.
- Mesurer sans humain : **Mario Kart > IA > Evaluer le PPO seul contre les bots - 20 courses**.
- Les modes historiques/duel restent distincts et peuvent utiliser des aides de conduite. Ne pas confondre leurs performances avec la competition.

## Fichiers importants et autres modifications locales

- `Assets/Scripts/AI/MooMooRival.cs` : chargement du modele competition, decisions, mode pure policy, recompenses de competition.
- `Assets/Scripts/AI/RivalRaceTactics.cs` : profil de parcours/periode, inventaire prive, objets scripts ; anciennes aides preservees hors competition.
- `Assets/Scripts/AI/OriginalBotRace.cs`, `FairRaceStart.cs`, `Assets/Scripts/ComputerDriver.cs` : roster six bots difficiles, depart equitable.
- `Assets/Scripts/Training/MixedRaceEvaluation.cs`, `MixedRaceMetrics.cs` : courses automatiques, suppression de l'humain, CSV.
- `Assets/Editor/Training/MixedRaceTools.cs`, `KartTrainingSetup.cs`, `KartModelValidation.cs`, `CompetitionRouteAudit.cs`, `BlueShellPathCheck.cs`.
- `Assets/Editor/OriginalBotsCheck.cs`, `FairStartCheck.cs` : tests Unity des configurations et corrections.
- `Training/competition.py`, `run.py`, `warm_start_throttle.py`, `analyze_mixed.py`, `test_mixed_summary.py`, `config/kart_competition_ppo.yaml`.
- `Training/COMPETITION.md` : protocole et limites ; `Training/Reports/competition-consistency-20261130/README.md` : investigation detaillee, essais et erreurs excludes.
- Ancien rapport de competition : `Training/Reports/competition-20261130`.
- `Assets/Settings/LWRP-HighQuality.asset` et `Assets/UniversalRenderPipelineGlobalSettings.asset` peuvent apparaitre modifies sans diff substantiel (fins de ligne). Ne pas restaurer des fichiers de l'utilisateur arbitrairement.

## Execution pratique

Les outils sandboxes peuvent ne pas voir les vrais processus Unity. Inspecter uniquement les processus du projet avec les permissions necessaires ; ne pas afficher toutes les lignes de commande du PC. Ne jamais tuer tous les Unity/python sans selection du run concerne.

Lancer Unity cache sur Windows :
```powershell
$p = Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Unity.exe' -ArgumentList '-batchmode -nographics -quit -projectPath "C:/Users/pulok/OneDrive/Desktop/projet Mario kart/Mario Kart Unity6" -executeMethod KartModelValidation.RunCompetition -logFile "C:/Users/pulok/OneDrive/Desktop/projet Mario kart/Tools/competition-onnx-validation.log"' -WindowStyle Hidden -Wait -PassThru
exit $p.ExitCode
```

Pas besoin de rechercher sur Internet pour lire ou corriger ce projet local. Toujours distinguer les resultats verifies, les essais de selection et les hypotheses. Le modele peut encore heurter une barriere ; aucun secours automatique n'a ete cache dans la competition.

## Instantane a la fin du relais

Horodatage UTC : 2026-12-01T09:32:33.294786+00:00

- reference : 13/20 courses enregistrees, 12 terminees, 0 victoires. Chiffres partiels.
- candidate : 13/20 courses enregistrees, 12 terminees, 4 victoires. Chiffres partiels.

Relais demande par Adam avant la fin des evaluations : les processus sont laisses tourner pour terminer leurs 20 courses, aucun nouveau modele deploye, aucun commit/push. Reprendre par les CSV et les logs, puis archiver et decider si le candidat doit etre installe.
