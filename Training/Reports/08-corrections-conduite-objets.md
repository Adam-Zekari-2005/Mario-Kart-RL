# Conduite et objets du rival — 29 novembre 2026

Travail effectué après synchronisation avec `main` au commit `1363cd5`, en conservant les corrections du collaborateur sur les rampes, mini-turbos et résultats de course. La vitesse expert reste **121,5 unités/s**, avec des boosts à **148,5** ; le kart humain garde ses réglages.

## Corrections retenues

- **Bananes** : collisions ignorées avec le lanceur pendant son dégagement initial (au moins 0,75 seconde et 5 unités de séparation), puis réactivées. Les adversaires restent vulnérables : aucune immunité permanente du propriétaire. L'IA garde une banane en défense et ne la dépose que sur une portion dégagée, pour un poursuivant en mouvement ou au dernier tour, plutôt que de piéger systématiquement son prochain passage.
- **Objets** : les boosts et carapaces vertes attendent une direction suffisamment dégagée et évitent un lancement juste devant une barrière. Les objets ne sont pas utilisés pendant le recul de dégagement. Les commandes manuelles restent accessibles au joueur.
- **Bullet Bill** : une collision avec une banane détruisait le kart au lieu de la banane. La cible de destruction est corrigée, avec un test physique dans la scène.
- **Blocages** : après environ 1,2 seconde sans progrès et une immobilité confirmée, le rival peut reculer pendant 0,5 seconde, uniquement si la route et l'espace derrière sont vérifiés. Il ne le fait pas pendant une animation de dégât ni immédiatement après. Un essai de dégagement ne peut pas se répéter indéfiniment au même endroit ; il ne crédite aucun checkpoint. La récupération de secours existante reste disponible en jeu normal si la situation ne se résout pas.
- **Conduite** : PPO a été réentraîné à la vitesse expert, avec la même route de référence et l'aide d'accélération. Le checkpoint **39814 de `expert-clean-v1`** est retenu. Une réduction locale de pédale anticipe une barrière à environ 0,6 seconde ; elle ne modifie pas la vitesse maximale.

L'usage des objets, le freinage de sécurité et le recul sont des règles explicites autour du modèle, pas des actions apprises supplémentaires. La politique conserve 31 observations et ses commandes d'accélération, direction et drift.

## Comparaison directe à 60 images/s

Trois courses de trois tours sur Moo Moo Meadows, graines **121042–121044**, humain accélérant cinq secondes puis roulant librement, repositionnement automatique désactivé. Le compteur des contacts n'a pas été assoupli. « Obstacles fixes » compte les clôtures, rochers et panneaux identifiés dans les journaux ; les autres rencontres restent dans le total global.

| Mesure | Avant les corrections | Version retenue |
|---|---:|---:|
| Courses terminées | 3/3 | 3/3 |
| Temps moyen sur trois tours | 89,50 s | 89,20 s |
| Contacts avec obstacles fixes, moyenne | 2,33 | 1,67 |
| Gazon, moyenne sur trois tours | 6,96 s | 5,56 s |
| Dégâts dus à ses propres bananes, total | 1 | 0 |
| Tous contacts confondus, moyenne | 4,00 | 4,33 |

Sur cette courte série, les contacts fixes baissent d'environ 29 % et le gazon de 20 %, avec un rythme comparable. **Le total de tous les contacts n'est pas inférieur** : vaches et autres objets peuvent encore être rencontrés. Ces gains concernent la combinaison des règles et du modèle ; ils ne sont pas attribués au seul réentraînement PPO.

## Validation complémentaire

| Série | Graines | Courses terminées | Temps moyen | Reculs |
|---|---|---:|---:|---:|
| 60 images/s | 121042–121044 | 3/3 | 89,20 s | 0 |
| 30 images/s | 141042–141044 | 3/3 | 90,71 s | 0 |
| 144 images/s | 151042–151044 | 3/3 | 90,91 s | 3 |

Au total : **9/9 courses complètes, zéro repositionnement et zéro dégât dû à ses propres bananes**, sans exception dans ces journaux. Les trois reculs sont comptés séparément : cette validation n'est pas présentée comme une politique sans assistance. Le temps moyen des neuf courses est 90,28 secondes. La série 144 images/s a été rejouée après ajout du freinage à la fin du recul pour borner le déplacement. Un contrôle supplémentaire du binaire par défaut termine en 92,34 secondes avec la graine 121042 : la physique et les événements d'animation peuvent varier entre exécutions.

Les essais Play Unity valident les 14 objets, la protection temporaire du lanceur et sa réactivation, le maintien du kart lors d'une collision Bullet/banane, le refus d'un recul si l'arrière est bloqué, et un déplacement réel vers l'arrière face à une barrière, sans téléportation ni crédit de checkpoint. Le contrôle des accélérateurs et mini-turbos du collaborateur passe aussi pour l'humain et le rival.

## Sélection et reproductibilité

L'entraînement reprend `duel-nav-v1` et va jusqu'à 60098 décisions. Les snapshots approximativement à 10, 20, 30, 40, 50 et 60 milliers de décisions sont évalués ; le dernier modèle n'est pas automatiquement le meilleur. L'entraînement et les évaluations Python utilisent le kart expert et les récompenses renforcées, sans utilisation automatique des objets, freinage de sécurité ni recul ; les validations natives ci-dessus testent la vraie course avec ces règles et objets actifs. L'option `-Expert` transmet explicitement `--duel-brake=0` pour conserver cette distinction.

Les variantes de centrage de route, freinage long et tir systématiquement arrière des carapaces n'ont pas été retenues. Dans les archives, **`defects-release-*` désigne la version livrée** ; les fichiers `defects-final-*` sont une variante antérieure de carapaces arrière, écartée après comparaison.

- [Données natives, évaluations Python et vérifications](defects-data/).
- [Vérifications physiques](defect-functional-checks.txt).
- [Provenance et empreinte du modèle](../Models/model-manifest.json).
- `Training/config/kart_expert_ppo.yaml` et l'option `-Expert` de `Training/Run.ps1` permettent de reprendre cet apprentissage. Le checkpoint livré correspond à la sélection 39814, pas à la dernière sauvegarde 60098.

Les métriques `longest_no_progress` et `longest_stationary` sont distinctes : revenir après un recul ou traverser une section courbe peut prendre du temps sans rester physiquement immobile. Les collisions et passages sur le gazon ne sont pas éliminés. Les tests ne couvrent pas toutes les stratégies d'un humain actif ni les autres circuits.
