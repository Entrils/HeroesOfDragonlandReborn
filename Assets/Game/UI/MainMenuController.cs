using Fusion;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Platform;
using HeroesOfDragonland.Profiles;
using HeroesOfDragonland.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    [RequireComponent(typeof(UIDocument), typeof(PlaytestSettings))]
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private NetworkObject previewPlayer;
        internal NetworkObject PreviewPlayer => previewPlayer;
        private DragonlandMenuView menu;
        private MenuProfilePage profile;
#if UNITY_EDITOR || DEBUG
        internal MenuProfilePage ProfilePage => profile;
#endif
        private PlaytestSettings settings;
        private IGamePlatform platform;
        private Vector2 profileScroll;
        private string notice;
        private MatchResultsScreen Results => MatchResultsScreen.Current;

        private void Start()
        {
            if (MenuSessionRoute.TryCommandLineStartup()) return;
            if (Application.isBatchMode)
            {
#if UNITY_EDITOR || DEBUG
                if (MenuQueueProbe.Selection is { } test) Search(MenuSessionRoute.TakeQueue() ?? test);
#endif
                return;
            }
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            profile = new MenuProfilePage(previewPlayer);
            settings = GetComponent<PlaytestSettings>();
            notice = MenuSessionRoute.Notice;
            menu = new DragonlandMenuView(GetComponent<UIDocument>().rootVisualElement, new DragonlandMenuView.Actions
            {
                PlayUnranked = () => Search(OnlineSessionKind.QuickPlay),
#if UNITY_EDITOR
                PlayLocal = () => MenuSessionRoute.Enter(session => session.GetComponent<DeveloperBotService>().StartLocalMatch(fillLobby: true)),
#endif
                PlayRanked = () => Search(OnlineSessionKind.Ranked),
                CreatePrivate = () => MenuSessionRoute.Enter(session => session.CreatePrivateMatch()),
                JoinPrivate = JoinPrivate,
                CreateCustom = name => Custom(name, true),
                JoinCustom = name => Custom(name, false),
                Training = TutorialProgress.Open,
                Profile = () => { profileScroll = default; profile.Open(); },
                Settings = settings,
                Results = Results.Open,
#if UNITY_EDITOR || DEBUG
                Feedback = ClosedAlphaFeedbackMenu.Open,
#endif
                Quit = Quit
            }, "dragonland");
            if (MenuSessionRoute.TakeQueue() is { } retry) Search(retry);
        }

        private MenuQueue queue;
        private void Search(OnlineSessionKind kind)
        {
            if (queue != null || MenuSessionRoute.Loading) return;
            notice = "";
            queue = MenuQueue.Begin(kind, GetComponent<UIDocument>().panelSettings, (message, retry) =>
            {
                notice = message;
                queue = null;
                if (retry) Search(kind);
            });
        }

        private void LateUpdate()
        {
            if (menu == null) return;
            if (platform != GamePlatform.Current)
            {
                UnbindPlatform();
                platform = GamePlatform.Current;
                platform.PrivateRoomJoinRequested += JoinPrivate;
                platform.SetPresence(new PlatformPresence(PlatformActivity.Menu, PlatformQueue.None));
                foreach (var id in LocalPlayerProfile.Current.AchievementIds)
                    if (AchievementRules.IsKnown(id)) platform.TryUnlockAchievement(id);
            }
            if (profile.IsOpen || Results.IsOpen
#if UNITY_EDITOR || DEBUG
                || ClosedAlphaFeedbackMenu.IsOpen
#endif
            ) { menu.Hide(); return; }
            menu.Refresh(MenuSessionRoute.Loading || queue != null, Application.CanStreamedLevelBeLoaded(TutorialProgress.ScenePath),
                TutorialProgress.TutorialCompleted, Results.HasResult, GamePlatform.DisplayName,
                MenuSessionRoute.Loading ? L.Tr("Loading...") : notice, LocalPlayerProfile.Current.Data.Ranked,
                LocalPlayerProfile.Current.Account);
        }

        private void JoinPrivate(string code)
        {
            if (queue != null) return;
            if (OnlineMatchmaking.TryPrivateRoom(code, out _)) MenuSessionRoute.Enter(session => session.JoinPrivateMatch(code));
            else notice = L.Tr("Enter the 10-character room code from the host.");
        }

        private void Custom(string name, bool host)
        {
            if (OnlineMatchmaking.CustomRoom(name) != null) MenuSessionRoute.Enter(session => session.CustomLobby(name, host));
            else notice = L.Tr("Enter a custom lobby name of 1-48 characters.");
        }

        private void OnGUI()
        {
            if (menu == null || MenuSessionRoute.Loading) return;
#if UNITY_EDITOR || DEBUG
            if (ClosedAlphaFeedbackMenu.CapturesInput) return;
#endif
            if (!Results.IsOpen && !profile.IsOpen) return;
            using var theme = DragonlandMenuSkin.Use();
            DragonlandMenuSkin.Backdrop();
            if (Results.IsOpen) { Results.Draw(); return; }
            bool editing = profile.EditingAppearance;
            float width = Mathf.Min(editing ? 1100 : 520, Screen.width - 24);
            float height = editing ? Mathf.Min(760, Screen.height - 24) : Screen.height - 48;
            GUILayout.BeginArea(new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height), GUI.skin.box);
            if (!editing) profileScroll = GUILayout.BeginScrollView(profileScroll);
            profile.Draw();
            if (!editing) GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void Quit()
        {
            settings.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void UnbindPlatform()
        {
            if (platform == null) return;
            platform.PrivateRoomJoinRequested -= JoinPrivate;
            platform.ClearPresence();
            platform = null;
        }

        private void OnDestroy()
        {
            HeroesOfDragonland.Player.PlayerBindings.SetSettingsOpen(false);
            profile?.Close();
            Results.Close();
            UnbindPlatform();
        }
    }
}
