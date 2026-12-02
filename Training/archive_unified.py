"""Archive the selection/validation races of the single active PPO and write its manifest."""
import csv, hashlib, json, shutil
from pathlib import Path

root = Path(__file__).resolve().parents[1]
report = root / "Training/Reports/unified-ppo-20261201"
report.mkdir(parents=True, exist_ok=True)
sha = lambda path: hashlib.sha256((root / path).read_bytes()).hexdigest()
series = {"sel700-base": 700, "sel700-forward160": 700, "sel700-brake120": 700, "sel700-brake160": 700,
          "val800-base": 800, "val820-base": 820, "val800-brake160": 800, "val820-brake160": 820}
rows = {}
for name, seed in series.items():
    source = root / f"Training/Results/mixed-{name}.csv"
    data = list(csv.DictReader(source.open()))
    assert [int(r["seed"]) for r in data] == list(range(seed, seed + 20)), name
    assert all(r["field_size"] == "7" and r["policy"] == "ppo_no_trajectory_supervisor" for r in data), name
    log = (root / f"results/{name}/run_logs/Player-0.log").read_text(errors="replace")
    assert "Exception" not in log, name
    for suffix in (".csv", ".sectors.csv", ".stops.csv"):
        file = root / f"Training/Results/mixed-{name}{suffix}"
        if file.exists():
            shutil.copy2(file, report / (name + suffix))
    shutil.copy2(root / f"Training/Results/{name}.metadata.json", report / (name + ".metadata.json"))
    rows[name] = data

def summary(data):
    done = [r for r in data if r["finished"] == "1"]
    ranks = [int(r["finish_rank"]) if r["finished"] == "1" else 8 for r in data]
    mean = lambda key, items=data: round(sum(float(r[key]) for r in items) / len(items), 3)
    return dict(races=len(data), finished=len(done), wins=ranks.count(1), podiums=sum(r <= 3 for r in ranks),
                mean_rank_dnf_as_8=round(sum(ranks) / len(ranks), 3), mean_seconds_finished=mean("seconds", done),
                collisions=mean("collisions"), grass_seconds=mean("grass_seconds"),
                stationary_seconds=mean("stationary_seconds"), failures=[(r["seed"], r["reason"]) for r in data if r["finished"] != "1"])

result = {"selection": {n[7:]: summary(rows[n]) for n in series if n.startswith("sel")},
          "validation": {"previous_candidate": summary(rows["val800-base"] + rows["val820-base"]),
                         "active_model": summary(rows["val800-brake160"] + rows["val820-brake160"])}}
(report / "comparison.json").write_text(json.dumps(result, indent=2), encoding="utf-8")
for name in ("long-forward-160k", "long-brake-160k"):
    shutil.copy2(root / f"Training/Results/{name}-config.yaml", report / (name + ".yaml"))
    shutil.copy2(root / f"Training/Results/{name}.metadata.json", report / (name + ".metadata.json"))
assembly = "Builds/Competition-build8/KartCompetition_Data/Managed/Assembly-CSharp.dll"
manifest = dict(
    schema_version=5, date="2026-12-01", algorithm="PPO (model-free)", role="single active model: six-bot race and 1V1",
    unity_asset="Assets/Resources/Kart.onnx", profile="Assets/Resources/KartProfile.json",
    profile_values=json.loads((root / "Assets/Resources/KartProfile.json").read_text()),
    source_run="long-brake-160k", source_step=160085,
    sha256=sha("Assets/Resources/Kart.onnx"), checkpoint_sha256=sha("Training/Models/kart-ppo-checkpoint.pt"),
    observations=31, continuous_actions=2, discrete_branches=[2], hidden_layers=[128, 128], decision_period=5,
    brake="learned: action below -0.6 maps to brake/reverse, the rest is the previous pedal mapping",
    trajectory_supervisor=False, scripted_throttle_correction=False, automatic_reverse_recovery=False,
    automatic_teleport_recovery=False, scripted_items=True, policy_motor_multiplier=1.35,
    start_boost_seconds=1, start_boost_speed=110,
    training_ancestry=[
        dict(run="mixed-candidate-20261130", steps=8319, archive="legacy-competition-ppo-checkpoint.pt"),
        dict(run="mixed-consistent-32768", steps=32779, seed=2000, route="items"),
        dict(run="mixed-road-refine-16384", steps=16558, seed=3000, route="road"),
        dict(operation="manual warm start: +1 on the throttle output bias, optimizer reset (warm_start_throttle.py)"),
        dict(run="mixed-throttle-refine-16384", steps=16409, seed=4000, archive="previous-candidate-throttle-refine-checkpoint.pt"),
        dict(run="long-brake-160k", steps=160085, seed=7000, parallel_games=4, learned_brake=True,
             config="Training/config/kart_competition_long_ppo.yaml", build="build7")],
    evaluation=dict(build="build8", assembly_sha256=sha(assembly), selection_seeds="700-719", validation_seeds="800-839",
                    time_scale=1, capture_fps=60, human_present=False, simulation_not_bitwise_deterministic=True),
    results=result["validation"],
    archived_models=["legacy-duel-*", "legacy-competition-*", "previous-candidate-throttle-refine*"],
    limitations="Not unbeatable: it can still hit obstacles, stay stuck (1 failure in 40 validation races) or finish last. "
                "Items are scripted and the kart keeps its +35% motor. Bots are the Unity project's, not Nintendo's.")
previous = json.loads((root / "Training/Models/model-manifest.json").read_text(encoding="utf-8"))
for key in ("integration", "limitations"):
    if previous.get("sha256") == manifest["sha256"] and key in previous:
        manifest[key] = previous[key]
(root / "Training/Models/model-manifest.json").write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8")
print(json.dumps(result["validation"], indent=1))
