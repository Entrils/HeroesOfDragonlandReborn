# Milestone 89 — Competitive map balance audit

**Map** `Assets/Scenes/DragonlandBattlefield.unity`. Measurements use the scene's saved NavMesh, static colliders, six legal spawn markers per team, and the match prefab's current balance and fortress definitions. Times are travel estimates at the player prefab's 5 m/s, without fighting, stamina actions, live opponents, or waiting at a blocked route. The independent ground grid uses NavMesh-tested links. For closed-gate checks it adds the actual gate box plus player clearance and the existing hostile spawn-zone restriction. Eye-height rays are 1.6 m above the sampled ground. They measure collider obstruction and do not model visual foliage or player spotting.

## Baseline and layout decision

The saved Battlefield at `1be8b09` was remeasured in Unity 6000.6.0f1 after the environment and particle updates. The route and anchor measurements reproduced the M89 baseline. The scene changes since that baseline are lighting, fog and sky settings. The current collider queries include the imported environment. Night fog runs from 24 m to 112 m, so a clear collider ray only establishes geometric exposure. It does not establish that the target is identifiable from a moving third-person camera.

The evidence supports retaining the current layout. The repeatable advantages trade sides under a 180-degree rotation, and the closed main gate leaves two legal sally routes on each side. Both teams have the same home-side reward budget. The fortress, NavMesh, camp positions and Borderwood biome layout were retained.

## Spawn, boss, and respawn

| Route or measure | Team A | Team B |
| --- | ---: | ---: |
| Spawn to center, baked polygon path, six markers | 8.62–9.34 s, mean 8.99 s | 8.65–10.38 s, mean 9.69 s |
| Spawn to center, independent 0.5 m ground grid | 8.92–9.57 s | 8.98–9.68 s |
| Spawn to center, individual grid times in marker order | 9.32, 9.42, 9.57, 8.92, 9.08, 9.40 s | 9.38, 9.48, 9.68, 8.98, 9.20, 9.52 s |
| Fastest routed approach via own north ridge end | 10.17 s | 8.77 s |
| Fastest routed approach via own south ridge end | 8.74 s | 10.09 s |
| Respawn marker to own King | 2.40–3.14 s | 2.37–3.11 s |
| Respawn marker to own main gate threshold | 2.30–2.92 s | 2.30–2.92 s |
| Level 1 opening death to center, best polygon route | 13.62 s | 13.65 s |
| Level 10 death at 20:00 to center, best polygon route | 30.62 s | 30.65 s |

The polygon-path mean favors A by 0.70 s. The independent half-metre grid reduces the paired marker difference to 0.06 to 0.12 s (mean 0.09 s in Team A's favor). Rotated routes via the ridge ends are comparable, so the polygon mean is not sufficient evidence to move either spawn. The center is the Boss Knight site. It spawns at 4:00 under Milestone 90 and has no straight eye-height line from any spawn marker. Both teams' best arrival is within 0.03 s, and the approach lanes rotate with team side. The current server profile gives both teams 5.00 s at opening level 1, 11.33 s at 10:00 and level 5, and 22.00 s at 20:00 and level 10. Both receive 3.00 s of protection. Defenders on either team can return to their King much sooner than a new attacker can travel there from center. The values in the older balance report describe an earlier configuration.

## Camps, rewards, and retreat

Camps are numbered in authored spawner order. Coordinates are world X/Z. Entries are the best estimate across the six spawn markers. Return columns run the route toward the nearest **own** marker for the indicated team. These are fallback route estimates and do not imply access through an opponent's protected spawn zone.

| Camp | X/Z | A arrival | B arrival | A return | B return | To center |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| C1 home | −33 / 18 | 4.34 | 14.20 | 4.34 | 14.20 | 8.09 |
| C2 home | −33 / −18 | 2.43 | 15.32 | 2.43 | 15.47 | 7.87 |
| C3 home | 33 / −18 | 14.19 | 4.33 | 14.19 | 4.33 | 8.01 |
| C4 home | 33 / 18 | 15.34 | 2.41 | 15.34 | 2.41 | 7.88 |
| C5 flank | −10 / 34 | 9.64 | 10.86 | 9.52 | 10.80 | 7.63 |
| C6 flank | −10 / −34 | 8.00 | 11.98 | 8.00 | 12.14 | 7.25 |
| C7 flank | 10 / −34 | 10.85 | 9.65 | 10.79 | 9.65 | 7.63 |
| C8 flank | 10 / 34 | 12.29 | 8.00 | 12.00 | 8.00 | 7.25 |
| C9 boss | 0 / 0 | 8.62 | 8.65 | 8.62 | 8.65 | 0.00 |
| C10 high | 0 / 18 | 8.76 | 7.57 | 8.76 | 7.57 | 3.60 |
| C11 high | 0 / −18 | 7.55 | 8.74 | 7.55 | 8.89 | 3.60 |

| Camp class | Sites | First spawn | XP per eligible winner, early / mid / late | Repeat, early and mid / late | Chest draws per clear |
| --- | ---: | ---: | ---: | ---: | ---: |
| Home | 4 | 0 s | 22 / 22 / 22 | 75 / 75 s | 1 |
| Flank | 4 | 0 s | 42 / 49 / 63 | 105 / 90 s | 1–2 |
| High | 2 | 150 s | 74 / 94 / 111 | 165 / 120 s | 2–3 |
| Boss | 1 | 240 s | — / 144 / 144 | 300 / 300 s | 3 |

See [PvPvE Economy Balance](PvPvEEconomyBalance.md) for phase timings, difficulty, loot quality, combat and objective rewards.

**Safe farming.** Home camps C2 and C4 are the safest measured opening farm routes. The owner arrives or retreats in roughly 2.4 s, the other side takes over 15 s from spawn, and no other camp has a direct surveyed eye-height line to them. C1 and C3 have the same cover pattern and a 4.3 s fallback. These camps are outside the protected zone. Each pays 22 XP per clear with a 75 s respawn, giving each pair a timer-only ceiling of about 35 XP/min per eligible contributor. The audit found strong early cover on both sides without a corresponding concentration of high-tier rewards.

**Fast rotations.** The two outer lanes are the best measured farm circuits. The north and south same-edge flank crossings both measure 4.00 s. Its nearest high camp adds 3.78–4.06 s, then the boss is 3.60 s away. The home-to-flank connection is 7.20–7.24 s. Rotating from one team's north flank farm to the same team's south flank farm takes 13.73 s. The matrix below records all 55 pairs in ascending camp order. The NavMesh polygon solver may produce slightly different times in reverse, as seen in the spawn/return table.

**Team-specific edges.** Team A reaches southern high camp C11 about 1.19 s earlier from spawn. Team B reaches northern high camp C10 about 1.19 s earlier. Their closest home retreats differ by 0.02 s. Neither team has a denser home farm or a materially faster best boss route.

### Camp-to-camp travel in seconds

| From | C1 | C2 | C3 | C4 | C5 | C6 | C7 | C8 | C9 | C10 | C11 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| C1 | — | 7.22 | 15.94 | 13.42 | 7.21 | 12.31 | 14.76 | 9.88 | 8.09 | 6.82 | 10.99 |
| C2 | — | — | 13.44 | 15.75 | 12.33 | 7.24 | 10.09 | 14.91 | 7.87 | 11.19 | 6.79 |
| C3 | — | — | — | 7.21 | 14.70 | 9.90 | 7.20 | 12.33 | 8.01 | 10.94 | 6.83 |
| C4 | — | — | — | — | 10.06 | 13.88 | 11.41 | 7.20 | 7.88 | 6.77 | 10.64 |
| C5 | — | — | — | — | — | 13.73 | 14.83 | 4.00 | 7.63 | 4.06 | 11.23 |
| C6 | — | — | — | — | — | — | 4.00 | 14.50 | 7.25 | 10.83 | 3.78 |
| C7 | — | — | — | — | — | — | — | 13.73 | 7.63 | 11.23 | 4.06 |
| C8 | — | — | — | — | — | — | — | — | 7.25 | 3.78 | 10.83 |
| C9 | — | — | — | — | — | — | — | — | — | 3.60 | 3.60 |
| C10 | — | — | — | — | — | — | — | — | — | — | 7.20 |
| C11 | — | — | — | — | — | — | — | — | — | — | — |

## Fortress approaches, sightlines, and low-use ground

| Attacked fortress / route | Center to entrance | Entrance to King, baked route | Static opening | Defender's best return to entrance |
| --- | ---: | ---: | ---: | ---: |
| A main | 7.59 s | 3.24 s | 5.90 m | 2.30 s |
| A north sally | 7.37 s | 2.00 s | 6.00 m | 3.24 s |
| A south sally | 7.19 s | 4.19 s | 6.00 m | 1.47 s |
| B main | 7.66 s | 3.26 s | 5.90 m | 2.30 s |
| B south sally | 7.33 s | 1.99 s | 6.00 m | 3.24 s |
| B north sally | 7.21 s | 4.18 s | 6.00 m | 1.47 s |

The spawned gate is 5.80 m wide across the 5.90 m main opening and seals that approach for a player capsule. The King-side sally is the dominant measured way around a closed main gate. From center, the baked approach to that opening plus the legal grid leg to the King totals about 9.50 s against A and 9.46 s against B. The spawn-side alternatives total about 11.65 s and 11.67 s. These two-leg estimates exclude defenders, combat and time spent breaching.

The shortest baked route from the spawn-side sally to the King crosses the protected footprint. Applying the hostile spawn restriction brings the legal leg to 4.46 s for attackers on either side. Both King-side legs take 2.13 s. A coarser 1 m grid missed some of the fast route on Team B.

| Defender retreat with own gate closed | A center to own spawn | B center to own spawn | Final leg to own spawn |
| --- | ---: | ---: | ---: |
| Spawn-side sally (A south / B north) | 8.98 s | 9.04 s | 1.53 s both teams |
| King-side sally (A north / B south) | 11.39 s | 11.33 s | 3.53 s both teams |

The spawn-side sally saves about 2.3 to 2.4 s on the full retreat to a protected marker. Both routes were measured toward the defending team's own markers on the half-metre grid with the main gate blocked.

**Sightlines and chokes.** From center the two high camps are visible along the north/south axis. Each high camp also sees the two outer camps on its edge. The low camp anchors see none of the other camp anchors. All six fortress openings and the four surveyed ridge ends lose a direct view of center. The ridge-end spans measured 8 m on each mirrored lane with the same capped lateral ray. Those bends concentrate entry into the center, with an exit on either side, and can break sight on retreat. C10 and C11 also see each other through the center, so a retreat along the center axis stays exposed geometrically. The ridge bends offer two ways to break that line. A bypass exists around either sealed main gate. The audit found no single mandatory map-wide choke, although a team committed to the main entrance must breach it or rotate.

**Dead zones.** A 3 m ground-plane sweep found 717 sampled walkable points, all connected to center on the baked NavMesh. Seventy-four (10.3%) are more than 18 m from any camp or King, concentrated along outer corners and between the central ridges and fortress fronts. These are low-reward walking areas and covered rotation space. The sample cannot rule out smaller inaccessible pockets or evaluate combat pressure around the edges.

## Bot evidence and reproduction

Before the Milestone 90 reward changes, the local Fusion simulation admitted three server-owned bots per team (seed 89). At the 235 s wall-clock limit, the match had reached 232.03 s of Playing time without a King kill. Team A breached B's main gate at wall time 62.45 s. Team B breached A's at 93.12 s. At 2:05 on the match clock, the central Boss Knight was alive at the center anchor. The run did not record a boss kill.

The bots cleared 19 camps and claimed all 49 item units (25 for A, 24 for B). Team A recorded five PvP kills and Team B recorded six. Diagnostics recorded one stall on the northern flank near C5. This run establishes that both main gates were breached and the central boss spawned. The breach timing difference in one run does not establish a route advantage or win-rate difference. No gameplay errors, network errors, invalid inventories or duplicate loot claims were recorded in this run.

The stock rendered run and two diagnostic retries stopped at match start when Unity rejected the vertex stride on the Scout jerkin and shirt cosmetic meshes. For the gameplay sample, those two renderers were disabled in memory and restored before exiting Play Mode. The navigation, combat and reward systems used their normal configuration. This sample provides no evidence about rendered visibility or performance. The Scout rendering issue still reproduces without the workaround.

Raw static measurements are in `Builds/M89-current-audit.txt`. The current bot run's `summary.json` and `events.jsonl` are under `Builds/M89-Current-Bots-GameplayOnly`. Human 3v3 timing under pressure, live defense of both sallies and night visibility across the two approaches still need playtest coverage.

In Unity Edit Mode, open only Dragonland Battlefield and run **Heroes of Dragonland → Map → Measure Competitive Battlefield**. It prints spawn samples, camp rewards and the upper-triangle travel matrix, occlusion checks, approach widths, closed-gate approaches and retreats, and low-density samples. Results distinguish baked polygon paths from sampled-grid routes.
