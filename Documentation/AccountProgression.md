# Milestone 94 Account Progression

The player profile displays account XP, account level, and the next unlock. Use **Cosmetic collection** to equip earned banners, emblems, and titles. Equipped titles appear on the local profile.

The [Account Progression asset](../Assets/Game/Data/Resources/Dragonland/AccountProgression.asset) defines awards and milestones. Account XP is credited once when the local profile accepts a completed round's server receipt. Aborted rounds have no completion receipt. Existing profiles start this track at level 1 with 0 account XP and retain their existing achievements, cosmetic ownership, and match history.

| Completed-round source | Account XP | Rewarded per round |
| --- | ---: | ---: |
| Complete the round | 80 | 1 |
| Win | 35 | 1 |
| Credited camp clear | 5 | 8 |
| Credited boss kill | 30 | 2 |
| Credited King kill | 20 | 1 |

| Account level | Total XP | Unlock |
| --- | ---: | --- |
| 1 | 0 | Starter collection |
| 2 | 150 | Borderwood Standard banner |
| 3 | 400 | Twin Flame emblem |
| 4 | 720 | Borderwood Scout title |
| 5 | 1,100 | Wintersteel Armor skin |
| 6 | 1,600 | Ash Scout appearance |
| 7 | 2,250 | Crown profile icon |
| 8 | 3,000 | Dragonland Vanguard title |

Account XP and cosmetic entitlements live in the local profile. Match levels, attributes, inventory, and skill points belong to the current session. Round combat measurements and session XP and level summaries stay in round results and development telemetry. Account unlocks only affect presentation.
