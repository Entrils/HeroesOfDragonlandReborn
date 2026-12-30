using Fusion;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.Profiles;
using HeroesOfDragonland.Skills;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    [DisallowMultipleComponent, RequireComponent(typeof(UIDocument))]
    public sealed class SessionSkillsPanel : MonoBehaviour
    {
        [SerializeField] private MultiplayerBootstrap bootstrap;
        private VisualElement window;
        private Button toggle;
        private Label points, status;
        private BuildPresetPicker presetPicker;
        private readonly Label[] names = new Label[SessionSkills.Capacity], ranks = new Label[SessionSkills.Capacity];
        private readonly Label[] descriptions = new Label[SessionSkills.Capacity], blockers = new Label[SessionSkills.Capacity];
        private readonly Button[] learn = new Button[SessionSkills.Capacity], use = new Button[SessionSkills.Capacity];
        private readonly VisualElement[] cards = new VisualElement[SessionSkills.Capacity];
        private readonly Button[] branches = new Button[4];
        private static readonly string[] BranchNames = { L.Source("Warrior"), L.Source("Agility"), L.Source("Magic"), L.Source("Survival") };
        private SkillBranch branch;
        private readonly SkillMedallion[] nodes = new SkillMedallion[SessionSkills.Capacity];
        private int selectedNode = -1;
        private Image selectedIcon;
        private NetworkSessionSkills network;
        private SessionSkills skills;
        private LocalGameplayInputGate gate;
        private GameplayHudPresenter hud;
        private bool quickRequest;
        private string feedback = "";
        private bool open, pending;
        internal bool IsOpen => open;
        private float nextRefresh, requestAt;
        private UIDocument document;
        private VisualElement backdrop;
        private float originalOrder;
        private void OnEnable()
        {
            document = GetComponent<UIDocument>();
            originalOrder = document.sortingOrder;
            gate = bootstrap != null ? bootstrap.GetComponent<LocalGameplayInputGate>() : null;
            hud = bootstrap != null ? bootstrap.GetComponentInChildren<GameplayHudPresenter>(true) : null;
            var root = document.rootVisualElement;
            root.Clear(); root.pickingMode = PickingMode.Ignore;
            root.style.flexGrow = 1; root.style.alignItems = Align.Center; root.style.justifyContent = Justify.Center;
            root.style.color = Color.white; root.style.fontSize = 15;
            toggle = new Button(() => SetOpen(!open)) { name = "SkillsShortcut" };
            HudMetalwork.StyleShortcut(toggle, false);
            root.Add(toggle);
            backdrop = HudMetalwork.WindowBackdrop(root);
            window = new VisualElement { name = "SessionSkillsWindow" };
            window.style.width = Length.Percent(94); window.style.maxWidth = 1180;
            window.style.height = Length.Percent(89); window.style.maxHeight = 840;
            HudMetalwork.StyleWindow(window, true);
            window.style.paddingLeft = window.style.paddingRight = 16;
            window.style.paddingTop = window.style.paddingBottom = 12; root.Add(window);
            var header = HudMetalwork.WindowHeader(L.Source("Session skills"));
            points = new Label(); points.AddToClassList("dl-points"); header.Add(points);
            var close = new Button(() => SetOpen(false)) { name = "Close" };
            L.Bind(close, L.Source("Close"));
            HudGlass.Gloss(close);
            close.AddToClassList("dl-action"); header.Add(close); window.Add(header);
            window.Add(L.Label("Skills and skill points reset each session. Requirements use base + allocated attributes."));
            presetPicker = new BuildPresetPicker(LocalPlayerProfile.Current, Refresh);
            presetPicker.style.flexShrink = 0;
            var tabs = new VisualElement();
            tabs.style.flexShrink = 0;
            tabs.style.flexDirection = FlexDirection.Row;
            tabs.style.flexWrap = Wrap.Wrap;
            for (int i = 0; i < branches.Length; i++)
            {
                var selected = (SkillBranch)i;
                branches[i] = new Button(() => { branch = selected; Refresh(); });
                HudGlass.Gloss(branches[i]);
                branches[i].AddToClassList("dl-branch");
                tabs.Add(branches[i]);
            }
            window.Add(tabs);
            HudMetalwork.Inlay(window);
            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexGrow = 1;
            body.style.minHeight = 0;
            window.Add(body);
            var choices = new ScrollView(ScrollViewMode.Vertical);
            choices.style.width = Length.Percent(48);
            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            choices.Add(grid);
            body.Add(choices);
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.width = Length.Percent(52);
            body.Add(scroll);
            selectedIcon = ForgeIcons.Create(105);
            HudGlass.Round(selectedIcon, 52);
            selectedIcon.style.alignSelf = Align.Center;
            scroll.Add(selectedIcon);
            for (int i = 0; i < SessionSkills.Capacity; i++)
            {
                int index = i;
                nodes[i] = new SkillMedallion(() => { selectedNode = index; Refresh(); });
                grid.Add(nodes[i]);
                var card = cards[i] = new VisualElement(); card.AddToClassList("dl-skill-card");
                var top = new VisualElement(); top.AddToClassList("dl-skill-top");
                names[i] = new Label(); names[i].AddToClassList("dl-skill-name"); top.Add(names[i]);
                ranks[i] = new Label(); ranks[i].AddToClassList("dl-rank"); top.Add(ranks[i]); card.Add(top);
                descriptions[i] = new Label(); descriptions[i].style.whiteSpace = WhiteSpace.Normal; card.Add(descriptions[i]);
                blockers[i] = new Label(); blockers[i].style.whiteSpace = WhiteSpace.Normal;
                blockers[i].style.color = new Color(1, .77f, .34f); card.Add(blockers[i]);
                var buttons = new VisualElement(); buttons.style.flexDirection = FlexDirection.Row;
                learn[i] = new Button(() => Request(index, true)) { text = L.Tr("Learn") };
                use[i] = new Button(() => Request(index, false)) { text = L.Tr("Use") };
                learn[i].AddToClassList("dl-action"); learn[i].AddToClassList("dl-learn");
                use[i].AddToClassList("dl-action");
                HudGlass.Gloss(learn[i]);
                HudGlass.Gloss(use[i]);
                buttons.Add(learn[i]); buttons.Add(use[i]); card.Add(buttons); scroll.Add(card);
            }
            scroll.Add(presetPicker);
            status = new Label(); status.style.whiteSpace = WhiteSpace.Normal; status.style.marginTop = 8; window.Add(status);
            SetOpen(false); toggle.style.display = DisplayStyle.None;
        }
        private void OnDisable() { SetOpen(false); Bind(null); }
        private void Update()
        {
#if UNITY_EDITOR || DEBUG
            if (ClosedAlphaFeedbackMenu.CapturesInput) return;
#endif
            if (!Application.isFocused) return;
            if (PlayerBindings.Pressed(PlayerControl.Skills)) SetOpen(!open);
            else if (open && PlayerBindings.Pressed(PlayerControl.Menu)) SetOpen(false);
        }
        private void LateUpdate()
        {
            if (toggle != null)
            {
                toggle.text = PlayerBindings.Hint(PlayerControl.Skills);
                toggle.tooltip = "Skills [" + toggle.text + "]";
            }
            NetworkSessionSkills found = null;
            var runner = bootstrap != null ? bootstrap.Runner : null;
            if (runner != null && runner.IsRunning && runner.LocalPlayer != PlayerRef.None
                && runner.TryGetPlayerObject(runner.LocalPlayer, out var actor) && actor != null && actor.IsValid && actor.HasInputAuthority)
                found = actor.GetComponent<NetworkSessionSkills>();
            if (!ReferenceEquals(found, network)) Bind(found);
            if (pending && Time.unscaledTime - requestAt > 4)
                OnResolved(false, "No response yet. Check skill state before retrying.");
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
            if (index < 0 || network == null || !network.CanRequest) return;
            if (!skills.CanActivate(index, out var reason))
            {
                if (hud != null) hud.SkillBlocked(reason);
                return;
            }
            Request(index, false, quick: true);
        }

        private void Bind(NetworkSessionSkills value)
        {
            SetOpen(false);
            if (network != null) network.RequestResolved -= OnResolved;
            network = value; skills = value != null ? value.GetComponent<SessionSkills>() : null;
            if (network != null) network.RequestResolved += OnResolved;
            pending = quickRequest = false; feedback = "";
            if (toggle != null) toggle.style.display = skills != null ? DisplayStyle.Flex : DisplayStyle.None;
        }
#if UNITY_EDITOR || DEBUG
        internal void CloseForFeedback() => SetOpen(false);
#endif
        private void SetOpen(bool value)
        {
            bool wasOpen = open;
            open = value && skills != null && gate != null;
            if (wasOpen != open) HudGlass.RefreshUnderlay(transform.parent);
            if (document != null) document.sortingOrder = open ? Mathf.Max(100, originalOrder) : originalOrder;
            if (backdrop != null) backdrop.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (window != null) window.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (gate != null) gate.SetBlocked(this, open);
            if (open) Refresh();
        }
        private void Refresh()
        {
            if (skills == null) return;
            points.text = L.Format("{0} skill points", skills.SkillPoints);
            bool available = !pending && network.CanRequest;
            var preset = presetPicker.Selected;
            for (int i = 0; i < branches.Length; i++)
            {
                var tab = (SkillBranch)i;
                bool hasPriority = false;
                if (preset != null)
                    for (int index = 0; index < skills.NodeCount && !hasPriority; index++)
                    {
                        var node = skills.GetDefinition(index);
                        hasPriority = node != null && node.Branch == tab && preset.SkillPriority(node, out _) > 0;
                    }
                branches[i].text = hasPriority ? L.Format("{0} (preset)", L.Tr(BranchNames[i])) : L.Tr(BranchNames[i]);
                branches[i].EnableInClassList("dl-branch-selected", tab == branch);
            }
            var selection = skills.GetDefinition(selectedNode);
            if (selection == null || selection.Branch != branch) selectedNode = -1;
            if (selectedNode < 0) selectedIcon.style.display = DisplayStyle.None;
            for (int i = 0; i < SessionSkills.Capacity; i++)
            {
                var definition = skills.GetDefinition(i);
                bool visible = definition != null && definition.Branch == branch;
                nodes[i].style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (visible && selectedNode < 0) selectedNode = i;
                cards[i].style.display = visible && selectedNode == i ? DisplayStyle.Flex : DisplayStyle.None;
                if (!visible) continue;
                bool canLearn = skills.CanLearn(i, out string learnReason), canUse = skills.CanActivate(i, out string useReason);
                int rank = skills.GetRank(i);
                nodes[i].ShowSkill(definition, rank, selectedNode == i, canLearn);
                if (i != selectedNode) continue;
                ForgeIcons.Skill(selectedIcon, definition);
                string blocker = rank == definition.MaxRank && definition.Kind == SkillKind.Active ? useReason : learnReason;
                learn[i].text = rank == 0 ? L.Tr("Learn") : L.Tr("Rank up");
                learn[i].style.display = rank < definition.MaxRank ? DisplayStyle.Flex : DisplayStyle.None;
                blockers[i].text = blocker;
                blockers[i].style.display = string.IsNullOrEmpty(blocker) ? DisplayStyle.None : DisplayStyle.Flex;
                string requirements = "Level " + definition.RequiredLevel;
                foreach (var requirement in definition.Requirements) requirements += ", " + requirement.Stat + " " + requirement.MinimumValue;
                foreach (var prerequisite in definition.Prerequisites)
                    requirements += $", {prerequisite.Skill.DisplayName} rank {prerequisite.Rank}";
                int targetRank = 0;
                int priority = preset?.SkillPriority(definition, out targetRank) ?? 0;
                string recommendation = priority > 0 ? $" | Preset #{priority}, target rank {targetRank}" : "";
                string hint = definition.Kind == SkillKind.Active ? SkillHotbar.KeyHint(skills, i) : "";
                names[i].text = L.Tr(definition.DisplayName) + (hint.Length > 0 ? $"   [{hint}]" : "");
                ranks[i].text = definition.Kind + "   ·   Rank " + rank + " / " + definition.MaxRank;
                cards[i].EnableInClassList("dl-learned", rank > 0);
                descriptions[i].text = L.Tr(definition.Description) + recommendation + "\n\nRequires: " + requirements + " | Points: " + definition.PointCost
                    + (definition.Kind == SkillKind.Active ? " | Mana: " + skills.ManaCost(definition).ToString("0.##") + " | Cooldown: " + skills.Cooldown(definition).ToString("0.##") + "s" : "")
                    + (definition.Ability != null ? " | Cast: " + definition.Ability.CastTime + "s | Range: " + definition.Ability.Range + "m" : "")
                    + (skills.CooldownRemaining(i) > 0 ? "\nReady in " + skills.CooldownRemaining(i).ToString("0.0") + "s" : "");
                learn[i].SetEnabled(available && canLearn); use[i].SetEnabled(available && canUse);
                use[i].style.display = definition.Kind == SkillKind.Active ? DisplayStyle.Flex : DisplayStyle.None;
            }
            var caster = skills.GetComponent<HeroesOfDragonland.Abilities.AbilityCaster>();
            string magic = caster != null ? (caster.CastRemaining > 0 ? "Casting: " + caster.CastRemaining.ToString("0.0") + "s. " : "")
                + (caster.ShieldRemaining > 0 ? "Shield: " + caster.ShieldCapacity.ToString("0") + " / " + caster.ShieldRemaining.ToString("0.0") + "s. " : "") : "";
            status.text = magic + (pending ? "Waiting for server..." : !network.CanRequest ? "Skills require an active match." : feedback);
        }
        private void Request(int index, bool learning, bool quick = false)
        {
            if ((!open && !quick) || pending || network == null) return;
            quickRequest = quick;
            pending = true; requestAt = Time.unscaledTime;
            if (!(learning ? network.RequestLearn(index) : network.RequestActivate(index))) OnResolved(false, "Request is unavailable.");
            if (open) Refresh();
        }
        private void OnResolved(bool accepted, string reason)
        {
            if (quickRequest && !accepted && hud != null) hud.SkillBlocked(reason);
            feedback = quickRequest ? "" : reason;
            pending = quickRequest = false;
            nextRefresh = 0;
        }
    }
}
