using HeroesOfDragonland.Player;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;

namespace HeroesOfDragonland.UI
{
    // Presentation only. No gameplay/network reads or mutations belong here.
    [DisallowMultipleComponent, RequireComponent(typeof(UIDocument))]
    public sealed class GameplayHudView : MonoBehaviour
    {
        private VisualElement bossPanel;
        private Label bossName, bossStatus, bossMove;
        private Label warden;
        private HudMeter bossHealth;
        private bool locked, bossIsTarget;
        public bool HasBoss => bossPanel != null && bossPanel.style.display.value != DisplayStyle.None;
        public float BossHealthValue => bossHealth?.Fraction ?? 0;
        private Label controlHints, executionHint;
        private Label weatherLine;
        private int lastWorldMinute;
        private string lastWeather;
        private VisualElement root, personal, matchPanel, targetPanel, marker, notice, context;
        private Label identity, phase, objective, matchNotice, respawn, result, targetName, pacing;
        private Label recapHeadline, recapRecent, recapAssists;
        private HudLoadout loadout;
        private VisualElement flashVeil;
        private SkillHotbar hotbar;
        private LootRibbon loot;
        private UIDocument hudDocument;
        private float beforeScoreboard;
        internal MatchScoreboard Scoreboard { get; private set; }
        internal HudGold Gold { get; private set; }
        internal void SetQueueIntro(bool active)
        {
            if (root != null) root.style.display = active ? DisplayStyle.None : DisplayStyle.Flex;
        }
        internal void ShowScoreboard(ScoreboardEntry[] entries, int count, int seconds)
        {
            if (!Scoreboard.Visible)
            {
                // Above the minimap and world markers, below modal windows.
                beforeScoreboard = hudDocument.sortingOrder;
                hudDocument.sortingOrder = Mathf.Max(90, beforeScoreboard);
            }
            Scoreboard.ShowBoard(entries, count, seconds);
        }
        internal void HideScoreboard()
        {
            if (Scoreboard == null || !Scoreboard.Visible) return;
            Scoreboard.HideBoard();
            if (hudDocument) hudDocument.sortingOrder = beforeScoreboard;
        }
        private void OnDisable() => HideScoreboard();
        internal void ShowLoot(HeroesOfDragonland.Items.ItemDefinition item, int amount, bool first)
            => loot?.Push(item, amount, first);
        internal void ClearLoot() => loot?.ResetQueue();
        private Label bossReadout;
        private bool expanded;
        private VisualElement details;
        private Label vitalsReadout, healthNumber, helpKey;
        private Label manaNumber, staminaNumber, experienceNumber, kingAPercent, kingBPercent, clock;
        private int lastSecond;
        private Label secondaryObjectives, staminaWarning, kingWarning, prompt, feedback, respawnDetails;
        public bool HasObjectiveSummary => details != null && details.style.display.value == DisplayStyle.Flex
            && secondaryObjectives.style.display.value == DisplayStyle.Flex;
        public string FeedbackText => feedback?.text;
        public string KingWarningText => kingWarning?.text;
        public string StaminaWarningText => staminaWarning?.text;
        private HudMeter health, stamina, mana, xp, targetHealth, kingA, kingB;
        public bool HasLocalPlayer => personal != null && personal.style.display.value != DisplayStyle.None;
        public string ResultText => result?.text;
        public string RespawnText => respawn?.text;
        public float HealthValue => health?.Fraction ?? 0;
        public float StaminaValue => stamina?.Fraction ?? 0;
        public float ManaValue => mana?.Fraction ?? 0;
        public bool HasTarget => locked;
        public float TargetHealthValue => targetHealth?.Fraction ?? 0;
        public float ExperienceValue => xp?.Fraction ?? 0;
        public string IdentityText => identity?.text;
        public string ObjectiveText => objective?.text;
        public float KingAValue => kingA?.Fraction ?? 0;
        public float KingBValue => kingB?.Fraction ?? 0;

        private void OnEnable()
        {
            hudDocument = GetComponent<UIDocument>();
            root = hudDocument.rootVisualElement;
            root.Clear();
            expanded = false;
            root.pickingMode = PickingMode.Ignore;
            root.style.flexGrow = 1;
            root.style.color = new Color(.96f, .93f, .86f);
            root.style.fontSize = 14;
            L.Style(root);
            personal = Panel("Player", 22, 22, null, null, 374);
            personal.style.maxWidth = Length.Percent(31);
            personal.style.paddingLeft = 86;
            personal.style.minHeight = 99;
            var seal = ForgeIcons.Create(52);
            seal.style.position = Position.Absolute;
            seal.style.left = 9;
            seal.style.top = 22;
            ForgeIcons.Emblem(seal);
            HudGlass.Round(seal, 26);
            personal.Add(seal);
            var playerHeader = new VisualElement();
            playerHeader.style.flexDirection = FlexDirection.Row;
            playerHeader.style.justifyContent = Justify.SpaceBetween;
            personal.Add(playerHeader);
            identity = Label(playerHeader, "");
            Heading(identity);
            healthNumber = Label(playerHeader, "");
            healthNumber.style.unityFontStyleAndWeight = FontStyle.Bold;
            healthNumber.style.color = Color.white;
            health = new HudMeter(personal, new Color32(247, 73, 94, 255), 16, true);
            mana = ResourceMeter("ManaValue", HudGlass.Sky, out manaNumber);
            stamina = ResourceMeter("StaminaValue", HudGlass.Mint, out staminaNumber);
            HudMetalwork.Sigil(health, new Vector2(6, 12), new Vector2(0, 5), new Vector2(2, 1),
                new Vector2(6, 3), new Vector2(10, 1), new Vector2(12, 5));
            HudMetalwork.Sigil(mana, new Vector2(6, 0), new Vector2(11, 6), new Vector2(6, 12), new Vector2(1, 6));
            HudMetalwork.Sigil(stamina, new Vector2(8, 0), new Vector2(2, 7), new Vector2(6, 7),
                new Vector2(4, 12), new Vector2(11, 5), new Vector2(7, 5));
            xp = new HudMeter(personal, HudGlass.Gold, 6);
            var rewards = Row(personal);
            rewards.style.justifyContent = Justify.SpaceBetween;
            rewards.style.flexWrap = Wrap.Wrap;
            Gold = new HudGold();
            rewards.Add(Gold);
            experienceNumber = Number(rewards, "ExperienceValue", HudGlass.Gold);
            experienceNumber.style.marginTop = 3;
            staminaWarning = Label(personal, "");
            loadout = new HudLoadout();
            root.Add(loadout);
            flashVeil = new VisualElement { pickingMode = PickingMode.Ignore };
            flashVeil.style.backgroundColor = new Color(.73f, .74f, .7f);
            flashVeil.StretchToParentSize();
            flashVeil.style.display = DisplayStyle.None;
            root.Insert(0, flashVeil);
            hotbar = new SkillHotbar();
            root.Add(hotbar);
            hotbar.RegisterCallback<GeometryChangedEvent>(_ => PositionLowerHud());
            SetQuickItem(0, 0, null, 0);
            var match = Panel("Match", null, 14, null, null, 286);
            matchPanel = match;
            match.style.maxWidth = Length.Percent(28);
            Center(match);
            var round = Row(match);
            round.style.justifyContent = Justify.Center;
            phase = Label(round, "Not connected");
            Heading(phase);
            phase.style.unityTextAlign = TextAnchor.MiddleCenter;
            clock = Number(round, "MatchClock", Color.white);
            clock.style.fontSize = 16;
            clock.style.marginLeft = 14;
            lastSecond = -2;
            SetClock(-1);
            var kings = Row(match);
            kingAPercent = Number(kings, "KingAValue", HudGlass.Sky);
            kingAPercent.style.marginRight = 5;
            kingA = new HudMeter(kings, HudGlass.Sky, 10);
            kings.Add(HudMetalwork.Crown());
            kingB = new HudMeter(kings, HudGlass.Coral, 10);
            kingBPercent = Number(kings, "KingBValue", HudGlass.Coral);
            kingBPercent.style.marginLeft = 5;
            kingA.style.flexBasis = kingB.style.flexBasis = 0;
            kingA.style.flexGrow = kingB.style.flexGrow = 1;
            matchNotice = Label(match, "");
            details = Panel("HudDetails", 22, 154, null, null, 308);
            personal.RegisterCallback<GeometryChangedEvent>(_ => details.style.top = personal.layout.yMax + 8);
            objective = Label(details, "");
            Heading(objective);
            weatherLine = Label(details, "");
            weatherLine.name = "BattlefieldWeather";
            weatherLine.style.display = DisplayStyle.None;
            lastWorldMinute = -1;
            vitalsReadout = Label(details, "");
            secondaryObjectives = Label(details, "Clear camps for equipment. Contest the boss and breach the fortress.");
            secondaryObjectives.style.fontSize = 12;
            secondaryObjectives.style.marginTop = 5;
            secondaryObjectives.style.color = new Color(.8f, .82f, .77f);
            secondaryObjectives.style.display = DisplayStyle.None;
            kingWarning = Label(match, "");
            warden = Label(match, "");
            warden.name = "WardenAnnouncement";
            warden.style.fontSize = 13;
            warden.style.display = DisplayStyle.None;
            pacing = Label(details, "");
            pacing.name = "MatchPacing";
            controlHints = Label(details, "");
            Label(details, "Map: ▲ You · ● Ally · Crown: King · Towers: Fortress\nGold: Camp · Red core: Boss · Orange: Revealed enemy\nHollow: Unknown · Grey: Cleared · Bar: Unavailable");
            details.style.display = DisplayStyle.None;
            bossPanel = Panel("Boss", null, null, null, 24, 800);
            bossPanel.style.maxWidth = Length.Percent(47);
            Center(bossPanel);
            var bossTitle = new VisualElement();
            bossTitle.style.flexDirection = FlexDirection.Row;
            bossTitle.style.alignItems = Align.Center;
            bossPanel.Add(bossTitle);
            bossName = Label(bossTitle, "");
            Heading(bossName);
            bossName.style.fontSize = 21;
            bossName.style.flexGrow = 1;
            bossReadout = Label(bossTitle, "");
            bossReadout.style.color = HudMetalwork.Brass;
            bossHealth = new HudMeter(bossPanel, new Color32(175, 43, 35, 255), 17, true);
            var warning = new VisualElement();
            warning.style.flexDirection = FlexDirection.Row;
            warning.style.justifyContent = Justify.SpaceBetween;
            bossPanel.Add(warning);
            bossStatus = Label(warning, "");
            bossMove = Label(warning, "");
            bossMove.style.unityFontStyleAndWeight = FontStyle.Bold;
            HudMetalwork.Inlay(bossPanel);
            bossPanel.RegisterCallback<GeometryChangedEvent>(_ => PositionLowerHud());
            SetBoss(false);
            targetPanel = Panel("Target", null, null, null, 28, 176);
            Center(targetPanel);
            targetName = Label(targetPanel, "TARGET LOCKED");
            Heading(targetName);
            targetName.style.unityTextAlign = TextAnchor.MiddleCenter;
            targetHealth = new HudMeter(targetPanel, new Color32(180, 89, 65, 255), 7);
            executionHint = Label(targetPanel, "");
            executionHint.style.color = (Color)new Color32(255, 167, 93, 255);
            executionHint.style.unityTextAlign = TextAnchor.MiddleCenter;
            executionHint.style.unityFontStyleAndWeight = FontStyle.Bold;
            executionHint.style.fontSize = 14;
            executionHint.style.display = DisplayStyle.None;
            notice = Panel("Notice", null, null, null, null, 460);
            Center(notice);
            notice.style.top = Length.Percent(40);
            notice.style.unityTextAlign = TextAnchor.MiddleCenter;
            respawn = Label(notice, "");
            respawn.style.fontSize = 21;
            respawn.style.unityFontStyleAndWeight = FontStyle.Bold;
            respawnDetails = Label(notice, "");
            recapHeadline = Label(notice, "");
            recapRecent = Label(notice, "");
            recapAssists = Label(notice, "");
            recapHeadline.enableRichText = recapRecent.enableRichText = recapAssists.enableRichText = false;
            recapRecent.style.whiteSpace = WhiteSpace.Normal;
            result = Label(notice, "");
            result.style.fontSize = 26;
            result.style.unityFontStyleAndWeight = FontStyle.Bold;
            context = Panel("Context", null, null, null, 93, 280);
            context.style.width = StyleKeyword.Auto;
            Center(context);
            context.style.unityTextAlign = TextAnchor.MiddleCenter;
            feedback = Label(context, "");
            prompt = Label(context, "");
            prompt.style.unityFontStyleAndWeight = FontStyle.Bold;
            helpKey = Label(root, "H · HUD");
            helpKey.name = "Controls";
            helpKey.style.position = Position.Absolute; helpKey.style.right = 22; helpKey.style.bottom = 70;
            helpKey.style.fontSize = 11;
            helpKey.style.backgroundColor = (Color)new Color32(5, 16, 33, 176);
            HudGlass.Round(helpKey, 5);
            helpKey.style.paddingLeft = helpKey.style.paddingRight = 6;
            marker = new Label("◇");
            marker.style.position = Position.Absolute;
            marker.style.fontSize = 36;
            marker.style.color = new Color(1, .85f, .2f);
            marker.style.width = 40; marker.style.height = 44;
            root.Add(marker);
            details.BringToFront();
            targetPanel.RegisterCallback<GeometryChangedEvent>(_ => PositionLowerHud());
            loot = new LootRibbon();
            root.Add(loot);
            Scoreboard = new MatchScoreboard();
            root.Add(Scoreboard);
            foreach (var child in root.Children())
                if (child != flashVeil && child != notice && child != Scoreboard)
                    child.AddToClassList(HudGlass.Underlay);
            IgnorePicking(root);
            SetLocal(false); SetTarget(false); SetKing(true, 0, 0); SetKing(false, 0, 0);
            SetMatch("Not connected", "Join a match to see objectives.", "");
            SetMatchPanelVisible(false);
            SetPacing("");
            SetContext("", "", false); SetKingWarning(false); SetStaminaWarning(false);
        }

        private static void Center(VisualElement element)
        {
            element.style.left = Length.Percent(50);
            element.style.translate = new Translate(Length.Percent(-50), 0);
        }

        private static VisualElement Row(VisualElement parent)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            parent.Add(row);
            return row;
        }

        private static Label Number(VisualElement parent, string id, Color tint)
        {
            var label = new Label { name = id };
            label.style.fontSize = 13;
            label.style.marginTop = label.style.marginBottom = 0;
            label.style.paddingTop = label.style.paddingBottom = 0;
            label.style.color = tint;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.unityTextAlign = TextAnchor.MiddleRight;
            parent.Add(label);
            return label;
        }

        private HudMeter ResourceMeter(string id, Color tint, out Label number)
        {
            var row = Row(personal);
            var meter = new HudMeter(row, tint, 11);
            meter.style.flexBasis = meter.style.marginTop = 0;
            meter.style.flexGrow = 1;
            row.style.marginTop = 2;
            number = Number(row, id, tint);
            number.style.width = 38;
            return meter;
        }

        internal void SetClock(int seconds)
        {
            if (lastSecond == seconds) return;
            lastSecond = seconds;
            clock.style.display = seconds < 0 ? DisplayStyle.None : DisplayStyle.Flex;
            clock.text = seconds < 0 ? "" : $"{seconds / 60:00}:{seconds % 60:00}";
        }

        internal void SetWeather(int minute, string sky, float daylight)
        {
            if (minute == lastWorldMinute && sky == lastWeather) return;
            lastWeather = sky;
            lastWorldMinute = minute;
            weatherLine.style.display = minute < 0 ? DisplayStyle.None : DisplayStyle.Flex;
            weatherLine.style.color = Color.Lerp(HudGlass.Sky, HudGlass.Gold, daylight);
            weatherLine.text = minute < 0 ? "" : $"{minute / 60:00}:{minute % 60:00}  ·  {sky}";
        }

        private static void Heading(Label label)
        {
            label.style.fontSize = 15;
            label.style.color = HudGlass.Gold;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
        }

        internal static void StyleSurface(VisualElement panel)
        {
            HudGlass.Panel(panel);
        }

        private VisualElement Panel(string name, float? left, float? top, float? right, float? bottom, float width)
        {
            var panel = new VisualElement { name = name };
            panel.style.position = Position.Absolute;
            if (left.HasValue) panel.style.left = left.Value;
            if (top.HasValue) panel.style.top = top.Value;
            if (right.HasValue) panel.style.right = right.Value;
            if (bottom.HasValue) panel.style.bottom = bottom.Value;
            panel.style.width = width;
            panel.style.maxWidth = Length.Percent(44);
            panel.style.paddingLeft = panel.style.paddingRight = 12;
            panel.style.paddingTop = panel.style.paddingBottom = 6;
            StyleSurface(panel);
            root.Add(panel);
            return panel;
        }
        private static Label Label(VisualElement parent, string text)
        {
            var label = new Label(text);
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginBottom = 2;
            parent.Add(label);
            return label;
        }
        internal bool Offline { get; set; }
        private void Update()
        {
            loot?.Tick();
            string Key(PlayerControl action) => PlayerBindings.Hint(action);
            if (helpKey != null) helpKey.text = Key(PlayerControl.Hud) + " · HUD" + (Offline ? "" : "    " + Key(PlayerControl.Scoreboard) + " · " + L.Tr("Scoreboard"));
            bool show = HasLocalPlayer && Application.isFocused && PlayerBindings.Held(PlayerControl.Hud)
                && UnityEngine.Cursor.lockState == CursorLockMode.Locked;
            if (show)
                controlHints.text = Offline ? $"[{Key(PlayerControl.Inventory)}] {L.Tr("Inventory")}    [{Key(PlayerControl.Shop)}] {L.Tr("Base shop")}    [{Key(PlayerControl.Skills)}] {L.Tr("Skills")}" : $"{Key(PlayerControl.Forward)} / {Key(PlayerControl.Left)} / {Key(PlayerControl.Back)} / {Key(PlayerControl.Right)} Move · {Key(PlayerControl.Dodge)} Dodge · {Key(PlayerControl.Lock)} Lock\n"
                    + $"{Key(PlayerControl.Ping)} / {Key(PlayerControl.Danger)} / {Key(PlayerControl.Retreat)} Ping · {Key(PlayerControl.UseSlot)} Use · {Key(PlayerControl.Inventory)} Inventory · {Key(PlayerControl.Skills)} Skills · {Key(PlayerControl.Menu)} Menu";
            if (expanded != show)
            {
                expanded = show;
                details.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (show) vitalsReadout.text = $"{health.Readout}\n{stamina.Readout}\n{mana.Readout}\n{xp.Readout}" + (Offline ? "" : $"\n{kingA.Readout} · {kingB.Readout}");
        }
        private static void IgnorePicking(VisualElement element)
        {
            element.pickingMode = PickingMode.Ignore;
            foreach (var child in element.Children()) IgnorePicking(child);
        }
        private static void Value(HudMeter bar, string title, float value, float maximum)
        {
            bar.Set(value, maximum, maximum > 0 ? $"{title}  {Mathf.CeilToInt(value)}/{Mathf.CeilToInt(maximum)}" : title + " —");
        }
        public void SetBoss(bool visible, string name = "", string status = "", float current = 0, float maximum = 0, string move = "", bool isTarget = false)
        {
            if (bossPanel == null) return;
            if (!visible && !HasBoss) return;
            bossPanel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            bossIsTarget = visible && isTarget;
            UpdateTargetPanel();
            bossName.text = L.Tr(name);
            bossReadout.text = maximum > 0 ? Mathf.CeilToInt(current).ToString("N0") : "";
            SetHint(bossStatus, L.Tr(status), HudMetalwork.Brass);
            SetHint(bossMove, L.Tr(move), Color.white);
            Value(bossHealth, "Health", current, maximum);
            if (!visible) bossHealth.ResetTrail();
        }
        public void SetLocal(bool visible)
        {
            loadout.SetLocal(visible);
            hotbar.SetLocal(visible);
            if (!visible) loot?.ResetQueue();
            if (!visible) HideScoreboard();
            PositionLowerHud();
            personal.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            helpKey.style.display = personal.style.display;
            if (visible) return;
            health.ResetTrail();
            SetRespawn("");
            SetDeathRecap();
        }
        public void SetIdentity(string text) => identity.text = text;
        public void SetQuickItem(int slotCount, int index, string itemName, long quantity,
            HeroesOfDragonland.Items.ItemDefinition definition = null)
        {
            loadout?.SetQuick(definition, $"{index + 1}/{slotCount}   {L.Tr(itemName)}  ×{quantity}\n[{PlayerBindings.Hint(PlayerControl.UseSlot)}]",
                slotCount > 0 && quantity > 0);
        }

        internal void SetTacticalState(float seconds, float blind)
        {
            loadout?.SetCooldown(seconds);
            if (flashVeil == null) return;
            flashVeil.style.display = blind > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            flashVeil.style.opacity = Mathf.SmoothStep(0, .98f, Mathf.Min(1, blind * 1.8f));
        }

        internal void SetActiveSkills(HeroesOfDragonland.Skills.SessionSkills value)
        {
            if (hotbar == null) return;
            bool wasVisible = hotbar.Visible;
            hotbar.Refresh(value);
            if (wasVisible != hotbar.Visible) PositionLowerHud();
        }

        private void PositionLowerHud()
        {
            if (targetPanel == null || context == null) return;
            float bottom = hotbar.Visible ? 26 + HeightOf(hotbar, 82) : 28;
            bossPanel.style.bottom = bottom;
            if (HasBoss) bottom += 10 + HeightOf(bossPanel, 91);
            targetPanel.style.bottom = bottom;
            context.style.bottom = bottom + (locked && !bossIsTarget ? HeightOf(targetPanel, 50) + 10 : 10);
        }

        private static float HeightOf(VisualElement panel, float fallback)
            => panel.layout.height > 0 ? panel.layout.height : fallback;
        public void SetHealth(float value, float maximum)
        {
            Value(health, "Health", value, maximum);
            healthNumber.text = $"{Mathf.CeilToInt(value)} / {Mathf.CeilToInt(maximum)}";
        }
        public void SetStamina(float value, float maximum)
        {
            Value(stamina, "Stamina", value, maximum);
            staminaNumber.text = Mathf.CeilToInt(value).ToString();
        }
        public void SetMana(float value, float maximum)
        {
            Value(mana, "Mana", value, maximum);
            manaNumber.text = Mathf.CeilToInt(value).ToString();
        }
        public void SetExperience(long value, int required, bool maximum)
        {
            xp.Set(maximum ? 1 : value, maximum ? 1 : required, maximum ? "XP  MAX" : $"XP  {value}/{required}");
            experienceNumber.text = xp.Readout;
        }
        public void SetTarget(bool visible)
        {
            locked = visible;
            SetExecutionHint(false);
            UpdateTargetPanel();
            marker.style.display = DisplayStyle.None;
        }
        public void SetExecutionHint(bool available)
        {
            if (executionHint == null || available == (executionHint.style.display.value == DisplayStyle.Flex)) return;
            if (available) executionHint.text = L.Format("[{0}] Finish", PlayerBindings.Hint(PlayerControl.Heavy));
            executionHint.style.display = available ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void UpdateTargetPanel()
        {
            if (targetPanel != null) targetPanel.style.display = locked && !bossIsTarget ? DisplayStyle.Flex : DisplayStyle.None;
            PositionLowerHud();
        }
        public void SetTargetName(string value) => targetName.text = value;
        public void SetTargetHealth(float value, float maximum) => Value(targetHealth, "Health", value, maximum);
        public void SetKing(bool teamA, float value, float maximum)
        {
            var meter = teamA ? kingA : kingB;
            var percent = teamA ? kingAPercent : kingBPercent;
            Value(meter, "Team " + (teamA ? "A" : "B") + " King" + (maximum > 0 && value <= 0 ? " · DEFEATED" : ""), value, maximum);
            percent.text = maximum > 0 ? Mathf.Clamp(Mathf.RoundToInt(meter.Fraction * 100), value > 0 ? 1 : 0, 100) + "%" : "";
        }
        public void SetMatch(string state, string goal, string outcome, bool announceGoal = false)
        {
            phase.text = state;
            objective.text = goal;
            SetHint(matchNotice, announceGoal ? goal : "", Color.white);
            SetHint(result, outcome, new Color(.96f, .82f, .57f));
            RefreshNotice();
        }
        internal void SetMatchPanelVisible(bool visible) =>
            matchPanel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        public void SetDeathRecap(string headline = "", string recent = "", string assists = "")
        {
            SetHint(recapHeadline, headline, Color.white);
            SetHint(recapRecent, recent, Color.white);
            SetHint(recapAssists, assists, Color.white);
            RefreshNotice();
        }

        public void SetRespawn(string value, string details = "")
        {
            SetHint(respawn, value, Color.white);
            SetHint(respawnDetails, details, Color.white);
            RefreshNotice();
        }

        private void RefreshNotice()
        {
            notice.style.display = string.IsNullOrEmpty(respawn.text) && string.IsNullOrEmpty(result.text)
                && string.IsNullOrEmpty(respawnDetails.text) && string.IsNullOrEmpty(recapHeadline.text)
                && string.IsNullOrEmpty(recapRecent.text) && string.IsNullOrEmpty(recapAssists.text)
                ? DisplayStyle.None : DisplayStyle.Flex;
        }
        internal void SetObjectives(bool visible) => secondaryObjectives.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        internal void SetStaminaWarning(bool active) => SetHint(staminaWarning, active ? "Low stamina" : "", new Color(1, .77f, .34f));
        internal void SetKingWarning(bool active) => SetHint(kingWarning, active ? "Your King is under attack" : "", new Color(1, .42f, .32f));
        internal void SetWarden(string text, bool hostile)
            => SetHint(warden, text, hostile ? new Color(1, .48f, .32f) : HudMetalwork.Brass);
        internal void SetContext(string message, string interaction, bool warning)
        {
            SetHint(feedback, message, warning ? new Color(1, .77f, .34f) : new Color(.91f, 1, .93f));
            SetHint(prompt, interaction, HudMetalwork.Brass);
            context.style.display = message.Length == 0 && interaction.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        }
        private static void SetHint(Label label, string text, Color color)
        {
            text ??= "";
            if (label.text == text && label.style.color.value == color && label.style.display.value == (text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex)) return;
            label.text = text;
            label.style.color = color;
            label.style.display = text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        }
        public string PacingText => pacing?.text;
        public void SetPacing(string value) { if (pacing != null) SetHint(pacing, value, new Color(.84f, .86f, .8f)); }
        public void PlaceTarget(Camera camera, Vector3 position)
        {
            if (camera == null || root.panel == null) { marker.style.display = DisplayStyle.None; return; }
            Vector3 point = camera.WorldToScreenPoint(position);
            bool visible = point.z > 0 && point.x >= 0 && point.x <= Screen.width && point.y >= 0 && point.y <= Screen.height;
            marker.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return;
            Vector2 panelPoint = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(point.x, Screen.height - point.y));
            panelPoint.x = Mathf.Clamp(panelPoint.x, 20, Mathf.Max(20, root.resolvedStyle.width - 20));
            panelPoint.y = Mathf.Clamp(panelPoint.y, 22, Mathf.Max(22, root.resolvedStyle.height - 22));
            marker.style.left = panelPoint.x - 20; marker.style.top = panelPoint.y - 22;
        }
    }
}
