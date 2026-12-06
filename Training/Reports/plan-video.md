# Plan de la vidéo (2 min 30 environ)

Idée : montrer qu'on a appris à Luigi à conduire seul, avec du PPO, et qu'il devient assez rapide pour faire galérer un humain.
Format : MP4 1080p, 60 i/s, musique libre de droits en fond, textes courts à l'écran.

## Scènes

| # | Durée | Ce qu'on voit | Texte à l'écran |
|---|---|---|---|
| 1 | 0:00-0:10 | Titre sur fond noir, puis départ de course plein écran | « Apprentissage par renforcement dans Mario Kart » + noms du groupe |
| 2 | 0:10-0:30 | Luigi qui roule seul, vue caméra derrière lui | « Aucune trajectoire programmée : Luigi apprend par essais et erreurs (PPO) » |
| 3 | 0:30-0:55 | Schéma simple : ce qu'il voit / ce qu'il fait / ce qui le récompense (je le fabrique en image) | « Il voit : 9 rayons de distance, sa vitesse, la direction de la route » « Il décide : pédale, volant, dérapage » « Récompense : avancer vite, sans choc, sans s'arrêter » |
| 4 | 0:55-1:15 | Courbes d'apprentissage wandb qui montent (animation) | « Des millions de courses d'entraînement » « Courbes enregistrées à partir de 189 000 pas » |
| 5 | 1:15-1:40 | Avant / après côte à côte : ancien modèle et modèle final sur le même tour | « Avant : 79,8 s » / « Après : 74,1 s » (chiffres mis à jour avec le modèle final) |
| 6 | 1:40-1:55 | Ralenti sur la pente bleue : Luigi décolle et plane (si le nouveau modèle le fait) | « Il a découvert le raccourci en vol » |
| 7 | 1:55-2:20 | 1V1 : Adam contre Luigi, meilleurs moments (dépassements, arrivée serrée) | « Moteurs égaux : humain contre IA » |
| 8 | 2:20-2:30 | Ligne d'arrivée puis écran final | « Projet Mario Kart PPO – ENSISA » |

## À enregistrer (Adam)

Enregistrer avec **Win + Alt + R** (Xbox Game Bar). Dans les paramètres de capture Windows : 60 i/s, qualité « Haute ». Couper les notifications Windows et Discord.

1. **3 ou 4 courses 1V1** contre le PPO final, depuis le menu du jeu (Moo Moo = 1V1). Jouer à fond : des courses serrées, si possible une gagnée et une perdue.
2. **Une course où tu restes derrière Luigi** pour filmer sa conduite et la pente bleue de près.
3. Nommer les fichiers `1v1-1.mp4`, `1v1-2.mp4`, `luigi-suivi.mp4`… et les mettre dans un dossier `Video/` (hors Git).

## Préparé par Claude

- Clips « avant » (ancien modèle) et « après » (modèle final) sur la même graine, enregistrés depuis les builds sauvegardés.
- Captures des courbes wandb et schéma « ce que voit Luigi ».
- Installation de ffmpeg (avec ton accord), montage, textes, ralentis, musique, export final.
- Une première version à relire, puis corrections.

## Calendrier

- Samedi soir : fin de l'entraînement 5M.
- Dimanche-lundi : choix et installation du meilleur modèle, puis tes enregistrements 1V1.
- Lundi-mardi : montage et version finale.
- Mercredi 9 décembre : soutenance.

Règles : ne montrer que notre PPO (pas les 6 bots), ne pas promettre une IA invincible, dire « pas enregistré avant » pour le début des courbes.
