# Modeles

- `kart-ppo.onnx` : modele actuel du duel, copie identique a Assets/Resources/Kart.onnx ; 31 observations, commandes analogiques par kart.
- `kart-ppo-checkpoint.pt` : checkpoint Python pour poursuivre son apprentissage.
- `model-manifest.json` : provenance, empreinte et mesures de verification.
- `solo24-kart-ppo.onnx`, `solo24-kart-ppo-checkpoint.pt`, `solo24-model-manifest.json` : ancien modele solo, conserve pour reproduire l historique a 24 observations.
- `phase-six-v1.onnx`, `phase-full-v1.onnx`, `diagnostic-forward-only.onnx` : anciens essais, incompatibles avec le contrat actuel a 31 observations ; ne pas les assigner au rival actuel.

Le modele courant vient de `expert-clean-v1`, checkpoint 39814 (31 observations), appris avec le kart expert +35 %. Le rapport courant est [10-sortie-booster.md](../Reports/10-sortie-booster.md). La derniere amelioration conserve ces poids et ajoute une aide de trajectoire programmee. L'ONNX seul ne contient pas cette aide : les scripts `RivalTrajectoryPlanner`, `RivalBonusRoute`, `RivalRaceTactics` et `MooMooRival` font partie du pilote livre. `before-defects-*` conserve le modele et le manifeste precedents pour comparer ou revenir en arriere. Les series de travail restent dans results et Training/Results, ignores par Git ; seules les mesures partageables sont archivees dans Reports.
