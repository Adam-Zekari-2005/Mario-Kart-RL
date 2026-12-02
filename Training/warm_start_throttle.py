"""Initialize an unassisted PPO candidate; never modifies a deployed model.

ML-Agents clips the Gaussian mean to [-3,3] then divides by 3. The kart maps
that result to [0,1], so a raw mean shift of 1 initially adds at most 1/6 pedal.
Only the throttle bias changes. PPO subsequently trains that parameter normally;
there is no runtime throttle floor, trajectory planner, or learned world model.
"""
import argparse
import copy
import hashlib
import json
from pathlib import Path
import torch


def initialize(state, shift):
    result = copy.deepcopy(state)
    key = "action_model._continuous_distribution.mu.bias"
    if result["Policy"][key].shape != (2,):
        raise ValueError("Expected the two-action kart policy")
    result["Policy"][key][0] += shift
    result.pop("Optimizer:value_optimizer", None)
    for name, old in state["Policy"].items():
        new = result["Policy"][name]
        if name == key:
            torch.testing.assert_close(new[1], old[1])
            torch.testing.assert_close(new[0] - old[0], torch.tensor(shift, dtype=old.dtype))
        else:
            torch.testing.assert_close(new, old, rtol=0, atol=0)
    return result


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path)
    parser.add_argument("destination", type=Path)
    parser.add_argument("--shift", type=float, default=1.0)
    args = parser.parse_args()
    if args.source.resolve() == args.destination.resolve() or args.destination.exists():
        parser.error("Use a new candidate checkpoint; overwriting is refused")
    if not 0 < args.shift <= 3:
        parser.error("shift must be positive and at most 3")
    state = torch.load(args.source, map_location="cpu")
    candidate = initialize(state, args.shift)
    args.destination.parent.mkdir(parents=True, exist_ok=True)
    torch.save(candidate, args.destination)
    metadata = dict(operation="PPO throttle-bias initialization before further training",
                    source=str(args.source), source_sha256=hashlib.sha256(args.source.read_bytes()).hexdigest(),
                    raw_throttle_mean_shift=args.shift, maximum_initial_pedal_shift=args.shift / 6,
                    steering_and_other_policy_weights_preserved=True, optimizer_reset=True,
                    runtime_action_override=False, model_based=False)
    args.destination.with_suffix(".initialization.json").write_text(json.dumps(metadata, indent=2), encoding="utf-8")
    print("Candidate initialized; source and steering unchanged; further PPO training required.")


if __name__ == "__main__":
    main()
