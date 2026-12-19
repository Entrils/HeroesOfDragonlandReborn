# M65 First-time onboarding

Choose **Training grounds · Offline** from the main menu. The small arena opens without starting a network session. One objective at a time appears with a gold marker or the relevant control. Health, stamina, mana, level and XP stay visible during practice.

| Station | Practice |
| --- | --- |
| Courtyard | Reach the marker, turn the camera, lock onto the dummy, and land a light and a heavy attack. |
| Guard | Dodge, block a real strike, and parry a telegraphed strike. Recover stamina before continuing. |
| Skills and loot | Learn and cast Fire Projectile to spend mana. Use the lever, open the chest, inspect the bag and equip the Iron Sword. |
| Camp | Defeat the Timber Wolf, loot the marked camp chest, then spend a level-up point. |
| Fortress | Break the gate and defeat the enemy King. The offline match's King victory finishes training. |

**Esc** pauses training. Choose **Resume** to continue or **Return to main menu** and **Leave training** to exit. Completion and early exit are recorded separately. Only victory sets `TutorialCompleted`. Training remains available for replay from the title screen.

Build the normal player with `MainMenu.unity` first, followed by `DragonlandBattlefield.unity` and `TrainingGrounds.unity`. The arena uses the existing offline movement, defense, skills, loot, camp, equipment, progression and match components with short practice encounters.

The Windows development build passed the full offline traversal and the separate pause/skip check. `-hodrTutorialCheck` drives the real gameplay components through all 19 lessons and verifies that victory returns to the main menu. Add `-hodrTutorialSkip` to verify pause, skip and return. These fixtures leave the player's tutorial preferences alone.

Logs are in `Builds/M65-Offline-25af7b7c/` and `Builds/M65-Skip-e05c938a/`. The rendered parry prompt is in `Builds/M65-Visual-7e28436f/Parry.png`.

The trainee uses the same Border Scout visual prefab and equipment catalog as Battlefield. The camp uses offline prefabs for the Timber Wolf and the modeled chest. `Dragonland > Setup > Refresh Training Presentation` updates these references in the existing scene.
