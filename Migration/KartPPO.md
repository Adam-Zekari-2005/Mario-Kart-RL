# Joueur contre le modele PPO

Utiliser **Mario Kart > IA > Jouer en 1V1 contre le PPO** ou **Jouer avec le PPO contre 6 bots difficiles** dans Unity. Mario reste au clavier ; Luigi charge automatiquement Assets/Resources/Kart.onnx et KartProfile.json. Python n est pas necessaire pour jouer.

Le modele courant utilise le comportement Kart et 31 observations. Ses commandes sont propres a chaque Player, dosees et synchronisees avec la physique. Le reseau propose direction, acceleration et drift. En course, une aide de trajectoire peut ensuite corriger ces commandes ; elle est desactivee pendant l'apprentissage et l'evaluation Python.

Le modele courant vient du checkpoint 39814 de `expert-clean-v1`, appris avec la vitesse expert +35 %. Des regles explicites gerent l usage des objets, le freinage devant une barriere et un court recul de degagement : ces actions ne sont pas presentees comme un apprentissage des objets ou de la marche arriere.

Les tests de livraison demandent trois tours dans la vraie scene. Le rapport actuel, les donnees individuelles et les limites sont dans [Training/Reports/09-anticipation-boosters.md](../Training/Reports/09-anticipation-boosters.md). Le guide d installation et de reprise est [Training/README.md](../Training/README.md).

## Ne pas confondre avec les diagnostics

Les menus **Diagnostic des commandes (direction fixe, sans modele)** et **Ajouter un kart de test (direction fixe)** verifient une ancienne demonstration separee. Son agent MarioKart.Demo.KartAgent utilise neuf observations et le comportement KartPPO. Il ne doit pas recevoir le modele courant a 31 observations.

Les scenes et menus Training permettent des essais d apprentissage independants. Un ancien resultat sur un seul tour avec un kart seul ne valide pas une course humain contre IA de trois tours.

En course normale, une recuperation de secours replace le rival apres une chute ou un blocage prolonge. Les evaluations strictes desactivent ce repositionnement. Le court recul de degagement reste autorise et son utilisation est comptee separement ; il ne donne aucun checkpoint. Des collisions ou de courts passages sur le gazon peuvent encore arriver. Le transfert vers d autres circuits reste a valider.
