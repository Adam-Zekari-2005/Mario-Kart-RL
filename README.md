# Mario Kart RL

Projet Unity 6000.6.4f1 : un joueur humain affronte Luigi sur Moo Moo Meadows, en 1V1 ou avec six bots. Luigi est conduit par **un seul modele PPO model-free** (`Assets/Resources/Kart.onnx` + `KartProfile.json`), le meme dans les deux modes, sans aide de trajectoire.

Pour observer sans conduire : arreter le mode Play, puis **Mario Kart > IA > Regarder Luigi (mode spectateur)**. La camera suit Luigi ; Mario est masque et ne participe pas. Le panneau affiche tour, temps, vitesse et objet. **P** met en pause/reprend ; **R** relance la course.

Pour jouer : **Mario Kart > IA > Jouer en 1V1 contre le PPO** ou **Mario Kart > IA > Jouer avec le PPO contre 6 bots difficiles**. Moo Moo Meadows depuis le menu normal lance la course a huit, ou les sept adversaires utilisent ce meme modele. Aucun Python n est necessaire pour jouer. Les menus de diagnostic a direction fixe ne testent pas le modele.

La course comprend Mario, Luigi, Toad, Maskass, Waluigi, Lemmy, Bebe Mario et Peach. Chaque adversaire a sa case de depart, son icone et son rang. Le modele et les reglages d entrainement restent inchanges ; les sessions d apprentissage et les benchmarks de duel conservent un seul rival. Pour un test isole, utiliser `--race-opponents=1` (jusqu a 7 pour une course).

- [Guide du modele, installation et entrainement](Training/README.md)
- [Resultats du vrai duel sur trois tours](Training/Reports/03-duel-evaluations.md)
- [Objets, tremplins et ameliorations du rival](Training/Reports/04-rival-objets-bonus.md)
- [Acceleration et vitesse du rival](Training/Reports/05-vitesse-rival.md)
- [Mode expert : vitesse du rival +35 %](Training/Reports/06-mode-expert.md)
- [Recherche du compromis vitesse et contacts : essais non retenus](Training/Reports/07-compromis-vitesse-contacts.md)
- [Conduite et objets : validation precedente](Training/Reports/08-corrections-conduite-objets.md)
- [Anticipation des obstacles et ciblage des boosters](Training/Reports/09-anticipation-boosters.md)
- [Correction locale de la sortie du booster](Training/Reports/10-sortie-booster.md)
- [Modele livre et provenance](Training/Models/model-manifest.json)
- [Environnement d apprentissage manuel](Migration/Apprentissage.md)
- [Historique du modele solo a 24 observations](Training/Reports/02-evaluations.md)
- [Jeu source](SOURCE-README.md) et [migration Unity](Migration/README.md)

Le modele recoit 31 observations (direction de la route, obstacles, sol devant le kart, etat de drift) et commande seul acceleration, frein/recul, direction et drift. `RivalTrajectoryPlanner` et les anciens secours (recul, teleportation, pedale) ne servent plus au jeu : ils ne restent que pour rejouer les experiences archivees avec `--legacy-assists=1`. Les objets restent declenches par des regles programmees.

Validation du modele actif sur 40 courses neuves contre les six bots : voir [le rapport](Training/Reports/unified-ppo-20261201/README.md). Les rapports 01 a 10 decrivent les anciens modeles, souvent assistes ; leurs chiffres ne sont pas ceux du modele actuel.

## Manette PS5 et menu Options

Le clavier reste disponible. Une manette reconnue par Unity permet de conduire avec le stick gauche, d'accelerer avec R2 et de freiner/reculer avec L2. Croix sert au derapage et aux figures, R1 utilise l'objet devant, L1 derriere, et Triangle replace le kart sur la piste.

Le bouton Options (ou Echap au clavier) ouvre le menu de pause. Le bouton a trois barres en haut a droite permet aussi de l'ouvrir a la souris. « Parametres de la manette » affiche le schema et les commandes ; « Recommencer la course » relance la scene apres confirmation. Dans le menu, utiliser le stick ou la croix directionnelle pour naviguer, Croix pour valider et Rond pour revenir.

La direction et les gachettes sont analogiques. Aucun changement n'est apporte aux entrees autonomes du PPO.

## Course mixte contre les bots d'origine
Dans Unity : Mario Kart > IA > Jouer avec le PPO contre 6 bots difficiles.
Moo Moo Meadows, 3 tours : Mario au clavier/manette, Luigi avec le modele PPO unique, et six personnages utilisant ComputerDriver et OpponentItemManager d'origine.
Le profil difficile conserve la vitesse haute (90), supprime le ralentissement à 55 lorsqu'un bot prend de l'avance, fixe son boost à 110. Ce profil est un réglage du projet, pas une difficulté officielle Nintendo.
Les autres modes restent disponibles ; quitter le mode Play désactive le choix de course mixte.

## PPO sans superviseur et comparaison
Les courses PPO (six bots et 1V1) donnent le même boost de départ à tous les karts, humain compris : 1 seconde, vitesse de boost 110. Le modèle PPO commande le volant, l'accélération, le frein appris et le dérapage sans RivalTrajectoryPlanner, sans correction de pédale ni récupération automatique. Les objets restent scriptés. Le multiplicateur de vitesse du kart PPO (+35 %) hérité du modèle est conservé et doit être annoncé dans les comparaisons.

Menu : Mario Kart > IA > Evaluer le PPO seul contre les bots - 20 courses. Le joueur humain est retiré de ces mesures ; Luigi affronte six bots, avec graines reproductibles. Les CSV enregistrent aussi les échecs et les secteurs lents dans Training/Results.

Pour le protocole d'entraînement et de validation : [Training/COMPETITION.md](Training/COMPETITION.md).
