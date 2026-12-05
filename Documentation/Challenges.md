# Milestone 95 Challenges

Open **Player profile → Challenges** to see progress, rewards, and the number of completed rounds left in each window.

| Cadence | Goal | Account XP | Cosmetic currency | Cosmetic reward |
| --- | --- | ---: | ---: | --- |
| Daily-style | Clear 5 camps | 35 | 10 | |
| Daily-style | Assist allies 4 times | 30 | 10 | |
| Weekly-style | Win 2 matches | 80 | 20 | |
| Weekly-style | Kill 10 enemy players | 90 | 25 | |
| Weekly-style | Deal damage with 3 weapon types | 80 | 20 | Trail Mark emblem |
| Long-term | Defeat the neutral boss | 70 | 25 | |
| Long-term | Kill the enemy King | 90 | 30 | |

Daily-style windows cover three completed rounds, and weekly-style windows cover ten. The next accepted receipt starts the new window and counts toward it. Long-term goals reward once per profile. Rewards apply automatically with the completed-round receipt. Cosmetic currency is an unspendable development counter.

The match server supplies wins, kills, assists and objective credit. Weapon variety comes from server-resolved hits that remove health using a sword, greatsword, spear, staff or bow. Weapon types are counted once per window across completed rounds. Aborted rounds have no receipt and do not advance a window.

[Challenges.asset](../Assets/Game/Data/Resources/Dragonland/Challenges.asset) defines the window sizes, progress targets and rewards. Use a stable ID for each goal. Use a new ID when changing the meaning of a goal so existing progress cannot transfer to a different metric. The local development profile saves challenge progress, receipts, and cosmetic rewards together.
