"""Reproducible PPO fine-tuning/evaluation from an explicit PyTorch checkpoint."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from datetime import datetime

ROOT = Path(__file__).resolve().parents[1]

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("mode", choices=["train", "evaluate"])
    parser.add_argument("--checkpoint", type=Path, default=ROOT / "Training/Models/kart-ppo-checkpoint.pt")
    parser.add_argument("--run-id", default=None)
    parser.add_argument("--steps", type=int, default=100000)
    parser.add_argument("--episodes", type=int, default=20)
    parser.add_argument("--seed", type=int)
    parser.add_argument("--eval-time-scale", type=float, default=1.0)
    parser.add_argument("--base-port", type=int, default=5010)
    routes = parser.add_mutually_exclusive_group()
    routes.add_argument("--road-route", dest="road_route", action="store_true", help="Observe the authored bot road path")
    routes.add_argument("--item-route", dest="road_route", action="store_false", help="Observe the historical item path")
    parser.set_defaults(road_route=None)
    parser.add_argument("--decision-period", type=int, choices=range(1,6))
    parser.add_argument("--brake", action=argparse.BooleanOptionalAction, default=None, help="Frein/recul appris dans le bas de la plage d'acceleration")
    parser.add_argument("--brake-start", type=float, help="Action sous laquelle la pedale devient un frein (-0.6 par defaut)")
    parser.add_argument("--stuck-practice", type=int, default=0, help="Mises en situation de blocage par course (apprentissage/mesure seulement)")
    parser.add_argument("--collision-penalty", type=float, default=4.0, help="Penalite par choc pendant la course (4 par defaut)")
    parser.add_argument("--time-penalty", type=float, default=0.5, help="Penalite par seconde de course (0.5 par defaut)")
    parser.add_argument("--stationary-penalty", type=float, default=2.0, help="Penalite par seconde bloque sur place (2 par defaut)")
    parser.add_argument("--rank-bonus", type=float, default=100.0, help="Bonus de fin pour la 1re place, la derniere vaut 0 (100 par defaut)")
    parser.add_argument("--chrono-share", type=float, default=0.0, help="Part des courses d'apprentissage sans bots, contre le chrono (0 par defaut)")
    parser.add_argument("--glide-bonus", type=float, default=0.0, help="Recompense quand le PPO atteint le planeur bleu (0 par defaut)")
    parser.add_argument("--num-envs", type=int, default=1, help="Jeux paralleles (train uniquement)")
    parser.add_argument("--config", type=Path, help="Reglages PPO alternatifs")
    args = parser.parse_args()
    profile = ROOT / "Assets/Resources/KartProfile.json"
    active = ROOT / "Training/Models/kart-ppo-checkpoint.pt"
    active_profile = (json.loads(profile.read_text(encoding="utf-8"))
                      if profile.exists() and args.checkpoint.resolve() == active.resolve() else {})
    if args.road_route is None:
        args.road_route = bool(active_profile.get("roadRoute", False))
    if args.decision_period is None:
        args.decision_period = int(active_profile.get("decisionPeriod", 5))
    if args.brake is None:
        args.brake = bool(active_profile.get("brake", False))
    if args.brake_start is None:
        args.brake_start = float(active_profile.get("brakeStart", -0.6))
    if not -0.9 <= args.brake_start <= -0.1:
        parser.error("brakeStart doit etre compris entre -0.9 et -0.1")
    if args.decision_period not in range(1,6):
        parser.error("decisionPeriod du profil doit etre compris entre 1 et 5")
    os.environ["COMPETITION_ROAD_ROUTE"] = "1" if args.road_route else "0"
    os.environ["COMPETITION_DECISION_PERIOD"] = str(args.decision_period)
    os.environ["COMPETITION_BRAKE"] = "1" if args.brake else "0"
    os.environ["COMPETITION_BRAKE_START"] = str(args.brake_start)
    os.environ["STUCK_PRACTICE"] = str(args.stuck_practice)
    if not 0 <= args.collision_penalty <= 30:
        parser.error("--collision-penalty doit etre compris entre 0 et 30")
    os.environ["COLLISION_PENALTY"] = str(args.collision_penalty)
    if not 0 <= args.rank_bonus <= 1000:
        parser.error("--rank-bonus doit etre compris entre 0 et 1000")
    os.environ["RANK_BONUS"] = str(args.rank_bonus)
    if not 0 <= args.time_penalty <= 5 or not 0 <= args.stationary_penalty <= 30:
        parser.error("--time-penalty doit etre entre 0 et 5, --stationary-penalty entre 0 et 30")
    if not 0 <= args.chrono_share <= 1:
        parser.error("--chrono-share doit etre entre 0 et 1")
    os.environ["CHRONO_SHARE"] = str(args.chrono_share)
    if not 0 <= args.glide_bonus <= 200:
        parser.error("--glide-bonus doit etre entre 0 et 200")
    os.environ["GLIDE_BONUS"] = str(args.glide_bonus)
    os.environ["TIME_PENALTY"] = str(args.time_penalty)
    os.environ["STATIONARY_PENALTY"] = str(args.stationary_penalty)
    if not args.checkpoint.is_file():
        parser.error("Checkpoint .pt absent")
    executable = Path(os.environ.get("COMPETITION_EXE", ROOT / "Builds/Competition/KartCompetition.exe"))
    if not executable.is_file():
        parser.error("Compiler d'abord avec MixedRaceTools.BuildCompetition dans Unity.")
    digest = hashlib.sha256(args.checkpoint.read_bytes()).hexdigest()
    source = "mixed-source-" + digest[:12]
    imported = ROOT / "results" / source / "Kart/checkpoint.pt"
    imported.parent.mkdir(parents=True, exist_ok=True)
    if not imported.exists():
        shutil.copy2(args.checkpoint, imported)
    run = args.run_id or "mixed-" + args.mode + "-" + datetime.now().strftime("%Y%m%d-%H%M%S")
    seed = args.seed if args.seed is not None else (1000 if args.mode == "train" else 42)
    folder = ROOT / "Training/Results"
    folder.mkdir(parents=True, exist_ok=True)
    metadata = dict(run=run, mode=args.mode, checkpoint_sha256=digest, seed=seed, road_route=args.road_route, brake=args.brake, brake_start=args.brake_start, stuck_practice=args.stuck_practice, collision_penalty=args.collision_penalty, rank_bonus=args.rank_bonus, time_penalty=args.time_penalty, stationary_penalty=args.stationary_penalty, chrono_share=args.chrono_share, glide_bonus=args.glide_bonus, num_envs=args.num_envs if args.mode == "train" else 1,
                    decision_period=args.decision_period,
                    evaluation_time_scale=args.eval_time_scale, pure_ppo_driving=True, trajectory_supervisor=False, scripted_items=True,
                    original_bots=6, human_in_evaluation=False, common_start_boost_seconds=1,
                    common_start_boost_speed=110, policy_speed_multiplier=1.35)
    (folder / (run + ".metadata.json")).write_text(json.dumps(metadata, indent=2), encoding="utf-8")
    command = [sys.executable, str(ROOT / "Training/run.py"), args.mode, "--competition",
               "--track", "duel", "--exe", str(executable), "--source", source,
               "--run-id", run, "--seed", str(seed), "--episodes", str(args.episodes), "--eval-time-scale", str(args.eval_time_scale),
               "--base-port", str(args.base_port)]
    if args.mode == "train":
        command += ["--steps", str(args.steps), "--num-envs", str(args.num_envs)]
        if args.config:
            command += ["--config", str(args.config)]
    raise SystemExit(subprocess.call(command, cwd=ROOT))

if __name__ == "__main__":
    main()
