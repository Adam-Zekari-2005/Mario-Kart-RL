# Mario Kart RL

Projet Unity 6000.6.4f1 : un joueur humain affronte Luigi sur Moo Moo Meadows. Le rival combine un modele PPO et une aide de conduite explicite pour anticiper les risques et viser les bonus.

Pour observer sans conduire : arreter le mode Play, puis **Mario Kart > IA > Regarder Luigi (mode spectateur)**. La camera suit Luigi ; Mario est masque et ne participe pas. Le panneau affiche tour, temps, vitesse et objet. **P** met en pause/reprend ; **R** relance la course. Revenir au menu **Jouer contre Luigi** apres avoir arrete Play pour conduire normalement.

Pour jouer : **Mario Kart > IA > Course a 8 personnages (modele PPO)**, ou choisir Moo Moo Meadows depuis le menu normal. Aucun Python n est necessaire pour jouer. Les menus de diagnostic a direction fixe ne testent pas le modele.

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

Le modele actuel recoit 31 observations, dont la direction detaillee de la route, les obstacles, le sol devant le kart et son etat de drift. Il propose acceleration, direction et drift. En course, `RivalTrajectoryPlanner` peut corriger ces commandes apres avoir simule des trajectoires courtes, adapte la vitesse aux virages et conserve une rampe comme cible jusqu'a son passage. Ces corrections sont programmees ; elles ne sont pas des competences nouvellement apprises par PPO.

La validation demande trois tours dans la vraie scene de course, sans repositionnement automatique dans les tests stricts. Les regles d objets, de freinage et de court recul font partie du rival et sont documentees dans le rapport courant. Des collisions et des passages sur le gazon restent possibles. Les anciens resultats sur un seul tour ne doivent pas etre attribues a cette version.

## Manette PS5 et menu Options

Le clavier reste disponible. Une manette reconnue par Unity permet de conduire avec le stick gauche, d'accelerer avec R2 et de freiner/reculer avec L2. Croix sert au derapage et aux figures, R1 utilise l'objet devant, L1 derriere, et Triangle replace le kart sur la piste.

Le bouton Options (ou Echap au clavier) ouvre le menu de pause. Le bouton a trois barres en haut a droite permet aussi de l'ouvrir a la souris. « Parametres de la manette » affiche le schema et les commandes ; « Recommencer la course » relance la scene apres confirmation. Dans le menu, utiliser le stick ou la croix directionnelle pour naviguer, Croix pour valider et Rond pour revenir.

La direction et les gachettes sont analogiques. Aucun changement n'est apporte aux entrees autonomes du PPO.
