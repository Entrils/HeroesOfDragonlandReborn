# M97 — Controls and settings tabs

The main menu and the in-match settings window share the same Audio, Display and Controls tabs. The Controls tab includes mouse sensitivity and two keyboard or mouse bindings per action. The selected keycap pulses while waiting for input. Escape cancels the assignment, and clicking the selected keycap again assigns the left mouse button. Duplicate assignments show which action already uses the button. Clearing preserves at least one binding per action. Restoring defaults requires confirmation.

Bindings are part of the local player profile and apply immediately. Existing profiles use defaults for actions they have not customized. The action list covers movement, combat and targeting, interaction, skills and inventory, consumables, team pings, spectator cycling and interface shortcuts. Jump is available in Training Grounds. Mouse motion remains camera look, and existing controller mappings use the current gamepad input paths. Escape remains available for navigating the settings screen.

- `PlayerBindings.cs` defines default mappings, conflict checks, persistence and input queries.
- `SettingsPage.cs` and `FrontEnd.uss` implement the shared settings tabs and keycaps.
- `MainMenuController.cs`, `DragonlandMenuView.cs` and `MultiplayerLobbyPanel.cs` open the same settings view.
- Gameplay, HUD and tutorial components read the effective bindings or display them in prompts.
- `MainMenuAcceptanceProbe.cs` covers the tabs, binding conflicts, scene transitions and the in-match copy of the settings screen.

The M97 Windows development build passed the main-menu and in-match settings flow, a connected private match, the early training exit and all 18 tutorial lessons. The Unity Console reported zero errors in the Controls review. See Builds/MenuAcceptance-4265d1d6/ for standalone logs.
