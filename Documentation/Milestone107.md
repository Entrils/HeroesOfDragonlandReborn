# M107 · Enemy tactics and attack warnings

## What changed

| Enemy | Behaviour | Player response |
| --- | --- | --- |
| Wolf | Wolves acquiring the same target alternate sides, cut across a flank and accelerate into bite range. They circle during recovery. | Keep an escape route between the two approaches. The bite still needs its own windup. |
| Bear | At 3.5–6 m the bear signals a straight charge for 0.6 s. The arrow shows the committed endpoint. The attack that follows has its own 1.1 s windup and a 120° sector. | Sidestep the arrow, then leave the sector. The charge itself deals no damage. |
| Knight | A successful guard can lead to a counterthrust. An uncontested guard leads to a cleave and a faster thrust, followed by a longer recovery. | Parry the windup or break contact before the second strike. A full pair retains two normal attack intervals. |
| Archer | Retreat starts below 70% of preferred distance and stops at 95% or after 1.6 s. The archer tries both sides and can shoot when cornered. | Close the gap during recovery or dodge the committed arrow. |
| Mage | The caster seeks another firing angle behind cover or between casts. The violet line shows the committed shot until release. | Move across the line or put cover in the way. Mana and projectile travel still apply. |
| Stone Warden | A close ring fills during the phase change. The HUD previews the opening move from the second attack set. During windup a bright front travels towards the fixed outer boundary. | The outer boundary marks the actual area. Leave it before the inner line reaches it. |

## Simulation and presentation

EnemyBrain keeps the simulation clock and authority checks. EnemyCombatTactics chooses movement and strike patterns. Tactical paths must stay inside the spawn leash. EnemyMeleeAttack validates each strike and projectile. EnemyDefinition assets retain their existing damage, stamina, mana and attack data.

NetworkEnemy replicates RushOffset during the bear warning. The knight uses the existing AttackIndex to select cleave or thrust. The other warning shapes use the replicated attack origin, aim, time and phase. Use the same build on all peers because the network state layout changed.

## Regression checks

Run the enemy and neutral boss validations in DragonlandBattlefield Play Mode. The enemy fixture builds a temporary NavMesh and exercises target acquisition, both flanks, charge commitment, interruption, leash return, guard, combo timing, ranged movement and cover.

Run the following checks on a Windows Development build from the repository root.

```powershell
./Tests/Standalone/RunPlaytestFeature.ps1 -Feature Ranged -Executable Builds/M107/Dragonland.exe
./Tests/Standalone/RunPlaytestFeature.ps1 -Feature Boss -Executable Builds/M107/Dragonland.exe
./Tests/Standalone/RunBattlefield.ps1 -Executable Builds/M107/Dragonland.exe
```

The network probes check the mage warning direction and boss phase ring on the host and observer. Inspect contrast against terrain and the readability of overlapping attacks in a rendered match.
