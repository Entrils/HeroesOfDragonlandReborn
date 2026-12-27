# M105 · Weapon arts

New bindings default to **6** for the equipped weapon and **7** for a shield. Learned skills keep 1–5. A quiver supplies arrow damage and has no attack button. The main and off-hand cooldowns are independent. Changing gear does not clear them.

| Weapon | Art | Cost | Base cooldown | Effect |
| --- | --- | --- | --- | --- |
| Sword | Blade Dance | 26 stamina | 6 s | Three cuts in a forward arc |
| Shield | Bastion | 20 stamina | 9 s | Stun for 0.85 s on an unblocked hit |
| Spear | Impale | 24 stamina | 7 s | Dash up to 2.6 m and strike along the line |
| Greatsword | Earthsplitter | 34 stamina | 10 s | Expanding 6 m wave, one hit per victim |
| Greataxe | Blood Whirlwind | 36 stamina | 11 s | Three sweeps refresh a three-tick bleed |
| Bow | Arrow Rain | 30 stamina | 12 s | Four volleys in a 3.3 m radius |
| Staff | Abyssal Rift | 35 mana | 14 s | Six pulses pull targets toward the center |

Legendary adds 5% damage and 8% radius and reduces cooldown by 0.5 s. Arcane doubles those bonuses. The six-piece White Ash set restores 5 stamina on the first unblocked hit that deals damage per cast, regardless of pulse or target count. See [M111](Milestone111.md) for the damage comparison.

Bosses resist the special stun and pull. A parry interrupts the melee sequence. Ranged casts sample the center of the camera or the locked target at activation, then stay at the chosen location.

![Weapon art icons](../Assets/Art/UI/Resources/Dragonland/WeaponArts.png)

## Verification

Run `Tools/ArtPipeline/check_weapon_arts.ps1` for the C# timing rules, press counters and frame-independent spear displacement.

1. Open Unity 6000.6.0f1. Check Console for import, compiler, shader and Fusion weaving errors. Enter Play Mode and run **Heroes of Dragonland → Combat → Run Weapon Arts Validation (M105)**. Look for `[M105] PASS`.
2. In TrainingGrounds, equip the sword. Check for three cuts, stamina use, the countdown and pose recovery. Pause mid-swing and check for leftover ribbons.
3. Rebuild both host and client with the same network schema. In DragonlandBattlefield, alternate sword and shield, change weapons during cooldown, remap both keys and try activating during dodge, parry, stagger, death and menus. Check that allies take no damage.
4. Aim bow and staff at the ground, at a locked target and behind a wall. Compare the warning circle and hits on both machines. Check that the pull respects collision and arena boundaries. Test spear against a group and a closed gate. Check the axe spin and both hands on the greatsword, including interrupted casts.
5. Compare Common, Legendary and Arcane at 30 and 120 FPS. Check HUD legibility, damage, cooldowns and particle load with several concurrent casts.

The runtime adds the art simulation and procedural Humanoid pose to existing player objects. NetworkPlayerCombat publishes the action and cooldowns. No prefab edits or Animator Controller changes are required.
