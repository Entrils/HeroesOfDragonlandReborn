"""Summarize flushed M52 evidence; never converts timeouts into successful matches."""
import collections
import json
import math
import pathlib
import sys

directory = pathlib.Path(sys.argv[1])
summary = json.loads((directory / "summary.json").read_text(encoding="utf-8-sig"))
def position(record):
    try:
        coords = tuple(map(float, record["position"].strip("()").split(",")))
        return coords if len(coords) == 3 else None
    except (ValueError, KeyError, AttributeError):
        return None


actors = {}
stalls = []
pending = {}
events = collections.Counter()
attempt = 0
rounds = []
economy = []
collecting = False
with (directory / "events.jsonl").open(encoding="utf-8-sig") as stream:
    for line in stream:
        try:
            record = json.loads(line)
        except json.JSONDecodeError:
            events["incomplete-json-line"] += 1
            continue
        kind = record["kind"]
        events[kind] += 1
        if kind == "round-start":
            pending.clear()
            attempt += 1
            collecting = True
            samples = {}
            next_checkpoint = 60
        if kind == "round-summary":
            pending.clear()
            rounds.append(record)
            collecting = False
        # Ignore the fresh lobby avatars spawned during round cleanup.
        if collecting and kind == "actor-sample" and "gold" in record and record["playingSeconds"] > 0:
            samples[record["actor"]] = record
            if len(samples) == 6 and all(row["playingSeconds"] >= next_checkpoint for row in samples.values()):
                snapshot = {"attempt": attempt, "seconds": next_checkpoint}
                for side in ("TeamA", "TeamB"):
                    members = [row for row in samples.values() if row["team"] == side]
                    snapshot[side] = {field: sum(row[field] for row in members)
                                      for field in ("gold", "equippedSlots", "bagResale")}
                snapshot["goldGap"] = abs(snapshot["TeamA"]["gold"] - snapshot["TeamB"]["gold"])
                economy.append(snapshot)
                next_checkpoint += 60
        if record.get("actor"):
            key = f"attempt-{attempt}/{record['actor']}"
            actor = actors.setdefault(key, {"team": record.get("team"), "kills": 0, "deaths": 0, "stuck": 0, "highest_level": 1})
            # Only count movement observed before death in this same round.
            # A position sample cannot prove the original objective was reached.
            if collecting and key in pending and kind in ("actor-sample", "death", "stuck-ai"):
                stall = pending[key]
                point = position(record)
                if kind == "death":
                    stall["outcome"] = "died"
                elif kind == "stuck-ai":
                    stall["outcome"] = "new-stall"
                elif point and stall["position"] and math.dist(point, stall["position"]) > 1:
                    stall["outcome"] = "moved-over-1m"
                if stall["outcome"] != "unresolved":
                    stall["secondsAfterAlert"] = round(record["playingSeconds"] - stall["at"], 2)
                    del pending[key]
            if kind == "kill":
                actor["kills"] += 1
            elif kind == "death":
                actor["deaths"] += 1
            elif kind == "stuck-ai":
                actor["stuck"] += 1
                if collecting:
                    pending[key] = {"actor": key, "team": record.get("team"), "at": record["playingSeconds"],
                                    "goal": record.get("goal"), "position": position(record),
                                    "route": record.get("message"), "outcome": "unresolved"}
                    stalls.append(pending[key])
            elif kind == "level":
                actor["highest_level"] = max(actor["highest_level"], int(record["message"]))
teams = {}
for actor in actors.values():
    team = teams.setdefault(actor["team"], {"kills": 0, "deaths": 0, "stuck": 0, "highest_level": 1})
    for field in ("kills", "deaths", "stuck"):
        team[field] += actor[field]
    team["highest_level"] = max(team["highest_level"], actor["highest_level"])
result = {"summary": summary, "events": dict(events), "rounds": rounds, "actors": actors, "teams": teams, "stalls": stalls, "economy": economy,
          "scope": "Local single-runner evidence only; timeouts/interruption are failures."}
(directory / "analysis.json").write_text(json.dumps(result, indent=2), encoding="utf-8")
print(json.dumps({"status": summary["message"], "seconds": summary["seconds"], "counters": summary["counters"],
                  "events": dict(events), "teams": teams, "stalls": stalls, "economy": economy}, indent=2))
