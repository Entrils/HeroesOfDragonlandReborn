#if UNITY_EDITOR || DEBUG
using System;
using System.Globalization;
using HeroesOfDragonland.Development;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace HeroesOfDragonland.UI
{
    [DefaultExecutionOrder(-150), DisallowMultipleComponent]
    public sealed class ClosedAlphaFeedbackMenu : MonoBehaviour
    {
        private const int FeedbackWindowId = 0x484F4452;
        private static readonly string[] Categories = { "Bug", "Balance Issue", "UX Problem", "Network Problem", "Visual Problem", "Other" };
        private static ClosedAlphaFeedbackMenu instance;
        public static bool IsOpen => instance != null && instance.context != null;
        internal static bool CapturesInput => instance != null && (IsOpen || instance.closedFrame == Time.frameCount);
        private readonly FeedbackLogBuffer logBuffer = new();
        private FeedbackSubmission submission;
        private FeedbackContext context;
        private FeedbackDiagnostic[] diagnostics;
        private LocalGameplayInputGate gate;
        private TutorialFlow tutorial;
        private TutorialFlow.Panel previousTutorialPanel;
        private PlayerController offlineController;
        private CursorLockMode previousCursorLock;
        private bool previousCursorVisible;
        private int closedFrame = -1;
        private int category;
        private string details = "", status = "";
        private bool saved, attachLogs, showLogs;
        private Vector2 scroll;
        private GUIStyle wrapped, heading, detailArea;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (Application.isBatchMode || (!Application.isEditor && !Debug.isDebugBuild) || instance != null) return;
            var host = new GameObject("Closed Alpha Feedback");
            DontDestroyOnLoad(host);
            host.AddComponent<ClosedAlphaFeedbackMenu>();
        }

        private void Awake()
        {
            instance = this;
            submission = new FeedbackSubmission(new LocalFeedbackSink(LocalFeedbackSink.DefaultDirectory));
        }

        private void OnEnable()
        {
            Application.logMessageReceived += logBuffer.Receive;
            SceneManager.activeSceneChanged += OnSceneChanged;
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= logBuffer.Receive;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            Close();
        }

        private void OnDestroy() { if (instance == this) instance = null; }
        private void OnSceneChanged(Scene previous, Scene next) => Dismiss(restoreCursor: false);

        private void Update()
        {
            if (!Application.isFocused) return;
            if (IsOpen && (PlayerBindings.Pressed(PlayerControl.Menu) || PlayerBindings.Pressed(PlayerControl.Feedback))) Close();
            else if (!IsOpen && PlayerBindings.Pressed(PlayerControl.Feedback)) OpenForm();
        }

        public static void Open() => instance?.OpenForm();

        private void OpenForm()
        {
            if (IsOpen) return;
            var bootstrap = FindAnyObjectByType<MultiplayerBootstrap>();
            tutorial = FindAnyObjectByType<TutorialFlow>();
            var local = tutorial != null ? tutorial.Stats?.GetComponent<PlayerController>()
                : bootstrap == null ? FindAnyObjectByType<PlayerController>() : null;
            context = FeedbackContext.Capture(bootstrap, local);
            diagnostics = logBuffer.Snapshot();
            details = status = "";
            saved = showLogs = false;
            attachLogs = diagnostics.Length > 0;
            category = 0;
            scroll = Vector2.zero;
            previousCursorLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;

            if (bootstrap != null)
            {
                gate = bootstrap.GetComponent<LocalGameplayInputGate>();
                if (gate == null) gate = bootstrap.gameObject.AddComponent<LocalGameplayInputGate>();
                gate.SetBlocked(this, true);
                FindAnyObjectByType<InventoryEquipmentPresenter>()?.Close();
                FindAnyObjectByType<SessionSkillsPanel>()?.CloseForFeedback();
            }
            if (tutorial != null && tutorial.Step != TutorialFlow.Lesson.Finished)
            {
                previousTutorialPanel = tutorial.OpenPanel;
                tutorial.SetPanel(TutorialFlow.Panel.Pause);
            }
            else if (local != null && local.enabled)
            {
                offlineController = local;
                local.enabled = false;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void Close() => Dismiss(restoreCursor: true);

        private void Dismiss(bool restoreCursor)
        {
            if (context == null) return;
            closedFrame = Time.frameCount;
            context = null;
            details = status = "";
            diagnostics = null;
            if (gate != null)
            {
                gate.SetBlocked(this, false);
                // BattlefieldCamera owns the lock and may have left gameplay while the form was open.
                restoreCursor = false;
            }
            if (tutorial != null && tutorial.OpenPanel == TutorialFlow.Panel.Pause)
                tutorial.SetPanel(previousTutorialPanel);
            if (offlineController != null) offlineController.enabled = true;
            gate = null;
            tutorial = null;
            offlineController = null;
            if (restoreCursor && Application.isFocused)
            {
                Cursor.lockState = previousCursorLock;
                Cursor.visible = previousCursorVisible;
            }
        }

        public bool Submit(FeedbackCategory chosen, string text, bool includeLogs)
        {
            if (context == null || saved) return false;
            saved = submission.TrySubmit(chosen, text, context, includeLogs ? diagnostics : null, out status);
            if (saved) details = "";
            return saved;
        }

        private void OnGUI()
        {
            if (context == null) return;
            int previousDepth = GUI.depth;
            GUI.depth = -100;
            float width = Mathf.Max(1, Mathf.Min(600, Screen.width - 24));
            float height = Mathf.Max(1, Mathf.Min(530, Screen.height - 24));
            var bounds = new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height);
            var tint = GUI.color;
            GUI.color = new Color(.018f, .022f, .03f, .74f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = new Color(.055f, .072f, .093f, 1);
            GUI.DrawTexture(bounds, Texture2D.whiteTexture);
            GUI.color = tint;
            GUI.ModalWindow(FeedbackWindowId, bounds, DrawForm, "");
            GUI.depth = previousDepth;
        }

        private void DrawForm(int id)
        {
            wrapped ??= new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 14 };
            heading ??= new GUIStyle(wrapped) { fontSize = 23, fontStyle = FontStyle.Bold };
            detailArea ??= new GUIStyle(GUI.skin.textArea) { wordWrap = true, fontSize = 14 };
            GUILayout.BeginVertical();
            GUILayout.Label("Closed Alpha Feedback", heading);
            if (saved)
            {
                GUILayout.Label(status, wrapped);
                if (GUILayout.Button("Close", GUILayout.Height(32))) Close();
                GUILayout.EndVertical();
                return;
            }
            scroll = GUILayout.BeginScrollView(scroll);
            category = GUILayout.SelectionGrid(category, Categories, 2, GUILayout.MinHeight(88));
            GUILayout.Space(10);
            GUILayout.Label("Details (optional)", wrapped);
            GUILayout.Label("Describe what happened. Leave out passwords, account details and personal information.", wrapped);
            details = GUILayout.TextArea(details, FeedbackSubmission.MaximumDetailsLength, detailArea, GUILayout.MinHeight(70));
            GUILayout.Space(10);
            GUILayout.Label("Attached game context", wrapped);
            string ping = context.pingMilliseconds < 0 ? "Unavailable" : context.pingMilliseconds + " ms";
            string position = context.hasPosition ? context.position.ToString("F1", CultureInfo.InvariantCulture) : "Unavailable";
            GUILayout.Label($"Version {context.gameVersion}  ·  {context.scene}  ·  {context.matchState}\n"
                + $"{context.localTeam}  ·  Ping {ping}  ·  {context.equippedWeapon}\nPosition {position}", wrapped);
            if (diagnostics.Length > 0)
            {
                attachLogs = GUILayout.Toggle(attachLogs, $"Attach recent diagnostics ({diagnostics.Length})");
                if (GUILayout.Button(showLogs ? "Hide diagnostics" : "Review diagnostics")) showLogs = !showLogs;
                if (showLogs)
                    foreach (var entry in diagnostics)
                        GUILayout.Label($"{entry.secondsBeforeOpening}s ago  ·  {entry.area}  ·  {entry.severity}  ·  {entry.code}  ×{entry.occurrences}", wrapped);
            }
            GUILayout.EndScrollView();
            if (status.Length > 0) GUILayout.Label(status, wrapped);
            GUILayout.BeginHorizontal();
            bool cancel = GUILayout.Button("Cancel", GUILayout.Height(32));
            bool save = GUILayout.Button("Save feedback", GUILayout.Height(32));
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            if (cancel) Close();
            else if (save) Submit((FeedbackCategory)category, details, attachLogs);
        }
    }
}
#endif
