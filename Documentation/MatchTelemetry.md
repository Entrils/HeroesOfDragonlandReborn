# Milestone 91 Match Telemetry

The authoritative match server automatically records rounds in the Unity Editor and development builds. Each completed or gracefully aborted round writes one schema-versioned JSON file to `Application.persistentDataPath/MatchTelemetry`. Accelerated M119 soak runs write to `<report-directory>/MatchTelemetry` instead. Copy the JSON files to export them. Launch with `-no-match-telemetry` to disable collection.

| Report section | What it records |
| --- | --- |
| Match | Round ordinal, playing duration, winning team, completion or abort, and end reason. Current rules end a completed round on a King defeat and have no team surrender mechanic. Empty matches, insufficient starting players, failed setup, and session shutdown are reported as aborts when no King was defeated. |
| Players | Round-local player number, team, bot flag, kills, deaths, assists, total health damage dealt, PvP damage, damage taken, effective healing, XP earned, and highest level. Level increases appear on the timeline. |
| M119 pacing | `firstPlayerHitSeconds` records the first confirmed loss of health to an opposing player. `firstContestedSpawnSeconds` records the first contested camp spawn. Both use the playing clock and remain −1 if absent. Older reports lack these fields. |
| M118 gold | Player totals use `goldEarned` for credited camp and PvP payouts, `goldSpent` for purchases and `goldFromSales` for resale proceeds. Starting balances are excluded. Frequencies group `GoldEarned` by source and `GoldSpent` / `GoldResold` by item ID. Units are gold and actions are successful transactions or payouts. Older reports lack these fields. |
| World | Actual camp clears, chest claims, boss attempts and boss kills. Camp events include tier, round-local site, spawn cycle, match time, and time since spawn and first hit. A boss attempt starts on the first confirmed damage from each team in a pull. A boss leash reset allows another attempt. |
| Fortress | First confirmed attack on a gate, guard or King, first gate and King hit times, gate breach time, and gate and King damage totals for each defending team. |
| Items and skills | Committed item grants, new equips, successful potion uses, skill ranks picked, skill activations, and ability starts and releases. Each entry gives the number of actions, units and unique players for an authored content identifier. Divide unique pickers by the report's player count to compare pick rates. |

Times are seconds since the round became playable. A timing value of `-1` means the event did not occur or no corresponding starting time was observed. Player and camp site numbers start over each round. The timeline is bounded at 16,384 events per round and reports any events beyond that limit in `droppedTimelineEvents`. Aggregate totals continue counting.

The reports use authored item IDs and skill and ability asset names. They contain no account, profile, connection, network object or device identifiers, names, chat, absolute timestamps, or positions. The random filename is generated independently for each report. Collection does not send data over the network. A hard crash or force-quit can lose the current in-memory round.

`IMatchTelemetrySink` accepts the anonymous report. The default `LocalMatchTelemetrySink` stages JSON and renames it into place on success. A future backend can implement the same contract and be wired at `NetworkMatch.BeginTelemetry` without changing the gameplay event producers.
