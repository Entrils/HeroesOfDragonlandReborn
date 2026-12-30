using UnityEngine.UIElements;
using Fusion;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.UI;
using HeroesOfDragonland.Platform;
using HeroesOfDragonland.Presentation;
using HeroesOfDragonland.Cosmetics;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    // Presentation depends on the session API; future matchmaking can use that same API.
    [DisallowMultipleComponent, RequireComponent(typeof(MultiplayerBootstrap))]
    public sealed class MultiplayerLobbyPanel : MonoBehaviour
    {
        private MultiplayerBootstrap bootstrap;
        private Vector2 scroll, matchMenuScroll;
        private GUIStyle messageStyle;
        private PlaytestSettings settings;
        private LocalGameplayInputGate inputGate;
        private SessionSkillsPanel skillsPanel;
        private InventoryEquipmentView inventoryPanel;
        private AudioSettingsView settingsHost;
        private bool settingsOpen, quitting;
        private UIDocument settingsDocument;
        private SettingsPage settingsPage;
        private MatchResultsScreen results => MatchResultsScreen.Current;
        private bool showHostTools;
        private void Awake()
        {
            bootstrap = GetComponent<MultiplayerBootstrap>();
            settings = GetComponent<PlaytestSettings>();
            inputGate = GetComponent<LocalGameplayInputGate>();
            skillsPanel = GetComponentInChildren<SessionSkillsPanel>(true);
            inventoryPanel = GetComponentInChildren<InventoryEquipmentView>(true);
            settingsHost = GetComponentInChildren<AudioSettingsView>(true);
        }

        public void SetSettingsOpen(bool value)
        {
            if (value == settingsOpen) return;
            if (value)
            {
                var panel = GetComponentInChildren<GameplayHudView>(true)?.GetComponent<UIDocument>()?.panelSettings;
                if (settings == null || panel == null) return;
                if (settingsHost != null) settingsDocument = settingsHost.GetComponent<UIDocument>();
                else
                {
                    var host = new GameObject("Match Settings");
                    host.SetActive(false);
                    host.transform.SetParent(transform, false);
                    settingsDocument = host.AddComponent<UIDocument>();
                    settingsDocument.panelSettings = panel;
                    host.SetActive(true);
                }
                settingsDocument.sortingOrder = 200;
                var root = settingsDocument.rootVisualElement;
                root.style.display = DisplayStyle.Flex;
                root.style.alignItems = Align.Center;
                root.style.justifyContent = Justify.Center;
                root.style.backgroundColor = new Color(.035f, .07f, .085f, .78f);
                settingsPage = new SettingsPage(settings, () => SetSettingsOpen(false));
                HudMetalwork.StyleWindow(settingsPage);
                root.Add(settingsPage);
                settingsPage.schedule.Execute(settingsPage.FocusTab);
            }
            else
            {
                settingsPage.Dismiss();
                settingsPage.RemoveFromHierarchy();
                if (settingsDocument != null)
                {
                    if (settingsDocument.rootVisualElement is { } root) root.style.display = DisplayStyle.None;
                    if (settingsHost == null) Destroy(settingsDocument.gameObject);
                }
                settingsDocument = null;
                settingsPage = null;
                settings.Save();
            }
            settingsOpen = value;
            PlayerBindings.SetSettingsOpen(value);
            inputGate?.SetBlocked(this, value);
        }

        private async void Quit()
        {
            if (quitting) return;
            quitting = true;
            settings?.Save();
            try
            {
                if (bootstrap.Running || bootstrap.Busy) await bootstrap.Disconnect();
            }
            finally
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        private void OnDisable()
        {
            SetSettingsOpen(false);
            results.Close();
        }

        private void LateUpdate()
        {
            if (!bootstrap.QueueIntro && MenuSessionRoute.OwnsBattlefield && bootstrap.Runner == null && !bootstrap.Busy && !bootstrap.CanReconnect)
                MenuSessionRoute.ReturnHome(bootstrap.NetworkMessage);
        }

        private void OnGUI()
        {
#if UNITY_EDITOR || DEBUG
            if (ClosedAlphaFeedbackMenu.CapturesInput) return;
#endif
            if (Application.isBatchMode || MenuSessionRoute.Loading || settingsOpen || bootstrap.QueueIntro) return;
            using var theme = DragonlandMenuSkin.Use();
            var match = GetComponent<NetworkFortressSpawner>()?.Match;
            bool valid = match != null && match.Object != null && match.Object.IsValid;
            if (bootstrap.MenuMatch && bootstrap.ConnectionState == NetworkConnectionState.Connected &&
                (!valid || match.State is MatchPhase.Boot or MatchPhase.Lobby or MatchPhase.ReturningToLobby)) return;
            bool inMatch = bootstrap.Running && valid && match.State != MatchPhase.Lobby
                && bootstrap.ConnectionState == NetworkConnectionState.Connected;
            int localParticipant = 0;
            if (valid && match.LatestResult != null && bootstrap.Runner.TryGetPlayerObject(bootstrap.Runner.LocalPlayer, out var avatar))
                localParticipant = avatar.GetComponent<NetworkTestPlayer>()?.ParticipantNumber ?? 0;
            if (valid) results.Observe(match.LatestResult, match.State == MatchPhase.Finished, localParticipant);
            if (valid && match.CanPlay) results.Close();
            if (results.IsOpen)
            {
                results.Draw();
                return;
            }
            if (skillsPanel?.IsOpen == true || inventoryPanel?.IsOpen == true) return;
            if (inMatch)
            {
                var camera = Camera.main;
                var battlefield = camera != null ? camera.GetComponent<HeroesOfDragonland.World.BattlefieldCamera>() : null;
                if (match.CanPlay && battlefield != null && battlefield.IsCaptured) return;
                bool canResume = match.CanPlay && battlefield != null && battlefield.CanResume;
                float menuWidth = Mathf.Min(canResume ? 352 : 238, Screen.width - 32);
                float menuHeight = Mathf.Min(canResume ? 338 : 218, Screen.height - 32);
                float top = canResume ? (Screen.height - menuHeight) * .5f : 16;
                if (canResume)
                {
                    Color previousTint = GUI.color;
                    GUI.color = new Color(.02f, .016f, .012f, .55f);
                    GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                    GUI.color = previousTint;
                }
                float left = canResume ? (Screen.width - menuWidth) * .5f : Screen.width - menuWidth - 16;
                GUILayout.BeginArea(new Rect(left, top, menuWidth, menuHeight), GUI.skin.box);
                matchMenuScroll = GUILayout.BeginScrollView(matchMenuScroll);
                if (canResume)
                {
                    DragonlandMenuSkin.Banner(L.Tr("Match menu"));
                    GUILayout.Space(10);
                    if (GUILayout.Button(L.Format("Resume [{0}]", PlayerBindings.Hint(PlayerControl.Resume)),
                        DragonlandMenuSkin.Primary, GUILayout.MinHeight(38))) battlefield.ResumeFromMenu();
                }
                if (settings != null && GUILayout.Button(L.Tr("Settings"))) SetSettingsOpen(true);
#if UNITY_EDITOR || DEBUG
                if (GUILayout.Button(L.Tr("Feedback"))) ClosedAlphaFeedbackMenu.Open();
#endif
                if (results.HasResult && GUILayout.Button(L.Tr("Match results"))) results.Open();
                if (GUILayout.Button(L.Tr("Leave match")) && !bootstrap.Busy) _ = bootstrap.Disconnect();
                if (GUILayout.Button(L.Tr("Quit game"))) Quit();
                GUILayout.EndScrollView();
                GUILayout.EndArea();
                return;
            }
            float width = Mathf.Min(740, Mathf.Max(1, Screen.width - 24));
            var bounds = new Rect((Screen.width - width) / 2, 24, width, Mathf.Min(620, Mathf.Max(1, Screen.height - 48)));
            GUILayout.BeginArea(bounds, GUI.skin.box);
            scroll = GUILayout.BeginScrollView(scroll);
            DragonlandMenuSkin.Banner(bootstrap.Running && !bootstrap.MenuMatch ? L.Tr("Multiplayer lobby") : L.Tr("Connection"));
            messageStyle ??= new GUIStyle(GUI.skin.label) { wordWrap = true };
            if (bootstrap.ConnectionState != NetworkConnectionState.Connected)
            {
                GUILayout.Label(NetworkFailureMessages.Title(bootstrap.ConnectionState), DragonlandMenuSkin.Section);
                GUILayout.Label(bootstrap.NetworkMessage, messageStyle);
            }
            if (!string.IsNullOrEmpty(bootstrap.RequestNotice)) GUILayout.Label(bootstrap.RequestNotice, messageStyle);
            if (bootstrap.ConnectionState == NetworkConnectionState.Reconnecting || bootstrap.ConnectionState == NetworkConnectionState.Interrupted || bootstrap.Busy)
            {
                if (GUILayout.Button(L.Tr("Cancel connection / Leave"))) _ = bootstrap.Disconnect();
            }
            bool previous = GUI.enabled;
            GUI.enabled = !bootstrap.Busy;
            if (!bootstrap.Running)
            {
                if (bootstrap.CanReconnect && GUILayout.Button(L.Tr("Reconnect to previous match"))) _ = bootstrap.Reconnect();
                if (!bootstrap.Busy && GUILayout.Button(L.Tr("Main menu"))) MenuSessionRoute.ReturnHome();
            }
            else if (!bootstrap.MenuMatch)
            {
                string region = string.IsNullOrEmpty(bootstrap.Region) ? "" : " · " + bootstrap.Region.ToUpperInvariant();
                GUILayout.Label(bootstrap.IsRankedQueue ? "Ranked | 3v3" + region
                    : bootstrap.SessionKind == OnlineSessionKind.QuickPlay ? "Quick Play · 3v3" + region
                    : bootstrap.SessionKind == OnlineSessionKind.PrivateMatch ? "Private match" + region
                    : "Custom lobby · " + bootstrap.DisplayRoom + region);
                if (bootstrap.SessionKind == OnlineSessionKind.PrivateMatch)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(L.Tr("Room code") + "  " + bootstrap.DisplayRoom, DragonlandMenuSkin.Section);
                    if (GUILayout.Button(L.Tr("Copy room code"), GUILayout.Width(132))) GUIUtility.systemCopyBuffer = bootstrap.DisplayRoom;
                    GUILayout.EndHorizontal();
                    if (valid && match.State == MatchPhase.Lobby && GamePlatform.Current.SupportsInvites
                        && GUILayout.Button(L.Tr("Invite friends"))) GamePlatform.Current.TryShowInvite(bootstrap.DisplayRoom);
                }
                if (valid)
                {
                    bool columns = width >= 600;
                    if (columns) GUILayout.BeginHorizontal();
                    foreach (var team in new[] { HeroesOfDragonland.Teams.TeamId.TeamA, HeroesOfDragonland.Teams.TeamId.TeamB })
                    {
                        if (columns) GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width((width - 72) * .5f));
                        else GUILayout.BeginVertical(GUI.skin.box);
                        bool blue = team == HeroesOfDragonland.Teams.TeamId.TeamA;
                        GUILayout.Label(blue ? L.Tr("TEAM A") : L.Tr("TEAM B"), blue ? DragonlandMenuSkin.BlueTeam : DragonlandMenuSkin.RedTeam);
                        int count = 0;
                        foreach (var slot in match.LobbyPlayers)
                        {
                            if (slot.Team != team) continue;
                            count++;
                            GUILayout.Label((slot.IsBot ? L.Tr("Bot") : slot.Player.ToString())
                                + (slot.Player == bootstrap.Runner.LocalPlayer && !slot.IsBot ? " (you)" : "")
                                + " / " + (slot.Ready ? L.Tr("Ready") : L.Tr("Not ready"))
                                + (slot.HasAvatar ? EmblemSuffix(slot.Player) : " / preparing avatar"));
                        }
                        for (; count < 3; count++) GUILayout.Label(L.Tr("Open slot"));
                        GUILayout.EndVertical();
                    }
                    if (columns) GUILayout.EndHorizontal();
                    if (GUILayout.Button(match.LocalReady ? L.Tr("Set Not Ready") : L.Tr("Set Ready"), match.LocalReady ? GUI.skin.button : DragonlandMenuSkin.Primary)) match.RPC_SetReady(!match.LocalReady);
                    if (match.IsServerOwner)
                    {
                        if (match.CanManageLobby && GUILayout.Button(showHostTools ? L.Tr("Hide host tools") : L.Tr("Host tools")))
                            showHostTools = !showHostTools;
                        if (match.CanManageLobby && showHostTools)
                        {
                            bool shortMatch = GUILayout.Toggle(match.AllowShortMatch, L.Tr("Allow short match (ready players on both teams)"));
                            if (shortMatch != match.AllowShortMatch) match.SetShortMatch(shortMatch);
                            GetComponent<DeveloperBotService>()?.DrawControls();
                        }
                        GUILayout.Label(L.Tr("All humans must be ready. Both teams must have an avatar."));
                        GUI.enabled = !bootstrap.Busy && match.CanStartLobby;
                        if (GUILayout.Button(L.Tr("Start match"), DragonlandMenuSkin.Primary)) match.TryStartLobby();
                        GUI.enabled = !bootstrap.Busy;
                        if (match.PreparationError.ToString().Length > 0 && GUILayout.Button(L.Tr("Retry preparation"))) match.RetryPreparation();
                    }
                    else GUILayout.Label(L.Tr("Waiting for host to start."));
                    if (match.PreparationError.ToString().Length > 0) GUILayout.Label(match.PreparationError.ToString());
                }
                else GUILayout.Label(L.Tr("Preparing lobby..."));
                if (GUILayout.Button(L.Tr("Leave lobby"))) _ = bootstrap.Disconnect();
            }
            GUI.enabled = previous;
            if (results.HasResult && GUILayout.Button(L.Tr("Last match results"))) results.Open();
            if (settings != null && GUILayout.Button(L.Tr("Settings"))) SetSettingsOpen(true);
#if UNITY_EDITOR || DEBUG
            if (GUILayout.Button(L.Tr("Feedback"))) ClosedAlphaFeedbackMenu.Open();
#endif
            if (GUILayout.Button(L.Tr("Quit game"))) Quit();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private string EmblemSuffix(PlayerRef slot)
        {
            if (!bootstrap.Runner.TryGetPlayerObject(slot, out var actor) || !actor.TryGetComponent<NetworkTestPlayer>(out var player))
                return "";
            var loadout = player.Cosmetics;
            var appearance = player.Appearance;
            var banner = loadout.Get(CosmeticCategory.Banner);
            var emblem = loadout.Get(CosmeticCategory.Emblem);
            string emblemLabel = emblem?.Name;
            if (emblemLabel == null && appearance.Get(AppearanceSlot.Emblem) != 0)
                emblemLabel = appearance.Label(AppearanceSlot.Emblem);
            return (banner == null ? "" : " / " + banner.Name) + (emblemLabel == null ? "" : " / " + emblemLabel);
        }

    }
}
