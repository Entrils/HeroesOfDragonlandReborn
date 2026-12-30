"""Validate six-bot match reports and compare a ten-game series with M119."""
import argparse
from collections import Counter, defaultdict
import json
from pathlib import Path
from statistics import mean


def require(condition, message):
    if not condition:
        raise ValueError(message)


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def load_series(folder, current):
    summary = read(folder / "summary.json")
    stats = summary["counters"]
    require(summary["message"].startswith("Stopped: requested matches exhausted"), folder)
    errors = ("failed", "exceptions", "invalidInventories", "duplicateLoot", "networkErrors", "droppedLogs")
    require(not any(stats[key] for key in errors), f"Invalid simulation in {folder}: {stats}")
    reports = sorted(map(read, (folder / "MatchTelemetry").glob("round-*.json")), key=lambda r: r["roundNumber"])
    require(len(reports) == stats["started"] == stats["completed"] == stats["resets"], folder)
    builds = defaultdict(dict)
    if current:
        with (folder / "events.jsonl").open(encoding="utf-8-sig") as events:
            for line in events:
                if '"bot-build"' not in line:
                    continue
                event = json.loads(line)
                actors = builds[event["round"]]
                actor = event["actor"]
                require(actor not in actors, f"Duplicate build {actor} in {folder}")
                actors[actor] = dict(field.split("=", 1) for field in event["message"].split())
        require(set(builds) == {r["roundNumber"] for r in reports}, f"Missing build records in {folder}")
    rows = []
    for report in reports:
        number = report["roundNumber"]
        name = f"{folder.name}/{number}"
        players = report["players"]
        require(report["endReason"] == "KingDefeated" and all(p["bot"] for p in players)
                and Counter(p["team"] for p in players) == {"TeamA": 3, "TeamB": 3}, name)
        row = dict(seconds=report["durationSeconds"], pvp=report["firstPlayerHitSeconds"],
                   breach=min(f["gateBreachSeconds"] for f in report["fortress"] if f["gateBreachSeconds"] >= 0))
        require(row["pvp"] >= 0 and abs(report["firstContestedSpawnSeconds"] - 240) < .1, name)
        for key in ("goldEarned", "goldSpent", "goldFromSales", "kills"):
            row[key] = sum(p[key] for p in players)
        for kind, field, key in (("GoldSpent", "goldSpent", "purchases"), ("GoldResold", "goldFromSales", "sales")):
            entries = [f for f in report["frequencies"] if f["kind"] == kind]
            require(sum(f["units"] for f in entries) == row[field], f"{name} {field} mismatch")
            row[key] = sum(f["actions"] for f in entries)
        if current:
            actors = builds[number].values()
            require(Counter(a["role"] for a in actors) == {"Vanguard": 2, "Archer": 2, "Battlemage": 2}, name)
            for key in ("purchases", "sales", "attributes", "skills", "adaptations", "counters", "potions", "tactics", "regroups"):
                total = sum(int(a[key]) for a in actors)
                require(total == row.get(key, total), f"{name} {key} mismatch")
                row[key] = total
            require(all(p["goldSpent"] > 0 for p in players), f"Bot never bought anything in {name}")
            # M118 and M119 both start each participant with 100 gold.
            require(all(p["goldSpent"] <= 100 + p["goldEarned"] + p["goldFromSales"] for p in players),
                    f"Overdrawn wallet in {name}")
            row["balance"] = 600 + row["goldEarned"] + row["goldFromSales"] - row["goldSpent"]
            row["bows"] = sum(a["weapon"] == "Bow" for a in actors if a["role"] == "Archer")
            row["staves"] = sum(a["weapon"] == "Staff" for a in actors if a["role"] == "Battlemage")
        row["target"] = 900 <= row["seconds"] <= 1500 and 420 <= row["breach"] <= 720 and 60 <= row["pvp"] <= 180
        print(name, report["winningTeam"], " ".join(f"{key}={value:.2f}" for key, value in row.items()))
        rows.append(row)
    return rows, stats


def summarize(label, folders, expected, current):
    require(len(set(d.resolve() for d in folders)) == len(folders), "Duplicate report folder")
    rounds, totals = [], Counter()
    for folder in folders:
        rows, stats = load_series(folder, current)
        rounds.extend(rows)
        totals["highestLevel"] = max(totals["highestLevel"], stats["highestLevel"])
        totals.update({k: v for k, v in stats.items() if k != "highestLevel"})
    require(len(rounds) == expected, f"{label} needs {expected} finished rounds")
    if current:
        for key in ("sales", "skills", "attributes", "counters", "potions", "tactics", "regroups", "bows", "staves"):
            require(any(row[key] > 0 for row in rounds), f"No evidence for {key}")
    print(label, "means", " ".join(f"{k}={mean(r[k] for r in rounds):.2f}" for k in rounds[0]))
    print(label, "totals", " ".join(f"{k}={sum(r[k] for r in rounds)}" for k in rounds[0]))
    print(label, "simulation", dict(totals))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("reports", type=Path, nargs="+")
    parser.add_argument("--baseline", type=Path, help="M119 final three-game Siege report")
    args = parser.parse_args()
    if args.baseline:
        summarize("M119", [args.baseline], 3, False)
    summarize("M123", args.reports, 10, True)
