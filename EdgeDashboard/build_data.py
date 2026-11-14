"""
EdgePals - Edge Simulation Dashboard: data builder.

Reads the output of the game's Edge experiment runner (Unity: Tools > EdgePals > Edge > Run
Experiment), which lives in _TempPlanning/ExperimentResults/<timestamp>_<name>/, and writes
data.js for index.html.

    python build_data.py                 # newest experiment folder
    python build_data.py <folder>        # a specific one

Nothing here changes the game. The tasks come from REAL recorded EdgePals races; the edge
environment (Local / Edge 1 / Edge 2 / Cloud) is SIMULATED by the experiment runner.
"""
import csv
import glob
import json
import os
import sys

# Data quality: a few ActionEvent rows in the P14 output carry created_ms = 0 although they
# happen later in the race, so the simulator books the whole gap as "queue wait" (15-70 s).
# They are excluded from the replay and from the recomputed results, and counted openly.
ANOMALY_QUEUE_MS = 5000.0

HERE = os.path.dirname(os.path.abspath(__file__))
RESULTS = os.path.join(HERE, "..", "_TempPlanning", "ExperimentResults")
SEED = "1"  # the live replay uses one seed; the Results view uses all seeds from summary.csv

NODES = ["Local", "Edge1", "Edge2", "Cloud"]
RACE_NAMES = {
    "meadow_01": "Meadow Dash (Sunny Meadow)",
    "meadow_river_01": "Splash Ahead (Meadow to River)",
    "river_meadow_01": "Home by the Meadow (River to Meadow)",
}


def newest_folder():
    folders = [f for f in glob.glob(os.path.join(RESULTS, "*")) if os.path.isfile(os.path.join(f, "tasks.csv"))]
    if not folders:
        sys.exit("No experiment results found in " + RESULTS + ". Run the experiment in Unity first.")
    return max(folders, key=os.path.getmtime)


def run_key(strategy, weights):
    return strategy if weights in ("-", "") else strategy + "|" + weights


def num(value, scale):
    """Fixed-point integer (keeps data.js small); empty -> -1."""
    if value is None or value == "":
        return -1
    return int(round(float(value) * scale))


def main():
    folder = sys.argv[1] if len(sys.argv) > 1 else newest_folder()
    with open(os.path.join(folder, "config.json"), encoding="utf-8") as f:
        config = json.load(f)

    types = [t["type"] for t in config["tasks"]]
    type_index = {name: i for i, name in enumerate(types)}
    runs = {}  # (recording, key) -> columns
    stats = {}  # (key, seed) -> lists for the recomputed results (all seeds)
    anomalies = {}  # key -> count

    with open(os.path.join(folder, "tasks.csv"), encoding="utf-8") as f:
        for row in csv.DictReader(f):
            key_name = run_key(row["strategy"], row["weights"])
            if float(row["sim_queue_wait_ms"] or 0) > ANOMALY_QUEUE_MS:
                anomalies[key_name] = anomalies.get(key_name, 0) + 1
                continue

            for scope_seed in (row["seed"], "all"):
                st = stats.setdefault((key_name, scope_seed), {"resp": [], "miss": 0, "nodes": [0, 0, 0, 0]})
                st["resp"].append(float(row["sim_response_ms"]))
                st["miss"] += 0 if row["sim_deadline_met"] == "1" else 1
                st["nodes"][NODES.index(row["node"])] += 1

            if row["seed"] != SEED:
                continue
            key = (row["recording"], run_key(row["strategy"], row["weights"]))
            cols = runs.get(key)
            if cols is None:
                cols = runs[key] = {k: [] for k in
                                    ("t", "type", "mob", "node", "resp", "met", "lat", "bw", "load", "up", "queue", "proc", "s")}
            cols["t"].append(num(row["created_ms"], 1))
            cols["type"].append(type_index.get(row["task_type"], 0))
            racer = int(row["racer_id"])
            cols["mob"].append(racer if 0 <= racer <= 3 else 0)  # race-level tasks come from the host (Mobile 1)
            cols["node"].append(NODES.index(row["node"]))
            cols["resp"].append(num(row["sim_response_ms"], 10))
            cols["met"].append(1 if row["sim_deadline_met"] == "1" else 0)
            cols["lat"].append(num(row["sim_latency_ms"], 10))
            cols["bw"].append(num(row["sim_bandwidth_mbps"], 1))
            cols["load"].append(num(row["sim_load"], 1000))
            cols["up"].append(num(row["sim_upload_ms"], 10))
            cols["queue"].append(num(row["sim_queue_wait_ms"], 10))
            cols["proc"].append(num(row["sim_processing_ms"], 10))
            scores = [row.get("score_local"), row.get("score_edge1"), row.get("score_edge2"), row.get("score_cloud")]
            cols["s"].append([num(s, 1000) for s in scores] if any(s not in (None, "") for s in scores) else 0)

    # Time is stored as deltas (much smaller file).
    for cols in runs.values():
        order = sorted(range(len(cols["t"])), key=lambda i: cols["t"][i])
        for k in cols:
            cols[k] = [cols[k][i] for i in order]
        previous = 0
        deltas = []
        for t in cols["t"]:
            deltas.append(t - previous)
            previous = t
        cols["t"] = deltas

    # The runner's own summary (as recorded) ...
    recorded = []
    with open(os.path.join(folder, "summary.csv"), encoding="utf-8") as f:
        for row in csv.DictReader(f):
            recorded.append({k: row[k] for k in row})

    # ... and the same figures recomputed from tasks.csv without the anomalous rows.
    summary = []
    for (key_name, seed), st in sorted(stats.items()):
        resp = sorted(st["resp"])
        n = len(resp)
        strategy, _, weights = key_name.partition("|")
        summary.append({
            "scope": "all" if seed == "all" else "seed", "strategy": strategy, "weights": weights or "-", "seed": seed,
            "tasks": n,
            "sim_mean_response_ms": round(sum(resp) / n, 3),
            "sim_median_response_ms": round(resp[n // 2], 3),
            "sim_p95_response_ms": round(resp[min(n - 1, int(n * 0.95))], 3),
            "sim_deadline_miss_pct": round(st["miss"] / n * 100, 4),
            "share_local": st["nodes"][0] / n, "share_edge1": st["nodes"][1] / n,
            "share_edge2": st["nodes"][2] / n, "share_cloud": st["nodes"][3] / n,
        })

    data = {
        "source": os.path.basename(folder),
        "note": config.get("note", ""),
        "seed": int(SEED),
        "seeds": config.get("seeds", []),
        "alpha": config.get("alpha"), "beta": config.get("beta"), "gamma": config.get("gamma"),
        "taskTypes": config["tasks"],
        "nodes": config["nodes"],
        "races": [{"id": r["label"], "name": RACE_NAMES.get(r["label"], r["label"]), "events": r["events"]}
                  for r in config["recordings"]],
        "runs": {rec + "::" + key: cols for (rec, key), cols in runs.items()},
        "summary": summary,
        "recordedSummary": recorded,
        "anomalies": anomalies,
        "anomalyRule": "sim_queue_wait_ms > %d (creation time recorded as 0)" % ANOMALY_QUEUE_MS,
    }

    out = os.path.join(HERE, "data.js")
    with open(out, "w", encoding="utf-8") as f:
        f.write("// Generated by build_data.py from " + data["source"] + ". Do not edit by hand.\n")
        f.write("window.EDGE_DATA = ")
        json.dump(data, f, separators=(",", ":"))
        f.write(";\n")
    print("Wrote", out, round(os.path.getsize(out) / 1e6, 2), "MB from", os.path.basename(folder), "-", len(runs), "runs")


if __name__ == "__main__":
    main()
