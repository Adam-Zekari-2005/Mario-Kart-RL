# Modeles

## Modele actif (unique)

- `kart-ppo.onnx` : copie identique de `Assets/Resources/Kart.onnx`, utilise contre les six bots et en 1V1.
- `kart-ppo-checkpoint.pt` : checkpoint pour poursuivre l'entrainement (PPO model-free, 31 observations, MLP 2 x 128).
- `model-manifest.json` : provenance, empreintes, mesures et limites. Profil : `Assets/Resources/KartProfile.json` (route, frein appris, periode de decision) ; il doit voyager avec les poids.

Mesures et limites : [rapport](../Reports/unified-ppo-20261201/README.md).

## Archives (non utilisees par le jeu)

- `legacy-duel-*` : ancien modele 1V1 (`expert-clean-v1`, 39814), qui courait avec des aides programmees.
- `legacy-competition-*` : premier modele contre les bots (0/20 victoire).
- `previous-active-long-brake-160k*` : modele actif precedent (jusqu'au 2 decembre), point de depart du modele actuel (`chocs-g8b-300k`, step 159755).
- `previous-candidate-throttle-refine*` : candidat encore plus ancien, parent de `long-brake-160k`.
- `before-defects-*` : sauvegarde plus ancienne du duel.
- `solo24-kart-ppo.onnx`, `solo24-kart-ppo-checkpoint.pt`, `solo24-model-manifest.json` : ancien modele solo, conserve pour reproduire l historique a 24 observations.
- `phase-six-v1.onnx`, `phase-full-v1.onnx`, `diagnostic-forward-only.onnx` : anciens essais, incompatibles avec le contrat actuel a 31 observations ; ne pas les assigner au rival actuel.
