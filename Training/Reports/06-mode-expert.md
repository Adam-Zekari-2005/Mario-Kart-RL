# Mode expert — 28 novembre 2026

Le joueur souhaite un adversaire nettement plus rapide, comme une difficulté maximale. Cette version ajoute donc un avantage de vitesse explicite au rival : **+35 % de vitesse normale et de vitesse de boost**. Ce n'est pas un nouvel apprentissage PPO. Les commandes, la physique et la vitesse maximale du joueur humain ne changent pas.

Dans la scène Moo Moo Meadows, le kart humain est configuré à 90 unités/s et ses boosts à 110 (ces valeurs de scène remplacent les valeurs par défaut du script). Le rival expert passe à **121,5 et 148,5 unités/s**. La vitesse réelle varie avec l'accélération, les virages, les collisions et les surfaces.

## Choix du réglage

Trois courses de trois tours, graines 91042–91044, 60 images/s, même scène et même politique PPO. L'humain accélère cinq secondes puis roule librement. Aucun secours autorisé.

| Réglage | Courses terminées | Temps moyen | Chocs moyens |
|---|---:|---:|---:|
| Référence après amélioration de la pédale | 3/3 | 113,55 s | 3,33 |
| Vitesse +25 % | 3/3 | 95,23 s | 4,00 |
| **Vitesse +35 % — retenu** | **3/3** | **89,12 s** | **6,00** |
| Vitesse +50 % — écarté | 3/3 | 93,03 s | 8,33 |

Le +50 % augmente les chocs et devient moins rapide sur l'ensemble de la course. Le +35 % gagne environ 24 secondes sur trois tours, soit une réduction de temps de 21,5 % face à la référence actuelle. Il reste plus sujet aux collisions que la référence ; ce compromis est assumé pour la difficulté expert.

## Régularité

Le +35 % termine **9/9 courses**, sur trois tours complets, sans secours : trois à 60 images/s, trois à 30 (graines 92042–92044) et trois à 144 (93042–93044). Aucune exception dans les journaux de ces séries. Les six objets obtenus par course sont utilisés. Ces tests ne prouvent pas qu'un humain expérimenté ne pourra plus gagner.

Un essai du +50 % a aussi révélé un ancien problème : la banane servant de modèle de création est un objet vivant de la scène, susceptible d'être détruit par un projectile. La version livrée conserve une copie inactive privée pour les lancers du rival.

Vérification de la livraison : deux nouvelles courses lancées sans option de vitesse confirment l'expert actif par défaut, en 89,01 et 86,17 secondes, sans secours ni exception. Après la protection de la banane, les 14 objets passent à nouveau leur test Play Unity, sans exception. Sources : [courses finales](expert-data/expert-release.csv) et [contrôle des objets](expert-data/expert-items-check.txt).

Le nouveau réglage est activé par défaut dans `RivalRaceTactics`. Pour les comparaisons automatisées, `--duel-speed=1` retrouve la vitesse d'origine, `--duel-speed=1.25` le palier intermédiaire et `--duel-speed=1.35` l'expert. L'aide de pédale validée précédemment reste active. Les poids ONNX ne changent pas.

Les données complètes sont conservées dans [expert-data](expert-data/). Le banc de mesure ajoute aussi des fichiers `*.sectors.csv` pour les temps, vitesses et pédales par secteur. Les rapports 04 et 05 décrivent les réglages antérieurs au mode expert.
