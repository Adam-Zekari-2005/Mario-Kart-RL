"""Envoie les apprentissages PPO et les mesures dans un projet wandb prive.

Usage (environnement separe, ML-Agents n'est pas touche) :
    ./.venv-wandb/Scripts/wandb.exe login          # une seule fois, par Adam lui-meme
    ./.venv-wandb/Scripts/python.exe Training/wandb_upload.py [--project mario-kart-ppo] [--force]

Un run deja envoye est saute (liste dans Training/Results/wandb-uploaded.txt), sauf --force.
Aucune cle n'est lue ni ecrite ici : wandb utilise celle enregistree par `wandb login`.
"""
import argparse
import csv
import glob
import json
import os
from pathlib import Path

import wandb
import yaml
from tensorboard.backend.event_processing.event_accumulator import EventAccumulator

ROOT = Path(__file__).resolve().parent.parent
RESULTS = ROOT / "Training" / "Results"
MARKER = RESULTS / "wandb-uploaded.txt"

# Lignee du modele actif, puis essais non retenus (rapport unified-ppo-20261201).
TRAININGS = {
    "mixed-throttle-refine-16384": ("lignee", "Affinage de la pedale, parent de long-brake-160k"),
    "long-brake-160k": ("lignee", "Frein appris, parent de chocs-g8b-300k"),
    "chocs-g8b-300k": ("lignee", "Penalite de choc 8 ; point 159755, parent de chocs-j10-300k"),
    "chocs-j10-300k": ("lignee", "Penalite de choc 10 ; point 300163, parent de vite-p-300k"),
    "vite-p-300k": ("lignee", "Arret 8/s, temps 1/s ; point 300162, parent de chrono-a-1500k"),
    "chrono-a-1500k": ("actif", "Moitie des courses contre le chrono, temps 2/s ; le modele installe est son point 999789"),
    "chrono-b-1500k": ("non-retenu", "Trois quarts des courses contre le chrono, graine 32100"),
    "vite-q-300k": ("non-retenu", "Comme vite-p, bonus de classement 250, graine 23100"),
    "chocs-i8-300k": ("non-retenu", "Penalite de choc 8, graine 16100"),
    "chocs-k10-300k": ("non-retenu", "Depuis J 300k, penalite 10, graine 18100"),
    "chocs-l12-300k": ("non-retenu", "Depuis J 300k, penalite 12, graine 19100"),
    "rang-m250-300k": ("non-retenu", "Bonus de classement 250, graine 20100"),
    "rang-n500-300k": ("non-retenu", "Bonus de classement 500 : meilleur contre les bots, bloque en 1V1"),
    "long-e-300k": ("non-retenu", "Meme recette, +300k, graine 12000"),
    "long-f-300k": ("non-retenu", "Meme recette, +300k, graine 13000"),
    "chocs-h12b-300k": ("non-retenu", "Penalite de choc 12"),
    "unstick-a-200k": ("non-retenu", "Mises en situation de blocage, brakeStart -0.6"),
    "unstick-b-200k": ("non-retenu", "Mises en situation de blocage, brakeStart -0.3"),
    "slow-c-300k": ("non-retenu", "PPO prudent : LR 3e-5, clip 0.1"),
    "moderate-d-300k": ("non-retenu", "PPO modere : LR 5e-5, clip 0.15"),
}


def done():
    return set(MARKER.read_text().split()) if MARKER.exists() else set()


def mark(name):
    with MARKER.open("a") as f:
        f.write(name + "\n")


def load_json(path):
    return json.loads(path.read_text(encoding="utf-8")) if path.exists() else {}


def races(pattern):
    rows = []
    for path in sorted(glob.glob(str(RESULTS / pattern))):
        if any(part in Path(path).name for part in (".sectors.", ".stops.", ".practice.")):
            continue
        with open(path, newline="", encoding="utf-8") as f:
            rows += list(csv.DictReader(f))
    return rows


def summary(rows):
    ranks = [int(r["finish_rank"]) if r["finished"] == "1" else 8 for r in rows]
    n = len(rows) or 1
    return {
        "courses": len(rows),
        "victoires": sum(k == 1 for k in ranks),
        "podiums": sum(k <= 3 for k in ranks),
        "terminees": sum(r["finished"] == "1" for r in rows),
        "rang_moyen": sum(ranks) / n,
        "chocs_par_course": sum(int(r["collisions"]) for r in rows) / n,
    }


def upload_training(project, name, status, note):
    events = glob.glob(str(ROOT / "results" / name / "Kart" / "events.out.tfevents.*"))
    if not events:
        print(f"{name}: pas de courbes, saute")
        return
    config = load_json(RESULTS / f"{name}.metadata.json")
    cfg_path = RESULTS / f"{name}-config.yaml"
    if cfg_path.exists():
        config["ppo"] = yaml.safe_load(cfg_path.read_text(encoding="utf-8"))
    run = wandb.init(project=project, name=name, job_type="train", group="apprentissage",
                     tags=[status], notes=note, config=config, reinit="finish_previous")
    # Fusionne les fichiers d'evenements du run, puis envoie chaque courbe par pas.
    steps = {}
    for event_file in events:
        acc = EventAccumulator(event_file, size_guidance={"scalars": 0})
        acc.Reload()
        for tag in acc.Tags()["scalars"]:
            for e in acc.Scalars(tag):
                steps.setdefault(e.step, {})[tag] = e.value
    for step in sorted(steps):
        run.log(steps[step], step=step)
    rows = races(f"mixed-{name}*.csv")
    if rows:
        run.summary.update({f"courses_apprentissage/{k}": v for k, v in summary(rows).items()})
        run.log({"courses_apprentissage": wandb.Table(columns=list(rows[0]), data=[list(r.values()) for r in rows])})
    run.finish()


# Ascendance du modele actif (model-manifest.json, training_ancestry). Les courbes
# commencent a START_STEPS : les resultats d'avant n'ont pas ete enregistres.
START_STEPS = 189334
LINEAGE = ["mixed-candidate-20261130", "mixed-consistent-32768", "mixed-road-refine-16384",
           "mixed-throttle-refine-16384", "long-brake-160k", "chocs-g8b-300k",
           "chocs-j10-300k", "vite-p-300k", "chrono-a-1500k"]
CURVES = {
    "Environment/Cumulative Reward": "recompense_par_course",
    "Environment/Episode Length": "duree_course_decisions",
    "Duel/Laps": "tours_parcourus",
    "Duel/Checkpoints": "points_de_controle",
    "Policy/Entropy": "entropie",
    "Losses/Value Loss": "erreur_valeur",
}


def upload_full_model(project):
    run = wandb.init(project=project, name="modele-actif", job_type="train", group="modele-actif",
                     tags=["actif"], reinit="finish_previous",
                     notes=f"Courbes a partir de {START_STEPS} pas : les resultats d'avant n'ont pas ete enregistres.",
                     config={"pas_depart": START_STEPS, "etapes": LINEAGE})
    run.define_metric("pas_totaux")
    run.define_metric("*", step_metric="pas_totaux")
    manifest = load_json(ROOT / "Training" / "Models" / "model-manifest.json")
    ancestry = {a["run"]: a["steps"] for a in manifest.get("training_ancestry", []) if "run" in a}
    offset = START_STEPS
    for index, name in enumerate(LINEAGE, 1):
        steps = {}
        for event_file in glob.glob(str(ROOT / "results" / name / "Kart" / "events.out.tfevents.*")):
            acc = EventAccumulator(event_file, size_guidance={"scalars": 0})
            acc.Reload()
            for tag, key in CURVES.items():
                if tag in acc.Tags()["scalars"]:
                    for e in acc.Scalars(tag):
                        # Only the part of the run that the installed weights saw.
                        if e.step <= ancestry.get(name, e.step):
                            steps.setdefault(e.step, {})[key] = e.value
        last = ancestry.get(name, max(steps, default=0))
        for step in sorted(steps):
            run.log({**steps[step], "pas_totaux": offset + step, "etape": index})
        offset += max(last, max(steps, default=0))
    run.summary["pas_totaux"] = offset
    run.finish()


def upload_evaluations(project):
    run = wandb.init(project=project, name="mesures-courses", job_type="evaluate", group="mesures",
                     notes="Courses deterministes contre les six bots ComputerDriver du projet Unity (abandon = rang 8).",
                     reinit="finish_previous")
    series = sorted({Path(p).name[len("mixed-"):-len(".csv")] for p in glob.glob(str(RESULTS / "mixed-*.csv"))
                     if Path(p).name.split("-")[1][:3] in ("sel", "val", "uni")
                     and not any(x in Path(p).name for x in (".sectors.", ".stops.", ".practice.", ".worker"))})
    table = wandb.Table(columns=["serie", "graine", "courses", "victoires", "podiums", "terminees", "rang_moyen", "chocs_par_course"])
    for s in series:
        rows = races(f"mixed-{s}.csv")
        if rows:
            m = summary(rows)
            table.add_data(s, rows[0]["seed"], *m.values())
    run.log({"resume_mesures": table})
    run.finish()


def upload_model(project):
    run = wandb.init(project=project, name="fichier-du-modele", job_type="model", reinit="finish_previous")
    manifest = load_json(ROOT / "Training" / "Models" / "model-manifest.json")
    art = wandb.Artifact("kart-ppo", type="model", metadata=manifest,
                         description="PPO model-free installe dans Assets/Resources/Kart.onnx")
    art.add_file(str(ROOT / "Assets" / "Resources" / "Kart.onnx"))
    art.add_file(str(ROOT / "Assets" / "Resources" / "KartProfile.json"))
    art.add_file(str(ROOT / "Training" / "Models" / "model-manifest.json"))
    report = ROOT / "Training" / "Reports" / "unified-ppo-20261201" / "README.md"
    if report.exists():
        art.add_file(str(report), name="rapport.md")
    run.log_artifact(art, aliases=["actif"])
    run.finish()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--project", default="mario-kart-ppo")
    parser.add_argument("--mesures", action="store_true", help="Ajouter aussi le tableau des courses de mesure")
    parser.add_argument("--force", action="store_true", help="Renvoyer meme les runs deja envoyes")
    args = parser.parse_args()
    os.environ.setdefault("WANDB_SILENT", "true")
    sent = set() if args.force else done()
    for name, (status, note) in TRAININGS.items():
        if name not in sent:
            upload_training(args.project, name, status, note)
            mark(name)
            print("envoye :", name)
    if "modele-actif" not in sent:
        upload_full_model(args.project)
        mark("modele-actif")
        print("envoye : modele-actif")
    # Mesures et modele : toujours renvoyes, ils changent apres chaque essai.
    # Par defaut seulement le PPO (courbes + modele) : la presentation ne montre pas les courses.
    if args.mesures:
        upload_evaluations(args.project)
    upload_model(args.project)
    print("termine")


if __name__ == "__main__":
    main()
