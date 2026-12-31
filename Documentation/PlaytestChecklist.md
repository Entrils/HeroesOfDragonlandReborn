# Playtest Alpha checklist

Use the Windows x64 Development Build from [Closed alpha readiness](ClosedAlphaReadiness.md). Extract the entire `Dragonland-ClosedAlpha-Win64-*.zip` and launch `Dragonland.exe`. Compare the first line of `BUILD.txt` on all peers. See [the Russian tester guide](ClosedAlphaTesters.md) for setup and local F8 feedback.

## Session setup

- [ ] Switch rapidly between Home, Settings, Play and Ranked at 1280×720 in Russian. Check focus, account level progress and provisional rating. Compare matches, wins and losses with the profile. For public 3v3 follow [the menu queue checks](MatchLifecycle.md#public-3v3-from-the-main-menu).

- [ ] In the main menu, open Settings. Check Master, Music and Effects volume and mouse sensitivity. In Graphics select borderless fullscreen, VSync and 75% render scale. Apply and confirm the display mode. Restart and verify the values persisted.
- [ ] The host enters a unique lobby name and selects **Create lobby**. Each tester enters the same name and selects **Join lobby**. Record host/client role, build date and map when reporting an issue.
- [ ] Check alternating team assignment and three slots per side. Set Ready on every human. For fewer than six participants, enable **Allow short match** before readying up, or fill the open slots with bots. Both teams need avatars. The host starts when the lobby is ready.
- [ ] Check a wrong lobby name, leaving and rejoining, disconnect/reconnect during a match, and host departure. Verify the displayed state on both computers. Quit from the menu after testing.

## Graphics

- [ ] Run `Tools/CheckGraphics.ps1` offline and `Tests/Standalone/RunMainMenu.ps1 -Capture -Executable <fresh-player-path>` in a Development Build. Review all three graphics screenshots, Russian at 1280×720 and the compact layout. Check keyboard navigation, scroll and dropdowns in both menus.
- [ ] Start the Windows player without screen overrides. Change only refresh rate in exclusive mode. Test Keep, Revert, Esc, closing settings and a 15-second timeout. Check the actual display after restart, including after switching to a monitor without the saved mode. The Editor keeps control of its own window.
- [ ] Compare VSync to a 60 FPS limit with the counter enabled. Check a 75% render scale with linear and FSR, then 100% and 150%. Confirm UI text stays at output resolution. Test Low through Ultra, manual edits, recommendation, defaults, Discard and Apply. Preserve blood preferences on reset.
- [ ] In a match compare textures, oblique surfaces, mesh LODs, shadows, leaf density, FXAA and SMAA. Verify exposure, colours, bloom, blur, vignette, camera shake, blood and field of view, then respawn and spectate. Verify training and the return to menu. Check the video preferences remain local and the original PC URP asset is unchanged.

## Gameplay and authority

- [ ] Move with WASD, look with the mouse, and exit each fortress through a flank exit while the main gate is closed. Check collision, remote motion and respawn. Esc releases the cursor for menu controls. Enter resumes capture.
- [ ] In the lobby check that I, K and the inventory/skill shortcuts cannot open gameplay windows. During play test both windows again. Verify volume changes through Settings → Audio and no standalone audio shortcut.
- [ ] With default bindings, jump with Space and use left click for a light attack or bow shot. Check a short tap, held Space, repeat taps in the air, a low ceiling, a closed gate, death and reconnect on both peers. Verify a remapped jump in training and in a match.
- [ ] Use R for heavy, Shift for dodge, right click for block and C for parry. Compare hit, stamina, stagger and recovery on host and client. Include an attempted hit through cover and an ally standing in reach.
- [ ] In training and online, tap attack in the final 120 ms of the restart delay. Tap roll shortly before recovery ends. Check that each action triggers once, costs stamina once and respects the recovery window. Release block and roll together. Open a menu or lose input before a buffered attack and check that it is discarded.
- [ ] Use middle mouse to acquire or release lock-on. Use Q/E to acquire from idle and cycle in both directions past the last visible enemy. Check camera and strafe direction, target loss on death or range, and acquisition around walls.
- [ ] Open the Skills panel with K. Learn and activate an available skill. Check resource cost, cooldown, target feedback and the effect from the other peer.
- [ ] Clear an ordered set of camps, record XP and open a reward chest with F. Have two players try the same chest and verify a single valid claim. Open inventory with I, equip and remove loot, check stats and compare the visible weapon or armor on both peers. Allocate an earned progression point.
- [ ] Fight the central boss after it appears. Observe targeting, attacks, phase change and reward. Verify the server owns enemy decisions, damage, loot and XP while remote clients display the outcomes.
- [ ] Destroy a fortress gate, fight its guards and defeat the enemy King. Check one victory and the same winner on both peers. After return to the lobby, begin another match and verify fresh health, progression, inventory, camps, gates and Kings.

## Team sight, Stone Warden and damage effects

- [ ] Use matching revision 8 clients on both teams. Leave the 14 m allied radius and verify enemy contacts expire in about half a second. Test a teammate spotting a target, walls, blinding, smoke, death, disconnect, reconnection and changing teams. Destroying a tower removes its 16 m vision without changing the 5 m firing range.
- [ ] Approach a thicket at (13, 0), (9.5, 14), (15, -18.5) or their mirrored XZ positions. Verify the prompt, hidden body, gear, name and loss of lock. Check entering the same brush, proximity within 2.5 m, an unaimed hit, bots and the enemy perspective. Buy Scout Totem for 44 gold, place it and verify consumption, a friendly marker, 12 m vision for 20 s and expiry.
- [ ] In Unity run **Heroes of Dragonland → Battlefield → Validate Boss In Play Mode**. Check global spawn at 4 minutes and 5-minute respawn after death. At 50% and 25% check committed attacks, the teal safe center under 2.8 m, damage through 8 m, and the next short stomp. Force a leash reset and repeat.
- [ ] Contest the boss. Both teams see the defeat and bonus timer. Check the credited finisher's entire team gains 15% direct damage and a gold aura for 90 s, including after respawn or reconnect. Personal loot and gold remain contributor-only. Verify no bonus without a finisher and no carry into the next round.
- [ ] Damage both gates, towers and breakable cover. Verify cracks at 65%, fire and smoke at 30%, collapse with debris, dust and sound, immediate collision removal and no damage from cosmetic particles. Reconnect at each stage without replaying collapse. Check a fresh round restores intact structures. Inspect the HUD at 1280×720 in Russian.

## Flank watchtowers

- [ ] In Edit Mode open DragonlandBattlefield. Use **Heroes of Dragonland → Map → Frame Blue Watchtower** and **Frame Red Watchtower**. Both previews should appear in Scene view without changing the saved scene. Enter Play Mode and verify the preview meshes disappear before the match spawns its two towers.
- [ ] In a fresh solo match in Unity, wait for Playing and stay at your base with no scrolls. Run **Heroes of Dragonland → Map → Test watchtowers in local Play Mode**. It checks 24 landing points, spends 40 match gold and uses the scroll. Look for `[Watchtower] PASS` in the Console.
- [ ] Check the blue tower at (0, 0, 40.5) and the red tower at (0, 0, -40.5). Verify map markers, door pads, visible arrow slits, paths around the base, and the absence of overlapping scenery and camp spawns.
- [ ] Buy two scrolls for 80 gold on your own base. Select the stack, assign with F6, close the bag and use G. Check the new pose, team, one remaining item, 12-second cooldown and agreement between peers. Repeat with remapped keys. Try a simultaneous allied arrival, occupied landing spots, death, a stale request and a repeated request. Unsuccessful attempts must retain the scroll.
- [ ] Approach from 6 m, then move inside 5 m. Check the nearest visible hostile player or bot receives one shot every 1.5 s. Test smoke, cover, block and a lateral roll. Allies, suspended players, dead players and camp creatures must be ignored.
- [ ] Attack both towers with melee, bow and a magic projectile. Only the enemy tower should lose health. Verify 420 durability, team alerts, rubble, cleared collision, map state and no further shots. With the shop open on another peer, confirm the destroyed tower's scroll disappears from stock. Using an old scroll must fail and selling it must still work. Check reconnect and next-round reset.

## Performance and diagnostics

- [ ] Enable **Record playtest diagnostics** in Settings or launch with `-hodrPlaytestLog`. Samples are written locally to Unity's Player.log every ten seconds. `-logFile <path>` selects an explicit local log. `-hodrDebugUi` restores legacy developer panels when needed by staff.
- [ ] Record graphics mode, resolution, hardware, host/client role and participant count. Capture samples in the menu, in traversal, in crowded combat and during fortress siege. Compare frame time and main-thread time, GPU time, GC bytes/frame, enemy/bot marker time, Fusion bytes/sec and RTT. `n/a` means the platform or frame did not supply a sample.
- [ ] Note visible hitches and their timestamps. Capture representative host and client Unity Profiler traces if performance is a concern. A headless run covers simulation and transport and provides no GPU measurements.
- [ ] Save separate host/client Player.log files. Default path is `%USERPROFILE%\AppData\LocalLow\DefaultCompany\HeroesOfDragonlandReborn\Player.log`. Include reproduction steps, expected/actual result, and an approximate timestamp.

## Automated checks

```powershell
Tests/Standalone/RunBattlefield.ps1 -Executable Builds/PlaytestAlpha/Dragonland.exe
Tests/Standalone/RunSessionSkills.ps1 -Executable Builds/PlaytestAlpha/Dragonland.exe
Tests/Standalone/RunMatchLifecycle.ps1 -Executable Builds/PlaytestAlpha/Dragonland.exe
Tests/Standalone/RunPlaytestFeature.ps1 -Feature Defense
Tests/Standalone/RunPlaytestFeature.ps1 -Feature Boss
Tests/Standalone/RunPlaytestFeature.ps1 -Feature Fortress
```

These development fixtures use `-hodrPlaytestReady` and separate named sessions. Lobby automation drives the normal ready/start flow; individual feature probes may use controlled setup to reach their assertions. See [KnownIssues.md](KnownIssues.md) for evidence and unverified coverage.

The profiler samples report mean frame cadence, maximum frame interval and mean recorder values over the window. Main-thread time can include frame pacing. AI markers cover the managed enemy and developer-bot decision ticks. They exclude rendering, physics and NavMesh worker work. Fusion transport samples and RTT are diagnostic estimates for the current process.
