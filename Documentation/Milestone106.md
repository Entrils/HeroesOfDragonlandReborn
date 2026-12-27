# M106 · Combat feel and character motion

## What to try

In Training Grounds equip a sword and shield. Run into a light attack, hold block while strafing around a locked target, then roll. The legs should keep moving when a hit lands. A roll, stagger or death cancels the previous pose hold. Compare a heavy greataxe strike with a spear thrust on a vulnerable enemy. The axe traces a descending cut and the spear leaves a narrow line.

**Display → Camera shake** controls the strength of the local camera kick. At 0% the incoming direction indicator and controller vibration still work. The profile stores the reduction so older profiles start at full strength. The effect offsets the view matrix only during rendering. Aim, movement and the follow target keep their original coordinates.

## Tuning

[CombatFeedbackProfiles.asset](../Assets/Game/Data/Resources/Dragonland/CombatFeedbackProfiles.asset) controls the contact pose, follow-through, trail, sound, recoil and camera pulse. The following values apply before heavy and execution multipliers.

| Weapon | Pose hold | Trail width |
| --- | ---: | ---: |
| Sword | 35 ms | 7.5 cm |
| Greatsword | 65 ms | 11 cm |
| Greataxe | 72 ms | 12.5 cm |
| Spear | 32 ms | 4.6 cm |
| Staff melee | 41 ms | 6.5 cm |
| Bow and magic | 0 ms | — |

Block, parry and guard break take priority. The hold caps at 85 ms. The attack resamples its accepted phase on release. The authority still resolves damage, active windows and executions. The existing impact RPC carries the greataxe flag while the weapon stays in the greatsword group for challenges. The trail follows Socket_Tip when present and falls back to mesh bounds.

Both player controllers use StrideRate on the two ground blend trees. The reference speeds are 5 m/s forward and 2 m/s sideways or backward. Cadence rises up to 1.6× above those speeds. This reduces sliding at speed without enabling root motion. Animation clips and terrain foot placement remain unchanged.

## Regression checks

- In DragonlandBattlefield Play Mode run CharacterAnimationValidation.StartScout(), WeaponMovesetValidation.Start() and VisibleEquipmentValidation.Start(). Check their Status values after playback.
- Run CombatFeedbackNetworkValidation.Run() with no active session. Check the authoritative contact and pooled effect. Check AdvancedDefenseValidation and FinishingBlowValidation for interruption and execution rules.
- In TrainingGrounds compare 0%, 50% and 100% camera strength on the same hit. Verify the equipped weapon, shield, roll duration, lock state and hit reaction on Trainee.
- Run Tools/sync_localization.py --check and both ArtPipeline checks for weapon arts and impact patterns. Run the standalone menu and battlefield checks on a fresh build.
