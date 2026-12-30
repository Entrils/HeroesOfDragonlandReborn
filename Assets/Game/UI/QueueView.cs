using System;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    internal sealed class QueueView
    {
        private readonly VisualElement veil, search, teams, countdown, progress, track, ring;
        private readonly Label heading, counter, clock, remaining, seconds;
        private readonly Button ready;
        private readonly VisualElement readyBar;
        private readonly Label tip, loadCount, percent;
        private readonly Texture2D landscape;
        private int lastTip = -1;
        private readonly Label[] names = new Label[QueueRoster.Size], status = new Label[QueueRoster.Size];
        private readonly VisualElement[] seats = new VisualElement[QueueRoster.Size];
        private int lastSecond = -1, lastSequence = -1;
        private bool flying, freezing, accepted;
        private float fractionLeft;

        internal QueueView(GameObject owner, PanelSettings panel, OnlineSessionKind kind, Action accept, Action cancel)
        {
            var host = new GameObject("Queue overlay");
            host.SetActive(false);
            host.transform.SetParent(owner.transform, false);
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.sortingOrder = 500;
            host.SetActive(true);
            veil = new VisualElement { name = "QueueOverlay" };
            veil.StretchToParentSize();
            veil.style.alignItems = Align.Center;
            veil.style.justifyContent = Justify.Center;
            veil.style.backgroundColor = new Color(.015f, .036f, .065f, .46f);
            document.rootVisualElement.Add(veil);

            string mode = kind == OnlineSessionKind.Ranked ? L.Tr("Ranked") : L.Tr("Unranked");
            search = Card(460);
            landscape = Resources.Load<Texture2D>("Dragonland/BorderwoodDusk");
            var header = Row(search);
            Text(header, mode + "   ·   3 × 3", 16, HudGlass.Gold);
            clock = Text(header, "0:00", 17, HudGlass.Sky);
            HudMetalwork.Inlay(search);
            heading = Text(search, "", 25, Color.white);
            var slots = Row(search);
            slots.style.marginTop = slots.style.marginBottom = 10;
            for (int i = 0; i < seats.Length; i++)
            {
                var slot = seats[i] = new VisualElement();
                slot.style.height = 6;
                slot.style.width = Length.Percent(14);
                HudGlass.Round(slot, 3);
                slots.Add(slot);
            }
            counter = Text(search, "", 17, HudGlass.Mint);
            readyBar = new VisualElement();
            readyBar.style.height = 3;
            readyBar.style.marginTop = 8;
            search.Add(readyBar);
            var controls = Row(search);
            controls.style.marginTop = 12;
            ButtonFor(controls, L.Tr("Cancel"), cancel);
            ready = ButtonFor(controls, L.Tr("Ready"), accept);
            ready.name = "QueueAccept";
            ready.AddToClassList("dl-learn");
            Search(null, false, 0);

            teams = Card(748);
            teams.style.display = DisplayStyle.None;
            var top = Row(teams);
            Text(top, mode + "   ·   3 × 3", 18, HudGlass.Gold);
            loadCount = Text(top, "", 15, HudGlass.Mint);
            remaining = Text(top, "2:00", 24, Color.white);
            HudMetalwork.Inlay(teams);
            var columns = Row(teams);
            for (int side = 0; side < 2; side++)
            {
                var column = new VisualElement();
                column.style.width = Length.Percent(49);
                columns.Add(column);
                Color tint = side == 0 ? HudGlass.Sky : HudGlass.Gold;
                Text(column, side == 0 ? L.Tr("Team A") : L.Tr("Team B"), 17, tint);
                for (int i = side; i < names.Length; i += 2)
                {
                    var row = Row(column);
                    row.style.backgroundColor = new Color(tint.r, tint.g, tint.b, .085f);
                    row.style.marginTop = 4;
                    row.style.paddingLeft = row.style.paddingRight = 9;
                    row.style.height = 34;
                    names[i] = Text(row, "", 15, Color.white);
                    names[i].style.overflow = Overflow.Hidden;
                    names[i].style.textOverflow = TextOverflow.Ellipsis;
                    names[i].style.whiteSpace = WhiteSpace.NoWrap;
                    names[i].style.flexShrink = 1;
                    status[i] = Text(row, "", 14, HudGlass.Coral);
                    status[i].style.flexShrink = 0;
                }
            }
            track = new VisualElement();
            track.style.height = 5;
            track.style.marginTop = 16;
            track.style.backgroundColor = new Color(1, 1, 1, .14f);
            teams.Add(track);
            progress = new VisualElement();
            progress.style.height = 5;
            progress.style.backgroundColor = HudGlass.Sky;
            track.Add(progress);
            percent = Text(teams, "", 14, HudGlass.Sky);
            tip = Text(teams, "", 15, Color.white);
            tip.style.whiteSpace = WhiteSpace.Normal;
            tip.style.marginTop = 8;
            tip.style.minHeight = 38;

            countdown = Card(414);
            countdown.style.display = DisplayStyle.None;
            Text(countdown, L.Tr("Game starts in"), 21, Color.white);
            HudMetalwork.Inlay(countdown);
            ring = new VisualElement();
            ring.style.alignSelf = Align.Center;
            ring.style.justifyContent = Justify.Center;
            ring.style.width = ring.style.height = 130;
            ring.style.marginTop = 6;
            ring.generateVisualContent += DrawRing;
            countdown.Add(ring);
            seconds = Text(ring, "", 58, HudGlass.Gold);
        }

        private void DrawRing(MeshGenerationContext context)
        {
            var pen = context.painter2D;
            var center = ring.contentRect.center;
            pen.lineWidth = 4;
            pen.BeginPath();
            pen.Arc(center, 57, Angle.Degrees(0), Angle.Degrees(360));
            pen.strokeColor = new Color(.55f, .78f, .9f, .18f);
            pen.Stroke();
            if (fractionLeft <= 0) return;
            pen.BeginPath();
            pen.Arc(center, 57, Angle.Degrees(-90), Angle.Degrees(-90 + 360 * fractionLeft));
            pen.strokeColor = fractionLeft <= 5f / QueueRoster.FreezeSeconds ? HudGlass.Mint : HudGlass.Gold;
            pen.Stroke();
        }

        internal void Search(QueueSnapshot state, bool submitted, double elapsed, double readyLeft = 0)
        {
            bool full = state?.Confirming == true;
            int time = full ? Mathf.Max(0, Mathf.CeilToInt((float)readyLeft)) : (int)elapsed;
            if (time != lastSecond) clock.text = TimeLabel(lastSecond = time);
            if (full)
            {
                clock.style.color = readyBar.style.backgroundColor = time <= 5 ? HudGlass.Coral : HudGlass.Gold;
                readyBar.style.width = Length.Percent(100 * Mathf.Clamp01((float)readyLeft / QueueRoster.ReadySeconds));
            }
            if (lastSequence == (state?.sequence ?? 0) && accepted == submitted) return;
            lastSequence = state?.sequence ?? 0;
            accepted = submitted;
            int count = state?.members.Length ?? 0;
            if (!full) clock.style.color = HudGlass.Sky;
            readyBar.style.display = full ? DisplayStyle.Flex : DisplayStyle.None;
            heading.text = !full ? L.Tr("Searching for players…") : submitted ? L.Tr("Waiting for players…") : L.Tr("Match found");
            int active = full ? state.accepted : count;
            counter.text = full ? L.Format("Ready  {0} / 6", active) : count + " / 6";
            for (int i = 0; i < seats.Length; i++)
                seats[i].style.backgroundColor = i < active ? (full ? HudGlass.Mint : HudGlass.Sky) : new Color(1, 1, 1, .14f);
            ready.style.display = full ? DisplayStyle.Flex : DisplayStyle.None;
            ready.SetEnabled(!submitted);
        }

        internal void Load(QueueSnapshot state, double left, bool inScene, float fraction, int localId)
        {
            if (lastSequence != state.sequence)
            {
                if (!inScene)
                {
                    veil.style.backgroundColor = HudMetalwork.Ink;
                    veil.style.backgroundImage = new StyleBackground(landscape);
                    veil.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                    veil.style.justifyContent = Justify.FlexEnd;
                    veil.style.paddingBottom = 36;
                }
                lastSequence = state.sequence;
                search.style.display = DisplayStyle.None;
                teams.style.display = DisplayStyle.Flex;
                int loaded = 0;
                for (int i = 0; i < names.Length; i++)
                {
                    bool local = state.members[i] == localId;
                    names[i].text = local ? "◆  " + state.names[i] : state.names[i];
                    names[i].style.color = local ? HudGlass.Gold : Color.white;
                    if (state.loaded[i]) loaded++;
                    status[i].text = state.loaded[i] ? L.Tr("Ready") : L.Tr("Loading...");
                    status[i].style.color = state.loaded[i] ? HudGlass.Mint : HudGlass.Coral;
                }
                loadCount.text = L.Format("Ready  {0} / 6", loaded);
            }
            if (!flying && inScene)
            {
                flying = true;
                veil.style.justifyContent = Justify.FlexEnd;
                veil.style.paddingBottom = 44;
                veil.style.backgroundColor = Color.clear;
                veil.style.backgroundImage = StyleKeyword.None;
                track.style.display = DisplayStyle.None;
                percent.style.display = DisplayStyle.None;
            }
            if (!inScene)
            {
                int value = Mathf.Clamp(Mathf.FloorToInt(fraction * 100), 0, 100);
                progress.style.width = Length.Percent(value);
                percent.text = L.Tr("Loading...") + "  " + value + "%";
            }
            int index = (state.generation + (int)(Math.Max(0, QueueRoster.LoadSeconds - left) / 6)) % 5;
            if (index != lastTip)
            {
                lastTip = index;
                tip.text = index switch
                {
                    0 => L.Tr("Attack the enemy gate to open a path to its King."),
                    1 => L.Tr("Defeat the camp guard. Camps award XP and leave loot."),
                    2 => L.Format("Approach the chest and press {0} to claim its loot.", PlayerBindings.Hint(PlayerControl.Interact)),
                    3 => L.Tr("Buy a Watchtower Scroll at your base. Destroy the enemy tower to cut off their shortcut."),
                    _ => L.Format("Press {0} at your base to buy equipment.", PlayerBindings.Hint(PlayerControl.Shop))
                };
            }
            int time = Mathf.Max(0, Mathf.CeilToInt((float)left));
            remaining.text = state.Complete ? L.Tr("Ready") : TimeLabel(time);
            remaining.style.color = state.Complete ? HudGlass.Mint : time <= 15 ? HudGlass.Coral : Color.white;
        }

        internal void Freeze(float left)
        {
            if (!freezing)
            {
                freezing = true;
                teams.style.display = DisplayStyle.None;
                veil.style.justifyContent = Justify.Center;
                veil.style.paddingBottom = 0;
                veil.style.backgroundImage = StyleKeyword.None;
                veil.style.backgroundColor = new Color(.38f, .4f, .42f, .32f);
                countdown.style.display = DisplayStyle.Flex;
                lastSecond = -1;
            }
            int time = Mathf.Max(0, Mathf.CeilToInt(left));
            if (time != lastSecond)
            {
                lastSecond = time;
                seconds.text = time.ToString();
                seconds.style.color = time <= 5 ? HudGlass.Mint : HudGlass.Gold;
            }
            fractionLeft = Mathf.Clamp01(left / QueueRoster.FreezeSeconds);
            ring.MarkDirtyRepaint();
        }

        private static string TimeLabel(int time) => $"{time / 60}:{time % 60:00}";

        private VisualElement Card(float width)
        {
            var card = new VisualElement();
            HudMetalwork.StyleWindow(card, true);
            card.style.width = width;
            card.style.maxWidth = Length.Percent(94);
            card.style.paddingLeft = card.style.paddingRight = 22;
            card.style.paddingTop = card.style.paddingBottom = 16;
            veil.Add(card);
            return card;
        }

        private static VisualElement Row(VisualElement parent)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.alignItems = Align.Center;
            parent.Add(row);
            return row;
        }

        private static Label Text(VisualElement parent, string value, int size, Color color)
        {
            var label = new Label(value) { enableRichText = false };
            label.style.fontSize = size;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.color = color;
            parent.Add(label);
            return label;
        }

        private static Button ButtonFor(VisualElement parent, string text, Action action)
        {
            var button = new Button(action) { text = text };
            button.AddToClassList("dl-action");
            button.style.flexGrow = 1;
            button.style.height = 42;
            button.style.fontSize = 17;
            HudGlass.Gloss(button);
            parent.Add(button);
            return button;
        }
    }
}
