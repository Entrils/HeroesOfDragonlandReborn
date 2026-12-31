using Fusion;
using HeroesOfDragonland.Abilities;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.Profiles;
using HeroesOfDragonland.Progression;
using HeroesOfDragonland.Skills;
using HeroesOfDragonland.Stats;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    [DisallowMultipleComponent, RequireComponent(typeof(UIDocument))]
    public sealed class SessionSkillsPanel : MonoBehaviour
    {
        [SerializeField] private MultiplayerBootstrap bootstrap;
        private VisualElement window, content, backdrop;
        private Button toggle;
        private Label points, status;
        private BuildPresetPicker presetPicker;
        private SkillTreeView tree;
        private SkillDetailCard detail;
        private int selectedNode;
        private NetworkSessionSkills network;
        private System.Func<bool> offlineAvailable;
        private System.Action<string> skillBlocked;
        private bool CanRequest => offlineAvailable?.Invoke() ?? (network != null && network.CanRequest);

        internal void BindOffline(SessionSkills local, LocalGameplayInputGate input, InventoryEquipmentView bag,
            System.Func<bool> available, System.Action<string> blocked)
        {
            if (bootstrap || local.GetComponent<NetworkObject>() || !local.HasAuthority)
                throw new System.InvalidOperationException("Offline skills require a local avatar.");
            gate = input;
            inventory = bag;
            offlineAvailable = available;
            skillBlocked = blocked;
            Bind(null, local);
        }
        private SessionSkills skills;
        private SessionProgression progression;
        private CharacterStats stats;
        private AbilityCaster caster;
        private LocalGameplayInputGate gate;
        private GameplayHudPresenter hud;
        private InventoryEquipmentView inventory;
        private string feedback = "";
        private bool open, pending, quickRequest, confirming;
        internal bool IsOpen => open;
        private float nextRefresh, requestAt, feedbackUntil;
        private UIDocument document;
        private float originalOrder;
        private (long revision, int points, int mask, int language, bool available, bool dead) lastState;

        private void OnEnable()
        {
            document = GetComponent<UIDocument>();
            originalOrder = document.sortingOrder;
            gate = bootstrap != null ? bootstrap.GetComponent<LocalGameplayInputGate>() : null;
            hud = bootstrap != null ? bootstrap.GetComponentInChildren<GameplayHudPresenter>(true) : null;
            inventory = bootstrap != null ? bootstrap.GetComponentInChildren<InventoryEquipmentView>(true) : null;
            var root = document.rootVisualElement;
            root.Clear(); root.pickingMode = PickingMode.Ignore;
            root.style.flexGrow = 1; root.style.alignItems = Align.Center; root.style.justifyContent = Justify.Center;
            root.style.color = Color.white; root.style.fontSize = 15;
            toggle = new Button(() => SetOpen(!open)) { name = "SkillsShortcut" };
            HudMetalwork.StyleShortcut(toggle, false);
            root.Add(toggle);
            backdrop = HudMetalwork.WindowBackdrop(root);
            window = new VisualElement { name = "SessionSkillsWindow" };
            HudMetalwork.StyleWindow(window, true);
            window.style.backgroundColor = StyleKeyword.Null;
            var sheet = Resources.Load<StyleSheet>("Dragonland/SkillTree");
            if (sheet != null) window.styleSheets.Add(sheet);
            root.Add(window);
            var header = HudMetalwork.WindowHeader(L.Source("Session skills"));
            points = new Label(); points.AddToClassList("dl-points"); header.Add(points);
            presetPicker = new BuildPresetPicker(LocalPlayerProfile.Current, () => Refresh(true));
            header.Add(presetPicker);
            var close = new Button(() => SetOpen(false)) { name = "Close" };
            L.Bind(close, L.Source("Close"));
            HudGlass.Gloss(close);
            close.AddToClassList("dl-action"); header.Add(close); window.Add(header);
            var scroll = new ScrollView(ScrollViewMode.VerticalAndHorizontal) { name = "SkillScroll" };
            scroll.style.flexGrow = 1;
            scroll.style.minHeight = 0;
            content = scroll.contentContainer;
            content.style.flexGrow = 1;
            content.style.minWidth = 960;
            window.Add(scroll);
            // Keep the full tree in view at the HUD reference resolution, allow scrolling on narrower panels.
            scroll.contentViewport.RegisterCallback<GeometryChangedEvent>(evt =>
                content.style.width = Mathf.Max(960, evt.newRect.width));
            detail = new SkillDetailCard(Learn, () => Request(selectedNode, false), Cancel);
            content.Add(detail);
            status = new Label { name = "SkillStatus" };
            window.Add(status);
            SetOpen(false); toggle.style.display = DisplayStyle.None;
        }
        private void OnDisable() { SetOpen(false); Bind(null); }
        private void Update()
        {
#if UNITY_EDITOR || DEBUG
            if (ClosedAlphaFeedbackMenu.CapturesInput) return;
#endif
            if ((offlineAvailable != null && !CanRequest) || !Application.isFocused || (!open && inventory != null && inventory.IsOpen && inventory.Typing)) return;
            if (PlayerBindings.Pressed(PlayerControl.Skills)) SetOpen(!open);
            else if (open && PlayerBindings.Pressed(PlayerControl.Menu)) SetOpen(false);
        }
        private void LateUpdate()
        {
            if (toggle != null)
            {
                toggle.text = PlayerBindings.Hint(PlayerControl.Skills);
                toggle.tooltip = L.Tr("Skills") + " [" + toggle.text + "]";
            }
            NetworkSessionSkills found = null;
            var runner = bootstrap != null ? bootstrap.Runner : null;
            if (runner != null && runner.IsRunning && NetworkMatch.AllowsGameplay(runner) && runner.LocalPlayer != PlayerRef.None
                && runner.TryGetPlayerObject(runner.LocalPlayer, out var actor) && actor != null && actor.IsValid && actor.HasInputAuthority)
                found = actor.GetComponent<NetworkSessionSkills>();
            if (!ReferenceEquals(found, network)) Bind(found);
            if (pending && Time.unscaledTime - requestAt > 4)
                OnResolved(false, L.Tr("No response yet. Check skill state before retrying."));
            if (!open && !pending && skills != null && gate != null && !gate.IsBlocked && Application.isFocused)
                CheckQuickSkill();
            if (open && Time.unscaledTime >= nextRefresh) { Refresh(); nextRefresh = Time.unscaledTime + .1f; }
        }
        private void CheckQuickSkill()
        {
#if UNITY_EDITOR || DEBUG
            if (ClosedAlphaFeedbackMenu.CapturesInput) return;
#endif
            if (UnityEngine.Cursor.lockState != CursorLockMode.Locked || PlayerBindings.Suppressed) return;
            int index = SkillHotbar.PressedNode(skills);
            if (index < 0 || !CanRequest) return;
            if (!skills.CanActivate(index, out var reason))
            {
                if (hud != null) hud.SkillBlocked(reason);
                else skillBlocked?.Invoke(reason);
                return;
            }
            Request(index, false, quick: true);
        }

        private void Bind(NetworkSessionSkills value, SessionSkills local = null)
        {
            SetOpen(false);
            if (network != null) network.RequestResolved -= OnResolved;
            network = value; skills = value != null ? value.GetComponent<SessionSkills>() : local;
            if (network != null) network.RequestResolved += OnResolved;
            pending = quickRequest = false; feedback = "";
            tree?.RemoveFromHierarchy();
            tree = null;
            selectedNode = 0;
            if (skills != null)
            {
                progression = skills.GetComponent<SessionProgression>();
                stats = skills.GetComponent<CharacterStats>();
                caster = skills.GetComponent<AbilityCaster>();
                tree = new SkillTreeView(skills, Select);
                content.Insert(0, tree);
            }
            if (toggle != null) toggle.style.display = skills != null ? DisplayStyle.Flex : DisplayStyle.None;
        }
#if UNITY_EDITOR || DEBUG
        internal void CloseForFeedback() => SetOpen(false);
#endif
        internal void SetOpen(bool value)
        {
            bool wasOpen = open;
            open = value && skills != null && gate != null && CanRequest;
            if (open && inventory && inventory.IsOpen) inventory.GetComponent<InventoryEquipmentPresenter>()?.Close();
            if (wasOpen != open) HudGlass.RefreshUnderlay(transform.parent);
            if (document != null) document.sortingOrder = open ? Mathf.Max(100, originalOrder) : originalOrder;
            if (backdrop != null) backdrop.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (window != null) window.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (gate != null) gate.SetBlocked(this, open);
            confirming = false;
            if (open) Refresh(true);
        }

        internal void Select(int index)
        {
            selectedNode = index;
            feedback = "";
            Cancel();
        }

        private void Cancel()
        {
            confirming = false;
            Refresh(true);
        }

        internal void Learn()
        {
            if (pending || !open || !CanRequest || !skills.CanLearn(selectedNode, out _)) return;
            if (skills.GetDefinition(selectedNode).IsSpecialization && !confirming)
            {
                confirming = true;
                Refresh();
                return;
            }
            confirming = false;
            Request(selectedNode, true);
        }

        private void Refresh(bool force = false)
        {
            if (skills == null || tree == null || skills.GetDefinition(selectedNode) == null) return;
            bool available = CanRequest;
            var state = (progression.Revision, skills.SkillPoints, skills.LearnedMask, L.Current, available, stats.IsDead);
            if (force || state != lastState)
            {
                lastState = state;
                points.text = L.Format("Level {0}", progression.Level) + "   ·   " + L.Format("{0} skill points", skills.SkillPoints);
                tree.Refresh(selectedNode, presetPicker.Selected, available);
                if (!available || !skills.CanLearn(selectedNode, out _)) confirming = false;
            }
            detail.Refresh(skills, selectedNode, presetPicker.Selected, available && !pending, confirming);
            string magic = caster != null && caster.CastRemaining > 0 ? L.Format("Casting · {0:0.0} s", caster.CastRemaining)
                : caster != null && caster.ShieldRemaining > 0 ? L.Format("Shield {0:0} · {1:0.0} s", caster.ShieldCapacity, caster.ShieldRemaining) : "";
            string message = pending ? L.Tr("Waiting for server...") : !available ? L.Tr("Skills require an active match.")
                : Time.unscaledTime < feedbackUntil && feedback.Length > 0 ? feedback
                : presetPicker.Selected != null ? presetPicker.Advice
                : L.Tr("Skills and skill points reset each session. Requirements use base + allocated attributes.");
            status.text = magic.Length > 0 ? magic + "    " + message : message;
        }

        private void Request(int index, bool learning, bool quick = false)
        {
            if ((!open && !quick) || pending || !CanRequest) return;
            if (offlineAvailable != null)
            {
                string reason;
                bool accepted = learning ? skills.TryLearn(index, skills.SessionId, out reason)
                    : skills.TryActivate(index, skills.SessionId, out reason);
                if (quick && !accepted) skillBlocked?.Invoke(reason);
                feedback = accepted || quick ? "" : L.Tr(reason);
                feedbackUntil = Time.unscaledTime + 2.5f;
                if (open) Refresh(true);
                return;
            }
            quickRequest = quick;
            pending = true; requestAt = Time.unscaledTime;
            if (!(learning ? network.RequestLearn(index) : network.RequestActivate(index)))
                OnResolved(false, L.Tr("Request is unavailable."));
            if (open) Refresh();
        }

        private void OnResolved(bool accepted, string reason)
        {
            if (!pending) return;
            if (quickRequest && !accepted && hud != null) hud.SkillBlocked(reason);
            feedback = quickRequest ? "" : L.Tr(reason);
            feedbackUntil = Time.unscaledTime + 2.5f;
            pending = quickRequest = false;
            nextRefresh = 0;
        }
    }
}
