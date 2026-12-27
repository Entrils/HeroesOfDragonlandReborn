# M108 · Ability and combat effects

## What to look for

| Action | Visual cue |
| --- | --- |
| Prepare a spell | The right hand gathers orange fire, green healing light or blue ward light. Interrupting the cast releases the effect. |
| Release a spell | Fire follows the moving projectile and bursts on impact. Healing rises from the recipient. Cyan facets orbit the shield and break apart when it ends. |
| Use a weapon art | Blade Dance slashes, Bastion projects a hexagon, Impale extends along the thrust, Earthsplitter throws shards, Whirlwind sweeps blades, Arrow Rain sparks and Abyss draws light inward. |
| Trigger a relic | Fire, Frost, Rend, Storm, Drain and Mirror have distinct bursts. Storm, Drain and Mirror use both endpoints. |
| Inspect an affected actor | Flames, ice, overhead stun marks and bleeding follow the active state. Hide Blood suppresses wounds and bleeding. Guard and defensive potions use gold bands. Offensive potions use orange spikes. |
| Fight the Stone Warden | Watch the attack windup, the crown during the phase transition and the collapse on death. Keep using the M107 floor markers to judge range. |

## Integration and limits

TrainingGrounds has a local VfxPool and the trainee uses ActorVfxPresentation. TutorialPresentationSetup restores those references when regenerating the scene. The battlefield still resolves the pool through the Fusion runner. Both paths use the existing 17 prefab types.

The server publishes one CombatStatus bit mask through NetworkCharacterStats. It describes ongoing effects for observers, including late joiners. Use matching player builds on all peers. Damage, costs, hit tests and timing stay with the existing gameplay systems. Impact cues lack a projectile identifier, so a hit retires the nearest matching visual from the same caster.

ElementalFx shares the main camera's ImpactBursts mesh and shader. It accepts 48 continuous submissions each frame and keeps 24 bursts in a circular buffer. New geometry is capped at 768 quads per frame. Submissions beyond 55 m and batch-mode rendering are skipped. These limits apply to the added details. Existing ground warnings and the prefab pool have independent lifetimes. WeaponArtTrails emits at most 120 new particles per frame across actors, with per-actor capacities of 64 sparks and 72 shafts.

## Verification

1. In TrainingGrounds, cast a shield, start a fire cast and take damage during preparation. Check that the charge disappears. Cast again, follow the projectile, then heal a wounded trainee.
2. In DragonlandBattlefield Play Mode, run MagicValidation.Run, MagicValidation.ValidateFeedback, VisibleEquipmentValidation.CheckRelics, the M105 weapon arts validation and ElementalFxValidation.Run. The last check writes mesh geometry for seven arts and six relics, checks expiry and Hide Blood, then submits 200 wards and explosions.
3. Run GameplayVfxValidation.Start separately and inspect GameplayVfxValidation.Status after completion. This check creates a temporary pool.
4. Run the following against a Windows player containing the changes. Headless checks exercise gameplay and replication. Inspect the rendered effects in Play Mode.

```powershell
./Tools/ArtPipeline/check_weapon_arts.ps1
./Tools/ArtPipeline/check_impact_pattern.ps1
./Tests/Standalone/RunPlaytestFeature.ps1 -Feature Magic -Executable Builds/M108/Dragonland.exe
./Tests/Standalone/RunPlaytestFeature.ps1 -Feature Boss -Executable Builds/M108/Dragonland.exe
./Tests/Standalone/RunMainMenu.ps1 -Executable Builds/M108/Dragonland.exe
./Tests/Standalone/RunBattlefield.ps1 -Executable Builds/M108/Dragonland.exe
```
