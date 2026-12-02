"""Compare seeded mixed races; failures remain in the denominator."""
import argparse
import csv
import json
from pathlib import Path
from statistics import mean

def summarize(path):
    with Path(path).open(encoding="utf-8-sig", newline="") as stream:
        rows = list(csv.DictReader(stream))
    groups = {}
    for row in rows:
        groups.setdefault(row["run"], []).append(row)
    result = {}
    for run, samples in groups.items():
        finished = [r for r in samples if r["finished"] == "1"]
        result[run] = {
            "races": len(samples),
            "finished": len(finished),
            "wins": sum(int(r["finish_rank"]) == 1 for r in finished),
            "finish_rate": len(finished) / len(samples),
            "win_rate": sum(int(r["finish_rank"]) == 1 for r in finished) / len(samples),
            "mean_rank_finished_only": mean(int(r["finish_rank"]) for r in finished) if finished else None,
            "mean_rank_dnf_last_plus_one": mean(int(r["finish_rank"]) if r["finished"] == "1" else int(r["field_size"]) + 1 for r in samples),
            "mean_finish_seconds": mean(float(r["seconds"]) for r in finished) if finished else None,
            "mean_collisions": mean(int(r["collisions"]) for r in samples),
            "mean_grass_seconds": mean(float(r["grass_seconds"]) for r in samples),
            "mean_stationary_seconds": mean(float(r["stationary_seconds"]) for r in samples),
            "seeds": [int(r["seed"]) for r in samples],
            "policy": sorted(set(r["policy"] for r in samples)),
        }
    return result

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("csv", type=Path)
    args = parser.parse_args()
    result = summarize(args.csv)
    output = args.csv.with_suffix(".summary.json")
    output.write_text(json.dumps(result, indent=2, ensure_ascii=False), encoding="utf-8")
    print(json.dumps(result, indent=2, ensure_ascii=False))
    sectors_path = args.csv.with_suffix(".sectors.csv")
    if sectors_path.exists():
        with sectors_path.open(encoding="utf-8-sig", newline="") as stream:
            sectors = list(csv.DictReader(stream))
        groups = {}
        for row in sectors:
            if float(row["seconds"]) > 0:
                groups.setdefault((row["run"], int(row["sector"])), []).append(row)
        bottlenecks = [
            dict(run=run, sector=sector, mean_seconds=mean(float(r["seconds"]) for r in samples),
                 mean_grass=mean(float(r["grass_seconds"]) for r in samples))
            for (run, sector), samples in groups.items()
        ]
        output.with_suffix(".sectors.json").write_text(
            json.dumps(sorted(bottlenecks, key=lambda x: -x["mean_seconds"]), indent=2),
            encoding="utf-8")
    print("Rapport :", output)

if __name__ == "__main__":
    main()
