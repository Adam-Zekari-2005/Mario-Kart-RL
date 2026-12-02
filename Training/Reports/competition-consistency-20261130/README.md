# Regularite du PPO et diagnostic des arrets

## Diagnostic observe

La course locale du 30 novembre a 22:07 UTC enregistre 4,2892 secondes a une vitesse inferieure a 2, mais seulement 0,0105 seconde avec une acceleration inferieure a 0,2. Luigi ne s'arretait donc pas simplement parce que sa politique relachait l'accelerateur. Cette mesure seule n'identifie pas l'obstacle.

Trois courses de reproduction (graines 72 a 74, ONNX competition initial) ajoutent les instantanes `stops-diagnostic.stops.csv`. Pendant le premier essai, le kart reste face a `ff109__mm_Fence` vers les secondes 78 a 80, avec une acceleration de 0,42 a 0,46 et une direction de -1. Il n'est ni etourdi ni en Bill Balle. Le moteur tourne peu sous 3 unites/s et les actions apprises ne comprennent pas la marche arriere. Des contacts avec une vache sont aussi observes dans un autre essai.

Ces observations expliquent des blocages reproduits, sans prouver que chaque arret signale par le joueur a cette meme cause. Les objets imposent aussi des ralentissements normaux.

## Changements

- Correction d'une NullReferenceException dans Player.OnCollisionEnter : en Bill Balle, le choc gauche doit appeler OpponentItemManager sur l'adversaire touche, pas sur le joueur qui n'en possede pas.
- Entrainement a time_scale 1, capture 60 Hz, comme la validation. Le profil precedent utilisait time_scale 3 alors que les bots sont sensibles a la cadence.
- Penalite de collision de 2 a 4, penalite d'echec de 5 a 20, penalite de 2 par seconde d'immobilisation persistante hors depart, etourdissement, saut et vol.
- Instrumentation des arrets dans `.stops.csv` : commandes, vitesse, etourdissement, position et obstacle frontal.

PPO reste model-free, architecture et contrat d'observation/actions inchanges. Aucune correction automatique de conduite, aucun superviseur de trajectoire et aucun secours de recul ne sont ajoutes. Les objets restent scripts. Les modes historiques et le modele du collegue sont conserves.

## Essais et corrections supplementaires

Candidat `mixed-consistent-32768`, initialise depuis `competition-ppo-checkpoint.pt`, 32 779 decisions nouvelles, graine d'apprentissage 2000. Cette premiere phase utilisait encore le repere des objets et ne plafonnait pas la distance recompensee.

Le controle intermediaire a 19 746 decisions termine 5/5 courses mais ne gagne pas. Les cinq essais de selection du checkpoint final comparent le repere des objets et le repere routier sur les graines 172 a 176. Ils servent a choisir une variante, pas a prouver sa superiorite.

La premiere comparaison longue du checkpoint final a ete arretee apres neuf courses par variante : une NullReferenceException dans OpponentItemManager.usingItem invalidait la comparaison. Les fichiers `aborted-road.csv` et `aborted-reference.csv` sont conserves uniquement pour le diagnostic. Un bot en tete avec une carapace rouge depuis plus de 10 secondes court-circuitait les raycasts, puis lisait hit.transform alors que hit etait vide. La correction libere la carapace vers l'arriere au delai prevu. Le test Unity `OriginalBotsCheck.RunRedShellRegression` reproduit le cas sans cible et verifie que l'objet est consomme sans exception : PASS.

La nouvelle phase `mixed-road-refine-16384` part du checkpoint final precedent, graine 3000, avec le repere routier. La distance recompensee est plafonnee a trois circuits pour ne pas encourager un tour supplementaire. La penalite d'immobilisation mesure le deplacement reel, exclut Bill Balle et les etourdissements ; temps = 0,5 point/s, bonus terminal de classement = 0 a 100. Les modes historiques ne sont pas modifies par ces recompenses de competition.

La validation propre utilise vingt nouvelles graines (272 a 291), sans humain, avec six bots et leurs objets corriges. Les resultats d'apprentissage et les essais interrompus ne constituent pas une preuve de performance en inference.


## Selection des variantes (pas la validation finale)

La phase 2 termine 19/20 courses, gagne 2/20 et obtient un classement moyen de 6,00 en comptant les abandons derniers + 1. La reference termine aussi 19/20, gagne 0/20 et obtient 6,40. Le temps moyen des courses terminees passe de 94,78 a 94,38 s, mais les collisions augmentent de 7,2 a 8,4 : ce gain est insuffisant pour annoncer une IA forte.

Trois essais a 25 decisions/s (periode 2) contre 10 decisions/s (periode 5), graines 372 a 374, n'apportent pas de preuve de superiorite. La periode 5 est conservee.

Le checkpoint historique avait ete appris avec une aide d'acceleration du mode expert. Cette aide est desactivee dans le mode mixte. Une nouvelle experience initialise manuellement le biais neuronal de la pedale a +1 brut (au plus +1/6 de pedale avant clipping), conserve tous les autres poids et reinitialise l'optimiseur. Le script `Training/warm_start_throttle.py` et `throttle-initialization.json` documentent cette intervention. Elle ne s'applique pas comme correction des actions en course et ne constitue pas un modele de dynamique.

Le controle de cette initialisation sur les graines 472 a 474 termine 2e, 1er, 1er ; ce petit controle n'est pas une validation finale. Il est suivi de 16 409 nouvelles decisions PPO, graine 4000, repere routier, periode 5, avec les recompenses corrigees. Cette phase termine 18/18 episodes d'apprentissage. Le candidat a comparer est le checkpoint entraine, pas l'initialisation manuelle seule.

La comparaison finale reserve vingt graines 572 a 591 : reference historique avec repere des objets, candidat avec repere routier, memes corrections du jeu, six bots, objets actifs, periode 5, time_scale 1 et capture 60 Hz. Il s'agit d'une comparaison des deux profils complets, pas d'une ablation des poids seuls. La physique Unity n'est pas deterministe bit a bit ; les graines communes ne garantissent pas des evenements identiques.


La premiere serie sur les graines 572 a 591 est invalidee par une nouvelle erreur du jeu : `BlueShell.OnTriggerEnter` accede au noeud `childCount` lorsqu'un bot lance une carapace bleue au dernier waypoint (`currentWayPoint + 1`). Les fichiers `blue-shell-invalidated-*` sont conserves comme diagnostic, exclus des conclusions. Le correctif normalise l'indice avant le suivi et les triggers, et supporte un parcours absent/vide. Le test `BlueShellPathCheck.Run` couvre le lancement en bout de parcours, le bouclage normal, un changement vers un parcours plus court et l'absence de parcours. La comparaison doit etre entierement rejouee sur le binaire corrige, avec les memes poids sans nouvel apprentissage.


## Limite de recuperation observee

Le candidat de phase 3 peut encore rester contre une barriere : la graine 575 de la serie corrigee enregistre un abandon au secteur 13, face a `ff109__mm_Fence`, avec une pedale autour de 0,56 et une direction de -1. Le kart essaie de tourner mais ne dispose pas d'une action de marche arriere apprise. Plus d'acceleration ne resout pas mecaniquement cette situation. Il faut distinguer les corrections d'exceptions du jeu de l'apprentissage de l'evitement et de la recuperation : aucune garantie d'absence de blocage n'est revendiquee.
