# M96 - Main menu, lobby entry and optional training

The Windows player starts in `Assets/Scenes/MainMenu.unity`. This scene contains the menu document, settings controller and a background camera. Opening Play, Settings, Profile, customization or recent results keeps the player in this scene. The preview prefab is referenced for cosmetics and is only instantiated by the preview system when needed.

Choosing a valid matchmaking, create or join action loads Dragonland Battlefield and hands that request to the scene's multiplayer bootstrap exactly once. Lobby readiness and match start still use the existing server flow. On cancellation, voluntary departure or terminal failure the interactive player returns to MainMenu with a connection status. An eligible interrupted client keeps its runner recovery and reconnect controls in the battlefield scene.

Settings opens a UI Toolkit page inside the title menu. Back or Escape saves the profile and returns to Home. The in-session settings screen reads the same volume, display and sensitivity preferences. The last observed match result remains available after leaving a session for the lifetime of the application.

Training Grounds is an explicit offline choice. Escape pauses the lesson. Resume keeps the current step. Leaving early takes two actions in the pause screen. Completing the King objective or confirming an early exit leads back to MainMenu. Lobby, connection recovery and match screens have no training controls.

## Main files

- `Assets/Scenes/MainMenu.unity`, `MainMenuController.cs` and `MenuSessionRoute.cs` own application entry and scene transitions.
- `DragonlandMenuView.cs`, `PlaytestSettings.cs` and `MenuProfilePage.cs` implement the title pages.
- `MultiplayerLobbyPanel.cs`, `MultiplayerBootstrap.cs` and `MatchResultsScreen.cs` handle session UI, request handoff and results.
- `TutorialProgress.cs`, `TutorialFlow.cs`, `TutorialView.cs` and `TutorialAcceptanceProbe.cs` implement and exercise training entry and exit.
- Build Settings and `DemoWindowsBuild.cs` put MainMenu first. Session-specific development probes wait for the gameplay scene when launched through this entry point.

## Acceptance

1. Cold launch and visit Settings, change a preference, return, and reopen it. The battlefield, runner, gameplay HUD and tutorial must be absent.
2. Open Play, enter an invalid room code, and check the message without a scene change. Create a lobby, ready and start, then leave. Check the home screen and its controls.
3. Interrupt a client during a match. Verify recovery keeps training inaccessible and reconnect restores the session.
4. Launch training, pause, cancel an exit and resume. Confirm an exit on the second attempt. Replay and finish the King objective. Both exits must restore the menu with normal time and cursor.

Run `Tests/Standalone/RunMainMenu.ps1 -Executable Builds/M96/Dragonland.exe` against a Windows development player. It uses separate test profiles for the rendered menu-to-match flow, the early training exit and the full tutorial. The menu fixture submits real UI Toolkit button events, readies a private host with five bots, attempts to open training during the playing phase and verifies that disconnect unloads the battlefield. If Photon is unavailable, the fixture verifies the connection error returns to the title and exercises match isolation through a local Fusion session.

The M96 player passed all three flows in `Builds/MenuAcceptance-5dc3943e/` using a connected private host. The Editor reported zero compilation errors. The final development build reported a warning about the missing Unity Pipeline package runtime configuration.

The same build passed the multiplayer lobby suite in `Builds/OnlineAcceptance-a2f7e16b/`, including Quick Play, private and named lobbies, disconnect in the lobby and rejection of an additional client from a full six-player lobby.
