# PPO contre les bots du projet

Les adversaires sont les scripts du projet Unity, pas les CPU Nintendo.
La course jouable contient Mario humain, Luigi PPO et six bots. La validation retire
Mario pour comparer uniquement le PPO aux six bots (sept concurrents).

## Contrat et aides

- PPO model-free : 31 observations, deux actions continues, une branche de dérapage.
- Le mode mixte ne crée pas RivalTrajectoryPlanner et ne corrige pas la pédale.
- Pas de recul ou de téléportation de secours automatiques pour le PPO dans ce mode.
- Les objets sont toujours gérés par des règles programmées ; ce n'est pas une politique d'objets apprise.
- Même bonus de départ pour tous : une seconde, vitesse de boost 110.
- Le kart PPO conserve la motorisation expert +35 % du checkpoint d'origine.
  Ce n'est donc pas une comparaison à motorisations identiques.
- Le 1V1 utilise le même PPO et les mêmes règles ; les anciennes aides exigent `--legacy-assists=1`.
- Frein/recul appris : sous -0,6, l'action d'accélération devient un frein ; au-dessus, la pédale est inchangée.

## Entraîner un candidat sans écraser le modèle actif

Installer l'environnement local avec Training/Setup.ps1 (PowerShell 7).
Compiler par Unity en ligne de commande :
-executeMethod MixedRaceTools.BuildCompetition -batchmode -quit

Depuis la racine du projet :
    ./.venv-mlagents/Scripts/python.exe Training/competition.py train --steps 100000

Le checkpoint de départ est Training/Models/kart-ppo-checkpoint.pt ; son profil est lu dans Assets/Resources/KartProfile.json.
Le script en conserve une copie identifiée par son SHA-256 dans results.
Les poids candidats sont exportés sous results/<run>/Kart.onnx et
results/<run>/Kart/checkpoint.pt ; Assets/Resources/Kart.onnx reste inchangé.

Quatre jeux en parallèle et réglages longs : `--num-envs 4 --config Training/config/kart_competition_long_ppo.yaml`.

Le profil kart_competition_ppo.yaml utilise un taux d'apprentissage de 0.00005.
Les épisodes durent trois tours, avec six bots et les objets.
Le profil utilise maintenant time_scale 1 et capture_frame_rate 60 pendant
l'apprentissage comme pendant la validation : les anciens bots dependent de la cadence.
La collision coute 4 points (`--collision-penalty`, le modele actif a ete affine avec 8), l'echec 20, le temps 0,5 point par seconde. Une immobilisation physique prolongee
(moins de deux unites de deplacement pendant plus d'une seconde) coute 2 points par seconde,
hors depart, etourdissement par objet, saut, vol et Bill Balle. Ce sont des recompenses
d'apprentissage, pas des corrections de commandes en course.
La progression validée, le temps, le gazon et les impacts alimentent la récompense.
Un bonus terminal de classement (0 à 100) est ajouté seulement après trois tours.
Il n'y a pas de récompense répétée pour doubler puis se laisser doubler.
La distance recompensee est plafonnee a la longueur du nombre de tours demande :
manquer la validation de la ligne puis faire un tour supplementaire ne rapporte
pas une distance bonus. La detection d'immobilisation reste basee sur la
progression physique non plafonnee.

## Comparer

Évaluer la référence puis le candidat sur les mêmes 20 graines, à time_scale=1 :
    ./.venv-mlagents/Scripts/python.exe Training/competition.py evaluate --episodes 20 --seed 42
    ./.venv-mlagents/Scripts/python.exe Training/competition.py evaluate --checkpoint results/<run-candidat>/Kart/checkpoint.pt --episodes 20 --seed 42

Conserver la même version du jeu, le même nombre de bots, les objets, la physique
et les réglages de conduite. Des graines identiques ne rendent pas la physique Unity parfaitement déterministe : il faut comparer des séries, pas exiger une copie bit à bit de chaque course.
Les anciens bots ont une direction dépendante de la
cadence : une évaluation accélérée n'est pas interchangeable avec le jeu normal.
Les essais d'entraînement stochastiques ne constituent pas une validation.

Mesures CSV : rang final (0 si non terminé), taille du peloton, temps, collisions,
temps sur gazon, temps quasi immobile, faible accélération, checkpoints.
Le fichier .sectors.csv détaille les secteurs. Une vitesse est exprimée dans
les unités internes du jeu, pas en km/h.
Le fichier .stops.csv releve au maximum une fois par seconde les arrets apres
le depart : commandes, etourdissement, position et obstacle frontal. Il permet
de distinguer une collision physique d'une decision de relacher l'accelerateur.

    ./.venv-mlagents/Scripts/python.exe Training/analyze_mixed.py Training/Results/mixed-<run>.csv

Les échecs restent dans le taux de réussite et le classement pénalisé.
Le temps moyen de fin concerne uniquement les courses terminées.
Une hausse du score d'entraînement ne suffit pas à promouvoir un modèle.
Préférer une hausse du taux de victoire/rang moyen sans dégrader le taux de fin ;
vérifier aussi les temps et les collisions. Ne pas sélectionner un modèle sur une seule course.

## Dans Unity

- Jouer : Mario Kart > IA > Jouer avec le PPO contre 6 bots difficiles.
- Mesurer le modèle ONNX intégré : Mario Kart > IA > Evaluer le PPO seul contre les bots - 20 courses.
- Les rapports Python utilisent le checkpoint explicitement demandé, sans changer l'ONNX du jeu.
- La commande d'évaluation Unity est opt-in et s'arrête après 20 essais.

## Modèle utilisé dans le jeu

Un seul modèle : Assets/Resources/Kart.onnx avec Assets/Resources/KartProfile.json
(`roadRoute`, `brake`, `decisionPeriod`), pour les six bots comme pour le 1V1.
Toujours mettre à jour les deux ensemble, puis Training/Models. Le lanceur Python
reprend ce profil pour le checkpoint actif ; un autre checkpoint demande ses options
explicites (`--road-route`, `--brake`, `--decision-period 5`).

# Profil et initialisation du candidat de regularite

Le profil `Assets/Resources/KartProfile.json` accompagne les poids : `roadRoute` choisit le repere observe et `decisionPeriod` la periode de decision (5 = 10 decisions/s avec un pas physique de 0,02 s). Le programme `competition.py` reprend ce profil pour le checkpoint actif ; les checkpoints alternatifs demandent leurs options explicites. Changer ce repere ou cette cadence est une variante du pilote a reevaluer.

L'experience `mixed-throttle-refine-16384` utilise une initialisation documentee par `warm_start_throttle.py` : ajout de 1 au biais de sortie de l'acceleration, sans changer les autres poids, puis nouvel apprentissage PPO. Avant clipping, cela represente au plus 1/6 de pedale supplementaire. Ce parametre reste appris, sans plancher d'acceleration impose pendant la course. Cette intervention manuelle fait partie de l'experience : un gain ne doit pas etre attribue uniquement aux mises a jour PPO. Elle n'ajoute aucun modele de dynamique, planificateur ou methode model-based.

