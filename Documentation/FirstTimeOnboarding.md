# Training Grounds

Choose **Training grounds** from the main menu. The 27 objectives run offline. Training uses the profile's character appearance, controls, language and audio levels. The wallet, equipment, levels and skill ranks belong to this run only.

| Stage | What to practice |
| --- | --- |
| 1–5 · Courtyard | Reach the marker, rotate the camera, jump and land, acquire a dummy and switch to the second one. |
| 6–11 · Sparring | Land light and heavy strikes, roll, block a real attack, time a parry and recover stamina. The cue uses the configured parry window. |
| 12–13 · Fire | Open skills, learn Fire Projectile and use the actual skill hotkey. Stay still until the projectile is released. |
| 14–18 · Equipment | Pull the lever, take the sword, inspect the bag, equip the sword and use its weapon art. |
| 19–21 · Base | Open the shop inside the training base, buy a Watchtower Scroll, assign it from the bag and use the quick slot to reach the blue tower. |
| 22–25 · Camp | Defeat the Timber Wolf, take loot, spend a skill point and confirm a specialization or spend the rest on regular talents. |
| 26–27 · Siege | Break the gate and defeat the enemy King. Return home from the victory screen. |

The default keys are Q/E to cycle targets, K for skills, 3 for Fire Projectile, I for the bag, 6 for the weapon art, B for the shop, F6 to assign the scroll and G to use it. The HUD follows saved bindings. Escape closes an open panel or pauses the arena. Only victory sets `TutorialCompleted`. Confirming an early exit records the skip separately. The course can be replayed from the menu.

## Offline rules

The training base includes the spawn and the supply chest. The wallet uses `MatchBalance.asset`. The current starting balance is 100 gold. The scroll costs 40 via `BaseShop.Trade`. Clearing the camp adds the Tier 1 reward of 50 once before pickup. The training watchtower is a fixed friendly destination with one safe landing pad. Combat between teams, tower destruction, competing loot claims and network matchmaking belong to the battlefield.

Training uses the battlefield's `GameplayHudView`, `InventoryEquipmentPresenter`, `InventoryEquipmentView`, `SessionSkillsPanel` and 21-node `SessionSkillTree`. K and I work from the first step. B opens the full catalog only on base. The windows block gameplay input while the simulation continues. The actual pause menu freezes time. A local inventory session uses the avatar's bag, equipment, four quick slots and wallet. The online presenters still use Fusion requests. Chests keep a single `PersonalLoot` roll across close and reopen and support taking one stack or all remaining items atomically.

The course observes the player's choices. Fire Projectile and Mana Reserve meet the two-point Magic requirement for Arcanist. A training-only XP bonus unlocks level 4 for specialization. Spending the first point elsewhere can yield another practice level. If a trainee discards the required sword or spends the scroll money, the pause menu offers **Training supplies** during the relevant lesson. This restores only the missing sword or the shortfall for one scroll. Normal match rewards and thresholds are unchanged.

The shop currently lists 119 offers from 301 items with the tower standing. Search, filters, favorites, resale confirmation, equipment requirements and quick assignment all use the shared windows. Consumables use local timers in the offline arena. Deployables share placement checks and visuals with the battlefield. Support effects apply to the trainee and bombs can affect camp enemies. The training arena has no opposing players to expose with a scout totem.

## Maintenance and verification

**Dragonland → Setup → Refresh Training Course** updates the existing scene's tree, balance, base, tower scroll, audio and scenery references. **Refresh Training Presentation** is the separate Scout and camp visual installer. The course generates its decorative walls at runtime and retains the original gate blockers and baked navigation. Avoid regenerating the entire scene to refresh references.

Run these in order with a fresh Windows Development player and an isolated test profile supplied by the scripts.

```powershell
$player = "Builds/Demo-0.2.0/Development/Dragonland.exe"
./Tests/Standalone/RunTraining.ps1 -Executable $player -Skip
./Tests/Standalone/RunTraining.ps1 -Executable $player -Capture
./Tests/Standalone/RunMainMenu.ps1 -Executable $player
```

The development probe drives components directly. It validates prerequisites, one-time purchases and rewards, quick-slot consumption, arrival, specialization, victory and return. Capture mode uses Russian at 1280×720. Review the frames under `Builds/Training-*/`. Also play manually with remapped keys, missed parries, interrupted casts and repeated opening and closing of panels.
