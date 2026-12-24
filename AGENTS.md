# Heroes of Dragonland Reborn

This is a Unity 6 3D game project using URP and Photon Fusion. Read `ProjectSettings/ProjectVersion.txt` for the required Unity version.

The project is developed primarily by an AI coding agent.
The human user acts mainly as game director, designer, and tester.

## Core workflow

For every task:

1. Start with the affected scene, feature, or error and inspect the relevant entry points before making changes.
2. Understand the current scene and existing systems.
3. Reuse existing code where appropriate.
4. Implement features in small modular systems.
5. Follow the Unity and testing rules below. Summarize changed files, important decisions, and verification.

## Coding rules

Use clean modular C#.

Prefer composition over inheritance.

Avoid giant manager classes.

Avoid putting unrelated gameplay systems into PlayerController.

Use interfaces and components where appropriate.

Prefer ScriptableObjects for configurable game data.

Keep UI separated from gameplay logic.

Avoid hardcoded scene object references when practical.

Use serialized fields instead of public fields when a field only needs Inspector access.

Use events for communication between independent gameplay systems.

## Unity rules

Do not modify:

- Library/
- Temp/
- Logs/
- Obj/
- generated solution/project files

Do not delete assets unless explicitly requested.

Always preserve .meta files.

Use Unity MCP for:

- creating GameObjects
- attaching components
- editing scenes
- creating prefabs
- inspecting Console
- checking Hierarchy

Do not edit serialized Unity YAML manually unless there is a strong reason.

On a machine without Unity, complete the source and asset work that can be verified there. Run the relevant offline checks and name the specific import, Console, or Play Mode check that needs the Unity machine.

## Architecture

Keep gameplay code in `Assets/Game/`, game art in `Assets/Art/`, and third-party assets in `Assets/ThirdParty/`. Start with the matching row and follow references from the active scene, prefab, or controller.

| Area | Where to start |
| --- | --- |
| Playable scenes and routing | `Assets/Scenes/MainMenu.unity`, `Assets/Scenes/DragonlandBattlefield.unity`, and `Assets/Scenes/TrainingGrounds.unity`. Scene list in `ProjectSettings/EditorBuildSettings.asset`. Routing starts at `Assets/Game/Core/MenuSessionRoute.cs`. |
| Match and multiplayer | `Assets/Game/Core/NetworkMatch.cs` and `Assets/Game/World/` for match systems. For gameplay changes, trace the existing Fusion state and authority checks. |
| Player, combat, and enemies | `Assets/Game/Player/`, `Assets/Game/Combat/`, `Assets/Game/Abilities/`, and `Assets/Game/AI/`. Camera in `Assets/Game/World/BattlefieldCamera.cs`. Configurable gameplay data in `Assets/Game/Data/`. |
| In-game HUD and map | `Assets/Game/UI/GameplayHudPresenter.cs` and `GameplayHudView.cs`. Boss data comes through `BossHealthPresenter.cs`. Minimap code is in `Assets/Game/UI/Minimap/`. |
| Items, equipment, and skills | Views and presenters in `Assets/Game/UI/`, starting with `InventoryEquipmentPresenter.cs`, `InventoryEquipmentView.cs`, and `SessionSkillsPanel.cs`. Gameplay lives in `Assets/Game/Items/`, `Inventory/`, `Equipment/`, `Skills/`, and `Progression/`. |
| Menu, results, and UI artwork | `MainMenuController.cs`, `MultiplayerLobbyPanel.cs`, and `MatchResultsScreen.cs` under `Assets/Game/UI/`. Shared styles, translations, and UI artwork are in `Assets/Art/UI/Resources/Dragonland/`. Gameplay UI uses UI Toolkit, and match results use IMGUI. Make visual changes in the game's existing screens. |
| Animations | Imported clips in `Assets/Art/Animations/`, export tools in `Tools/ArtPipeline/`, and source packs under `ArtSource/Animations/` when available. Resolve the Avatar and Animator Controller from the target prefab before importing. A source pack still needs Unity integration and Play Mode verification. |

## Naming

C# classes:
PascalCase

Private fields:
camelCase

Serialized private fields:
[SerializeField] private

Interfaces:
IInteractable
IDamageable

ScriptableObjects:
ItemDefinition
WeaponDefinition
EnemyDefinition

## Development philosophy

Prefer simple solutions first.

Do not build systems for hypothetical future features unless required.

Keep systems extensible but not overengineered.

Prioritize a working vertical slice over architecture perfection.

## Testing

After implementing a feature:

1. Choose the existing check for the changed feature. Look in `Tests/EditorCommands/`, the relevant `Editor/` folder under `Assets/Game/`, or `Tests/Standalone/`.
2. In Unity, check the Console, fix compilation errors tied to the change, verify components and references, save edited scenes and assets, and run Play Mode when possible.
3. Use `python Tools/sync_localization.py --check` for localization changes. For standalone UI checks, start with `RunMainMenu.ps1`, `RunGameplayHud.ps1`, `RunInventoryUi.ps1`, or `RunSessionSkills.ps1` under `Tests/Standalone/`. Use a player build that contains the change being tested.
4. Report what passed and what still requires verification.

## Codex profiles

- [`dragonland-check`](.codex/agents/dragonland-check.toml) selects checks for a specific diff or diagnoses a Unity error.
- [`dragonland-animation`](.codex/agents/dragonland-animation.toml) reviews or integrates a named animation pack against its target rig.

For routine navigation, use the paths above and targeted `rg` searches. When delegating, give the profile a concrete diff, error, or pack and target. Ask for findings and verification status, with short excerpts from logs.

## Git

Do not commit automatically unless explicitly asked.

Before finishing a large task, report:
- modified files
- newly created files
- deleted files
- major architectural changes
