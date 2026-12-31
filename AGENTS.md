# Heroes of Dragonland Reborn

Unity 6, URP, Photon Fusion, C#. The user directs design and playtests. Respond in Russian by default. Implement and verify the requested scope. Explain important decisions and any remaining Unity checks briefly.

## Start here

1. Check `git status --short --branch` and recent commits. Preserve unrelated work. Read `ProjectSettings/ProjectVersion.txt` for the required editor (6000.6.0f1 at M117).
2. Pick the relevant row below. Inspect the active scene, prefab, controller or error first. Follow serialized references by GUID and check partial classes with `rg`. Avoid loading entire scenes, catalogs, logs or milestone histories into context.
3. For a numbered milestone, read the matching `Documentation/MilestoneNNN.md` and related checks. Use current code, assets and later decisions when older notes conflict. Keep the requested milestone number, update its documentation and tests, and record meaningful changes to this guide.
4. Implement a small working slice, reuse existing systems and run the relevant checks. Report verified results separately from pending work.

**M130** — [Public match flow, combat and presentation](Documentation/Milestone130.md). Run `Tools/CheckM130.ps1` for queue, server tick, input and motion asset checks. Keep the public `-ready2` queue suffix consistent on initial join and reconnect. Use the six-peer scenarios in [MatchLifecycle.md](Documentation/MatchLifecycle.md) with matching builds. Equipment sets at plan position M130 remain open.

**M129** — [Session skills and specializations](Documentation/Milestone129.md). Keep the original 17 node indices and five hotkeys. Slots 17–20 share one exclusive group. Branch points include active skills and exclude the specialization. Check `Tools/CheckM129.py` and the [interactive preview](Documentation/M129.html). Use matching builds for skill RPCs and jump input (queue revision 6). M127 weather and M128 outworks are documented in the [track](Documentation/DevelopmentTrack125-150.md).

**M126** — [Character editor improvements](Documentation/Milestone126.md), originally M131. Keep all [26 plan positions](Documentation/DevelopmentTrack125-150.md) in order. [Closed alpha preparation](Documentation/ClosedAlphaReadiness.md) at plan position M126 is in progress. Run `RunAlphaPerformance.ps1` and `RunAlphaReconnect.py` sequentially against the fresh Development player. Package with `python Tools/PackageClosedAlpha.py Builds/Demo-<version>/Development`. The Release player omits F8 feedback. See [battlefield geometry](Documentation/BattlefieldGeometry.md) for the separate `-GeometryAudit` run. Keep the gate opening clear at every LOD and preserve material sections on skinned armour.

**M125** — [Procedural locomotion and foot IK](Documentation/Milestone125.md). Keep [M125–M150 plan positions](Documentation/DevelopmentTrack125-150.md) separate from implementation numbers. The requested animation work at plan position M132 shipped under M125. Solo mode remains open at its original plan position.

**M124** — [Combat feedback and character reactions](Documentation/Milestone124.md). The [development track](Documentation/DevelopmentTrack.md) keeps solo matches at M125 and closed alpha preparation at M126. See [M123](Documentation/Milestone123.md) for bot progression and economy, [M122](Documentation/Milestone122.md) for the menu, [M121](Documentation/Milestone121.md) for the battlefield environment, [M120](Documentation/Milestone120.md) for the HUD, [M119](Documentation/Milestone119.md) for combat pacing and [M118](Documentation/Milestone118.md) for prices and rewards. M109–M117 integration checks are recorded in [M116](Documentation/Milestone116.md#проверка-интеграции-m109m117).

## Project map

Enabled scenes in `ProjectSettings/EditorBuildSettings.asset` are `MainMenu`, `DragonlandBattlefield` and `TrainingGrounds` under `Assets/Scenes/`. Routing starts in `Assets/Game/Core/MenuSessionRoute.cs`. Training is offline. The main battlefield is a 3v3 PvPvE match won by killing the enemy king.

Paths below are relative to `Assets/Game/` unless stated otherwise.

| Area | Start with |
| --- | --- |
| Live battlefield | `Data/Battlefield/BattlefieldPlayer.prefab`, `BattlefieldMatch.prefab` and `MatchBalance.asset` in the same folder. Verify scene references before modifying older multiplayer test prefabs. |
| Battlefield scenery | `Art/Editor/BorderwoodSurface.cs`, `BorderwoodDressing.cs`, `World/BattlefieldAtmosphere.cs`, `BorderwoodFires.cs` and `Assets/Art/Borderwood/BorderwoodSurface.shader`. Use Refresh Borderwood dressing for the existing meshes. In Play Mode run `BorderwoodDressingValidation.Run()` and check open gates with `BattlefieldModelPlayValidation.Start()` in a temporary local match. |
| Match and connection | `Core/MultiplayerBootstrap.cs`, `NetworkMatch.cs` and its partials, `NetworkTeamRoster.cs`, `NetworkParticipant.cs`, `NetworkRoundReset.cs`, `MatchSessionData.cs`. See `Documentation/MatchLifecycle.md`. |
| Public 3v3 | Quick Play and Ranked use `Core/MenuQueue.cs`, `QueueRoster.cs` and `UI/QueueView.cs`. Run `Tools/CheckMenuQueue.ps1` offline and `Tests/Standalone/RunMenuQueue.ps1` on a fresh build. The older two-peer CLI fixture uses a separate queue. |
| Flank watchtowers | `Core/NetworkMatch.Watchtowers.cs`, `World/Watchtower*.cs`, `Art/WatchtowerGeometry.cs`, `Inventory/NetworkInventory.Consumables.cs`. Use matching builds with network revision 8. Check `Tools/CheckWatchtowers.ps1`, `Tools/CheckM118.ps1` and the [playtest checklist](Documentation/PlaytestChecklist.md). |
| Sight, Warden and destruction | `World/BattlefieldSight.cs` authorizes short-lived team map contacts. Reuse ScoutTotem for wards. `AI/BossEncounter.cs` selects attack sets and `Core/NetworkMatch.Warden.cs` grants the team bonus independently of loot. `World/StructureDamageView.cs` is presentation only. Run `Tools/CheckBattlefield.ps1`. |
| Combat, AI, movement | `Player/NetworkTestPlayer*.cs`, `Combat/MatchCombatAttribution.cs`, `Abilities/`, `AI/DeveloperBotBrain*.cs`, `World/BattlefieldCamera.cs`. M106–109 cover combat, motion, enemy warnings and effects. M110 covers bot coordination. |
| Items and skills | `Data/Items/TestItemCatalog.asset` is the live catalog. See `Items/ItemDefinition.cs`, `Items/RelicRules.cs`, `Inventory/NetworkInventory*.cs`, `Equipment/NetworkEquipment.cs`, `Skills/`, `Progression/`, `UI/SessionSkillsPanel.cs`. M111 covers balance, M112 tactical items. |
| Camps and chests | `World/Camps/NetworkCamp.cs`, `CampLootRights.cs`, `World/NetworkLootChest*.cs`, `Interaction/NetworkChestInteractor.cs`, `Inventory/PersonalLoot.cs`, `UI/LootRibbon.cs`. Read M113 and M114 together. |
| Inventory 2.0 and shop | `UI/InventoryEquipmentPresenter*.cs` and `InventoryEquipmentView*.cs` include Browser, Chest and Shop partials. M117 rules in `Inventory/BaseShop.cs`, RPCs in `Player/NetworkTestPlayer.Shop.cs`. |
| HUD and score | `UI/GameplayHudPresenter*.cs`, `GameplayHudView.cs`, `BossHealthPresenter.cs`, `Minimap/`, `MatchScoreboard.cs`, `HudGold.cs`. M120 visuals use `UI/HudGlass.cs` and `Assets/Art/UI/Resources/Dragonland/HudGlass.uss`. See M115–116, `Core/ScoreboardRules.cs`, `Core/MatchGoldRules.cs` and `Player/NetworkTestPlayer.Scoreboard.cs`. |
| Menu, profile, results | `UI/MainMenuController.cs`, `MultiplayerLobbyPanel.cs`, `MatchResultsScreen.cs`, `Core/AccountProgressionDefinition.cs`. Gameplay UI uses UI Toolkit, results use IMGUI. Extend existing screens. |
| Graphics | `UI/GraphicsPage*.cs`, `Core/VideoOptions.cs` and `Presentation/VideoRuntime.cs` / `VideoDisplay.cs`. Keep unconfirmed modes outside the profile. Use the runtime URP copy and retain runtime post-processing variants. Run `Tools/CheckGraphics.ps1` and the [video checks](Documentation/PlaytestChecklist.md#graphics). |
| Art and animation | Game art in `Assets/Art/`, third-party assets in `Assets/ThirdParty/`. Resolve the prefab's Avatar and Animator Controller before importing. Clips in `Assets/Art/Animations/`, export tools in `Tools/ArtPipeline/`, sources in `ArtSource/Animations/` when available. Verify rig and clips in Unity. |

For new models, equipment, environment art or visual reviews, start with [ArtDirection.md](Documentation/ArtDirection.md). Use Border Scout for the live player reference and the Dusk galleries for visual targets. Verify the actual prefab and FBX before treating a Blender study as integrated.

## Gameplay contracts

- **Design** — the only trading facility is the shop at the team's own base. No blacksmiths, crafting or resource-based upgrades. The current shop uses the existing team spawn area without a separate NPC.
- **Authority** — validate the server, state authority, sender and avatar ownership, match phase, relevant life state, reach and revisions. Use `NetworkParticipant`, `NetworkInventory.AdmitRequest` and existing request budgets. Keep inventory contents and personal loot private. Never trust a client-supplied price, reward, item roll or team.
- **Round lifecycle** — a new round recreates avatars. Respawn and a successful reconnect to the same avatar retain round state. Keep profile progression and currency separate. Check bots, suspended players, stale requests and late callbacks.
- **Camps** — the last enemy's credited killing blow determines the winning team. Only contributors on that team, including bots, receive individual loot and gold. A leash reset clears that enemy's contributions. No credited finisher means no public fallback. Camp XP uses separate damage, time, distance and life rules. Never derive loot eligibility from XP recipients.
- **Inventory** — preserve stable IDs, enum values, physical slot indices and snapshot revisions. Sorting and filters affect presentation only. Reopening retains the personal roll and remainder. Taking one stack or all remaining loot is atomic. Keep bow and quiver separate. Current bag has 16 slots, network capacity 32, equipment has 10 slots.
- **Scoreboard** — hold Tab for both teams' names, levels with clockwise XP rings, K/D/A, gold, equipped icons and ping. Read replicated state. Keep the bag private and the board usable during respawn. Maximum level shows a full ring.
- **Gold** — M118 defaults are 100 starting, 50/80/120 per regular camp tier, 180 per boss camp, 100 per PvP kill and 40 per eligible assist. Pay each winner once at clear, including the boss. Chest retries and pickup grant no gold. Respect the per-recipient repeated-victim cooldown. Death retains gold.
- **Shop** — check `TeamSpawnService.GetArea(team)` and `TeamSpawnArea.Contains` on the server. Sell common/uncommon gear, consumables and tactical items. Higher-rarity gear and enchanted variants stay loot-only for acquisition. Use `BaseShop.Price` and `BaseShop.Resale` for all quotes and transactions. Resale pays half rounded down, capped at 100 per unit. Sell one bag unit after confirmation. Favorites are protected in the UI. Commit inventory and wallet together before notifying observers.
- **Data** — The live catalog has 301 items and 119 offers including the Watchtower Scroll. Once a team's tower falls, that team can only sell its remaining scrolls. Recalculate after catalog changes. `Documentation/Предметы M112.xlsx` and `Documentation/Каталог предметов.html` are reference snapshots. Use live assets for current prices, stats and drops.

### When changing balance or networking

- Inspect the serialized values on the active asset before editing C# defaults. Check `Data/Battlefield/MatchBalance.asset` against `Core/MatchBalanceConfig.cs` and the defaults in `Core/MatchGoldRules.cs`. For camp timing, XP and drop weights see `Core/NetworkMatchPacing.cs`, `World/Camps/NetworkCamp.cs` and `Documentation/PvPvEEconomyBalance.md`. Trace the camp's chest and loot table before quoting drop rates.
- Keep current-level XP and the threshold together. `Progression/NetworkSessionProgression.cs` applies replicated values to `SessionProgression.cs`. Use the session's maximum-level flag. The active curve is `Data/Progression/DefaultLevelProgression.asset`.
- `Inventory/InventoryState.cs` stages transfers. The server publishes inventory revision + 1 in `NetworkInventory.SnapshotRevision`. Clients apply that published revision. Follow the host/client distinction in `UI/InventoryEquipmentPresenter.Shop.cs` when sending expected revisions. Match response IDs, ignore stale replies and clear pending UI on actor changes.
- Keep stats separate from payout eligibility. A repeated PvP kill can count on Tab without paying twice. `Progression/NetworkPlayerExperienceRewards.cs` tracks the victim cooldown for each recipient. Test the case where a fresh assistant still qualifies.

## Coding and Unity

- Prefer modular C#, composition, events and existing ScriptableObjects. Keep views separate from gameplay. Avoid giant managers, unrelated player logic, hardcoded scene references and speculative systems. Use PascalCase types, camelCase private fields, `[SerializeField] private` for Inspector fields, and interfaces such as `IDamageable`.
- Use Unity MCP for Hierarchy and Console inspection, creating GameObjects and prefabs, attaching components and editing scenes. Avoid manual serialized YAML edits unless strongly justified. Inspect editor builders before running them, as some rebuild scene contents.
- Never edit `Library/`, `Temp/`, `Logs/`, `Obj/` or generated project/solution files. Preserve asset GUIDs and existing `.meta` files. Include corresponding metadata for new Unity assets. Do not delete assets unless explicitly requested.
- Default controls are Space for jump, left click for attack, F for interaction, I for inventory, K for skills, held Tab for stats, B for shop and Esc to close. Keep the skill and inventory windows hidden outside gameplay. Audio is available in Settings. Use `Player/PlayerBindings.cs` for controls and hints. Run `Tools/CheckPlayerControls.ps1` for jump and binding changes. Keep enum and definition order aligned, honor saved bindings, text focus and `LocalGameplayInputGate`.
- Reuse `UI/HudMetalwork.cs`, `UI/ForgeIcons.cs` and `Assets/Art/UI/Resources/Dragonland/`. Use `UI/Localization.cs` helpers (`L.Tr`, `L.Format`, `L.Label`, `L.Source` and `L.Bind`). Run `python Tools/sync_localization.py` to collect new strings, fill all language columns in `Localization.txt`, preserve placeholders, then run `--pending` and `--check`.

## Verification

Run from the repository root. Without Unity, complete all feasible source and asset work. Run the relevant offline checks and identify exactly what remains for the Unity machine. PNG mockups are illustrative. Never claim an editor or player test on the basis of an offline check.

Windows PowerShell example for all recent milestones. Narrow the range for a focused change. Separate processes avoid duplicate C# types loaded by `Add-Type`.

```powershell
foreach ($n in 109..119) {
    powershell -NoProfile -ExecutionPolicy Bypass -File "Tools/CheckM$n.ps1"
    if ($LASTEXITCODE -ne 0) { throw "CheckM$n failed" }
}
python Tools/sync_localization.py --check
if ($LASTEXITCODE -ne 0) { throw "Localization check failed" }
git diff --check
```

If Windows resolves `python` to an unavailable Store alias, use an installed or bundled Python interpreter. Offline tests cover selected rules and fixtures. They do not compile the whole Unity project.

In Unity, inspect Console after import, fix related errors, check Fusion weaving, components, references and serialized defaults, save edited scenes/assets and run Play Mode. Inspect `Tests/EditorCommands/` and feature-specific `Editor/` folders. Use a fresh Development Build containing the changes and the same version on every peer. Check each script's parameters and supply the actual executable path.

### First pass on a Unity machine

1. Open the project with the pinned editor. Check Console and verify `BattlefieldPlayer`, `BattlefieldMatch`, both spawn areas and the HUD/inventory documents in `DragonlandBattlefield`. Verify the Gold section on the balance asset. Inspect relevant editor commands such as `InventoryUiValidation.cs`, `GameplayHudValidation.cs`, `CombatAttributionValidation.cs` and `TeamSpawnAreaValidation.cs` before running them.
2. In Edit Mode use **Dragonland → Demo → Build Windows Development**. `World/Editor/DemoWindowsBuild.cs` writes `Dragonland.exe` and `build-result.txt` under `Builds/Demo-<bundleVersion>/Development/`. Some test scripts default to older per-feature paths. Pass the fresh binary explicitly.
3. Run only the relevant scenarios, sequentially. Example for the M113–M117 handoff from the project root on Windows:

```powershell
$version = (Select-String -Path ProjectSettings/ProjectSettings.asset -Pattern '^  bundleVersion: (.+)$').Matches[0].Groups[1].Value.Trim()
$player = (Resolve-Path "Builds/Demo-$version/Development/Dragonland.exe").Path
./Tests/Standalone/RunInventoryUi.ps1 -Executable $player
./Tests/Standalone/RunGameplayHud.ps1 -Executable $player
./Tests/Standalone/RunMatchLifecycle.ps1 -Executable $player
./Tests/Standalone/RunPlaytestFeature.ps1 -Feature Pacing -Executable $player
./Tests/Standalone/RunPlaytestFeature.ps1 -Feature Boss -Executable $player
```

For a timeout, check the first exception and the last successful probe in both peer logs under the script's output directory. Trace command-line routing in `Core/MenuSessionRoute.cs`, `Core/PlaytestLobbyAutomation.cs` and the matching probe. Report the failing stage and a short log excerpt. Keep debug probes opt-in.

### Scenario selection

| Feature | Checks under `Tests/Standalone/` |
| --- | --- |
| Offline training | See [FirstTimeOnboarding](Documentation/FirstTimeOnboarding.md). Use the battlefield's `GameplayHudView`, `InventoryEquipmentPresenter` and `SessionSkillsPanel` with offline bindings. Run `python Tools/CheckTraining.py`, then `RunTraining.ps1 -Executable <player> -Skip` and `-Capture` separately. Use Refresh Training Course to update the existing scene's references. |
| Camps, chest, inventory and shop | `RunMultiplayerCamps.ps1`, `RunMultiplayerLoot.ps1`, `RunInventoryUi.ps1` |
| HUD, scoreboard, gold and reset | `RunGameplayHud.ps1`, `RunGameplayHudRespawn.ps1`, `RunMatchLifecycle.ps1`, `RunPlaytestFeature.ps1 -Feature Pacing` and `-Feature Boss` |
| Character editor | Start at `MenuProfilePage`, `CharacterCustomizationMenu`, `CharacterAppearanceVisual` and `CharacterAppearanceSetup`. Preserve the two-bit option indices. In MainMenu Play Mode run `Dragonland/UI/Review M126 character editor`. Use `RunMainMenu.ps1` and `RunSessionSkills.ps1 -VerifyAppearance` on a fresh build. |
| Foot IK | In DragonlandBattlefield Play Mode run `Heroes of Dragonland/Characters/Validate M125 Grounding` and check `CharacterGroundingValidation.Status`. Repeat Scout animation and M124 contact checks after pose order changes. Use `RunPlaytestFeature.ps1 -Feature Humanoid` for two graphical Windows peers. |
| Melee reactions | In idle DragonlandBattlefield Play Mode run `Heroes of Dragonland/Combat/Validate M124 Local Network Impacts` and check `CombatFeedbackNetworkValidation.Status`. Run Duel and Defense on a fresh Windows player for host/client coverage. |
| Combat, bots and tactics | For Battlefield use `RunPlaytestFeature.ps1 -Feature Duel`, Bow, Magic, Defense, Fortress, Tactics or TeamPing as appropriate. For bot pacing use `RunMatchSimulation.ps1 -FastForward` and `Tools/CheckM119.ps1 -Simulation <report-directory>`. For ten rounds of server bot builds and shop activity run `python Tools/CheckM123.py <report-directories>`. The original `RunMultiplayerCombat.ps1` targets the earlier combat arena. |
| Menu, skills and bases | `RunMainMenu.ps1`, `RunSessionSkills.ps1`, `RunTeamSpawns.ps1` |

For changes spanning M113–M117, test a contested camp with two allied contributors, one opposing contributor and a bystander. Check independent pickup, full bag, reopen, duplicate requests, one gold payout, HUD/Tab agreement, own-base trading, death, reconnect and next-round reset. Check Russian layout at 1280×720.

## Collaboration and Git

- Prefer targeted searches. When delegation is requested, [dragonland-check](.codex/agents/dragonland-check.toml) selects checks or diagnoses Unity errors and [dragonland-animation](.codex/agents/dragonland-animation.toml) reviews a pack against a rig. Give a specific diff, error or pack and target. Request findings, verification status and short log excerpts.
- Commit or push only when explicitly requested. Review staged paths, include required metadata and run `git diff --cached --check`. After a push, verify the remote branch hash and local status.
- For large tasks, summarize modified, created and deleted files, major architectural changes, decisions, checks passed and unverified work.
