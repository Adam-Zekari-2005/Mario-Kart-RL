# Compromis vitesse et contacts — 29 novembre 2026

**Décision : conserver le mode expert actuel, sans ajouter les corrections expérimentales.** Les essais ne montrent pas une amélioration suffisamment nette des contacts pour justifier leurs contreparties. Vitesse normale du rival : 121,5 unités/s ; boosts : 148,5. Le joueur humain et les poids PPO restent inchangés.

## Comparaison

Même mode expert +35 %, trois tours, aucun secours, 60 images/s, humain accélérant cinq secondes puis roulant librement. Graines 101042–101044 communes à toutes les variantes. Les contacts utilisent le compteur existant, sans changer son seuil : il peut compter des rencontres avec les vaches, objets, panneaux et rampes en plus des clôtures.

| Réglage | Courses terminées | Temps moyen | Contacts moyens |
|---|---:|---:|---:|
| Expert actuel, référence | 3/3 | 92,58 s | 6,00 |
| Point de route visé 25 % plus près | 3/3 | 92,43 s | 5,00 |
| Point visé 25 % plus loin | 3/3 | 92,70 s | 7,33 |
| Point visé 50 % plus loin | 3/3 | 91,70 s | 7,00 |
| Correction de direction près des obstacles, faible | 3/3 | 93,67 s | 6,00 |
| Correction moyenne | 3/3 | 89,92 s | 6,33 |
| Correction forte | 3/3 | 92,99 s | 7,00 |

L'expérience d'évitement utilisait une détection sphérique devant le kart, ignorait les corps physiques mobiles et les déclencheurs, puis ajoutait une petite correction selon la normale de l'obstacle, uniquement si le côté choisi était sur route. Les intensités étaient 0,15, 0,30 et 0,50. Cette correction n'est pas conservée dans le code livré.

## Vérification du meilleur petit gain

La visée plus proche passe de 6 à 5 contacts par course sur la première série, mais les contacts avec les clôtures et rochers restent à 10 au total dans les deux cas. Une partie du gain vient donc de rencontres différentes avec les vaches et les objets.

Sur les trois graines 91042–91044 utilisées lors du choix du mode expert, cette variante termine encore 3/3 courses en **94,31 secondes et 5 contacts** en moyenne, contre **89,12 secondes et 6 contacts** pour la référence archivée. Le gain reste modeste, avec environ 5,2 secondes perdues par course dans cette seconde comparaison. Les chocs statiques passent de 14 à 12 au total sur cette série.

Ce n'est pas une preuve qu'aucune amélioration future n'est possible. C'est un résultat négatif pour ces réglages : conformément au souhait de garder la vitesse actuelle si le compromis n'est pas convaincant, ils ont été retirés. Aucune correction d'évitement ni modification de visée expérimentale n'est active dans la version conservée.

Au total : **24 courses de trois tours terminées, sans secours et sans exception dans les journaux** (référence incluse). Les [CSV et contacts détaillés](balance-data/) sont conservés ; la référence de la seconde comparaison figure dans [le rapport expert](06-mode-expert.md). Les essais ne simulent pas toutes les stratégies d'un joueur humain actif.
