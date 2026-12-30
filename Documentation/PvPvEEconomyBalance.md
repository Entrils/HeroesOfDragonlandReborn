# Milestone 90 PvPvE Economy Balance

[M116](Milestone116.md) adds round gold. [M118](Milestone118.md) sets the current rewards and shop prices. Gold rewards are independent of XP scaling. Camp gold follows personal chest eligibility.

[MatchBalance.asset](../Assets/Game/Data/Battlefield/MatchBalance.asset) owns the Battlefield economy. Early game runs until 4:00, mid game from 4:00 to 10:00, and late game from 10:00 onward. Base enemy stats and weighted item pools live in their existing enemy definitions and loot table assets.

| Activity | Early | Mid | Late |
| --- | ---: | ---: | ---: |
| Home camp XP per eligible contributor | 22 | 22 | 22 |
| Flank camp XP per eligible contributor | 42 | 49 | 63 |
| High camp XP per eligible contributor | 74 after 2:30 | 94 | 111 |
| Warden camp XP per eligible contributor | — | 144 | 144 |
| Warden kill XP / shared assist pool | — | 30 / 15 | 30 / 15 |
| Player kill XP / shared assist pool | 40 / 20 | 60 / 30 | 80 / 40 |
| Fortress guard kill XP / shared assist pool | 12 / 6 | 18 / 9 | 24 / 12 |
| Fortress gate breach XP / shared assist pool | 24 / 12 | 36 / 18 | 48 / 24 |
| Enemy King defeated | Round win | Round win | Round win |

| Camp and loot tuning | Early | Mid | Late |
| --- | ---: | ---: | ---: |
| Regular camp health at spawn | 100% | 110% | 120% |
| Regular loot weights above each camp's base tier | 55% | 80% | 100% |
| Home / flank / high chest draws | 1 / 1–2 / 2–3 | 1 / 1–2 / 2–3 | 1 / 1–2 / 2–3 |
| Warden Reliquary draws | — | 3 | 3 |
| Home / flank / high respawn after clear | 75 / 105 / 165 s | 75 / 105 / 165 s | 75 / 90 / 120 s |
| Warden respawn after clear | — | 300 s | 300 s |

- **Loot quality.** The lowest enabled tier keeps its full weight. Home camps start at Common, flank camps at Uncommon and high camps at Rare. Quivers use the same phase adjustment on a separate draw. See [M111](Milestone111.md) for the resulting probabilities.
- **Camps.** Home camps offer low-risk income. Higher tiers add tougher enemy groups, higher XP, and more draws. Health uses the phase at spawn, while camp XP, loot weights, and the next respawn timer use the phase at clear. Loot stays contested. Camp XP goes to nearby surviving contributors from the team that did more damage, with up to 50% extra camp XP for a trailing team.
- **Warden.** The former 360–540 clear XP and 100 kill XP concentrated too much value in one encounter. The 1,800 HP boss now appears at 4:00, pays 144 clear XP and 30 kill XP, and drops three Epic or Legendary draws. Later flank and high camps give teams repeatable alternatives while the Warden is alive or on cooldown.
- **PvP.** Early kill and assist XP are lower than the former 60/30. Late PvP pays more as longer respawns create siege opportunities. The 60-second repeat-victim cooldown applies independently to each killer or assistant. Assist XP is one pool divided among qualifying assistants.
- **Fortress and King.** A main gate breach pays once per gate per round, opens the main approach and exposes that fortress's King to attacks. The marked side passages admit the defending team. Fortress guards pay on defeat. Killing the enemy King wins the round with zero session XP. The Warden has no role in unlocking fortress access or victory.

These are initial tuning values. Competitive playtests should measure earned XP per minute by activity, first-clear level and gear leads, and how often teams win after skipping the Warden.
