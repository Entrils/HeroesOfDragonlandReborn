using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Teams;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    internal sealed class ScoreboardEntry
    {
        internal TeamId Team;
        internal string Name;
        internal bool Local, Dead, Disconnected;
        internal int Level, Kills, Deaths, Assists, Gold, Ping;
        internal float LevelProgress;
        internal readonly ItemDefinition[] Gear = new ItemDefinition[EquipmentSlots.Count];
    }

    // Built once with the HUD. Holding the key only changes visibility and row data.
    internal sealed class MatchScoreboard : VisualElement
    {
        private static readonly Color Blue = new Color(.42f, .76f, 1);
        private static readonly Color Red = new Color(1, .49f, .39f);
        private static readonly Color Ivory = new Color(.95f, .92f, .84f);
        private static readonly Color Muted = new Color(.69f, .71f, .73f);
        private static readonly float[] widths = { 21, 6, 8, 7, 7, 9, 34, 8 };
        private readonly TeamBlock blue, red;
        private readonly Label time;
        internal bool Visible { get; private set; }
        internal int ShownPlayers { get; private set; }

        internal MatchScoreboard()
        {
            name = "MatchScoreboard";
            style.position = Position.Absolute;
            style.left = style.top = Length.Percent(50);
            style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            style.width = Length.Percent(92);
            style.maxWidth = 1200;
            style.paddingLeft = style.paddingRight = 16;
            style.paddingTop = style.paddingBottom = 12;
            style.backgroundColor = new Color(.025f, .024f, .035f, .8f);
            HudGlass.Panel(this, true);

            var header = Strip(this, 40);
            var emblem = ForgeIcons.Create(31);
            ForgeIcons.Emblem(emblem);
            header.Add(emblem);
            var title = Text(header, HudMetalwork.Brass, 20, true);
            title.style.marginLeft = 10;
            title.style.flexGrow = 1;
            L.Bind(title, L.Source("Match statistics"));
            time = Text(header, Ivory, 18, true);
            var columns = Strip(this, 28);
            string[] headings = { L.Source("Nickname"), L.Source("Lvl"), L.Source("Kills"), L.Source("Deaths"),
                L.Source("Assists"), L.Source("Gold"), L.Source("EQUIPMENT"), L.Source("Ping (ms)") };
            for (int i = 0; i < headings.Length; i++)
            {
                var cell = Cell(columns, i, 12, Muted);
                L.Bind(cell, headings[i]);
            }
            blue = new TeamBlock(this, TeamId.TeamA, Blue);
            red = new TeamBlock(this, TeamId.TeamB, Red);
            style.display = DisplayStyle.None;
            RegisterCallback<GeometryChangedEvent>(evt =>
            {
                float height = parent?.contentRect.height ?? 720;
                float size = Mathf.Clamp(Mathf.Min((height * .9f - 164) / 6f, evt.newRect.width * .047f), 30, 55);
                blue.Resize(size);
                red.Resize(size);
            });
        }

        internal void HideBoard()
        {
            if (!Visible) return;
            Visible = false;
            ShownPlayers = 0;
            style.display = DisplayStyle.None;
        }

        internal void ShowBoard(ScoreboardEntry[] players, int count, int seconds)
        {
            if (!Visible)
            {
                BringToFront();
                style.display = DisplayStyle.Flex;
                Visible = true;
            }
            time.text = $"{seconds / 60:00}:{seconds % 60:00}";
            ShownPlayers = blue.Refresh(players, count) + red.Refresh(players, count);
        }

        private static VisualElement Strip(VisualElement parent, float height)
        {
            var strip = new VisualElement();
            strip.style.height = height;
            strip.style.flexDirection = FlexDirection.Row;
            strip.style.alignItems = Align.Center;
            parent.Add(strip);
            return strip;
        }

        private static Label Text(VisualElement parent, Color color, int size, bool bold = false)
        {
            var label = new Label { enableRichText = false };
            label.style.marginLeft = label.style.marginRight = 0;
            label.style.minWidth = 0;
            label.style.fontSize = size;
            label.style.color = color;
            label.style.overflow = Overflow.Hidden;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.textOverflow = TextOverflow.Ellipsis;
            if (bold) label.style.unityFontStyleAndWeight = FontStyle.Bold;
            parent.Add(label);
            return label;
        }

        private static Label Cell(VisualElement parent, int column, int size, Color color)
        {
            var label = Text(parent, color, size, true);
            label.style.width = Length.Percent(widths[column]);
            label.style.unityTextAlign = column == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            if (column == 0) label.style.paddingLeft = 10;
            return label;
        }

        private sealed class TeamBlock
        {
            private readonly TeamId team;
            private readonly Label totals;
            private readonly PlayerRow[] rows = new PlayerRow[NetworkTeamRoster.TeamCapacity];

            internal TeamBlock(VisualElement parent, TeamId team, Color color)
            {
                this.team = team;
                var band = Strip(parent, 31);
                band.style.marginTop = 5;
                band.style.backgroundColor = new Color(color.r, color.g, color.b, .15f);
                band.style.borderLeftWidth = 3;
                band.style.borderLeftColor = color;
                var heading = Text(band, color, 15, true);
                heading.style.marginLeft = 9;
                heading.style.flexGrow = 1;
                L.Bind(heading, team == TeamId.TeamA ? L.Source("Team A") : L.Source("Team B"));
                totals = Text(band, Ivory, 13, true);
                totals.style.marginRight = 12;
                for (int i = 0; i < rows.Length; i++) rows[i] = new PlayerRow(parent, team, i);
            }

            internal int Refresh(ScoreboardEntry[] entries, int count)
            {
                int used = 0, kills = 0;
                for (int i = 0; i < count && used < rows.Length; i++)
                {
                    if (entries[i].Team != team) continue;
                    rows[used++].Bind(entries[i]);
                    kills += entries[i].Kills;
                }
                totals.text = L.Tr("Kills") + "  " + kills;
                for (int i = used; i < rows.Length; i++) rows[i].Root.style.display = DisplayStyle.None;
                return used;
            }

            internal void Resize(float height)
            {
                foreach (var row in rows) row.Root.style.height = height;
            }
        }

        private sealed class LevelBadge : VisualElement
        {
            private readonly Label number;
            private float progress;

            internal LevelBadge()
            {
                style.width = Length.Percent(widths[1]);
                style.height = Length.Percent(100);
                style.justifyContent = Justify.Center;
                number = Text(this, Ivory, 15, true);
                number.style.unityTextAlign = TextAnchor.MiddleCenter;
                generateVisualContent += Draw;
            }

            internal void Bind(int level, float fraction)
            {
                number.text = level.ToString();
                if (progress == fraction) return;
                progress = fraction;
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                var center = contentRect.center;
                float radius = Mathf.Min(20f, Mathf.Min(contentRect.width, contentRect.height) * .5f - 2f);
                if (radius < 5f) return;
                var pen = context.painter2D;
                pen.BeginPath();
                pen.Arc(center, radius, Angle.Degrees(0), Angle.Degrees(360));
                pen.fillColor = new Color32(10, 11, 15, 255);
                pen.Fill();
                pen.strokeColor = new Color32(116, 100, 72, 255);
                pen.lineWidth = 1f;
                pen.Stroke();

                float track = radius - 3f;
                pen.lineWidth = 3f;
                pen.BeginPath();
                pen.Arc(center, track, Angle.Degrees(0), Angle.Degrees(360));
                pen.strokeColor = new Color32(56, 55, 53, 255);
                pen.Stroke();
                if (progress <= 0f) return;

                pen.BeginPath();
                pen.Arc(center, track, Angle.Degrees(-90), Angle.Degrees(-90 + 360 * progress));
                pen.strokeColor = new Color32(255, 211, 56, 255);
                pen.Stroke();
            }
        }

        private sealed class PlayerRow
        {
            internal readonly VisualElement Root;
            private readonly Label nick, kills, deaths, assists, gold, ping;
            private readonly LevelBadge level;
            private readonly Image[] icons = new Image[EquipmentSlots.Count];
            private readonly ItemDefinition[] displayed = new ItemDefinition[EquipmentSlots.Count];
            private bool initialized, bow;

            internal PlayerRow(VisualElement parent, TeamId team, int index)
            {
                Root = Strip(parent, 50);
                Root.name = "Score" + team + index;
                Root.style.marginBottom = 1;
                nick = Cell(Root, 0, 15, Ivory);
                level = new LevelBadge();
                Root.Add(level);
                kills = Cell(Root, 2, 16, Ivory);
                deaths = Cell(Root, 3, 16, Ivory);
                assists = Cell(Root, 4, 16, Ivory);
                gold = Cell(Root, 5, 15, HudMetalwork.Brass);
                var gear = Strip(Root, 38);
                gear.style.width = Length.Percent(widths[6]);
                gear.style.height = Length.Percent(100);
                gear.style.justifyContent = Justify.SpaceAround;
                for (int i = 0; i < icons.Length; i++)
                {
                    var icon = icons[i] = ForgeIcons.Create(32);
                    icon.name = "ScoreGear" + (EquipmentSlot)(i + 1);
                    icon.style.width = Length.Percent(9);
                    icon.style.height = Length.Percent(84);
                    icon.style.borderBottomWidth = 2;
                    gear.Add(icon);
                }
                ping = Cell(Root, 7, 14, Muted);
            }

            internal void Bind(ScoreboardEntry row)
            {
                Root.style.display = DisplayStyle.Flex;
                Root.style.backgroundColor = row.Local ? new Color(.85f, .65f, .32f, .15f) : new Color(1, 1, 1, .035f);
                Root.style.opacity = row.Disconnected ? .45f : row.Dead ? .68f : 1;
                nick.text = (row.Local ? "◆  " : "") + row.Name;
                nick.style.color = row.Local ? HudMetalwork.Brass : Ivory;
                level.Bind(row.Level, row.LevelProgress);
                kills.text = row.Kills.ToString();
                deaths.text = row.Deaths.ToString();
                assists.text = row.Assists.ToString();
                gold.text = row.Gold.ToString();
                gold.name = row.Local ? "LocalScoreGold" : "ScoreGold";
                ping.text = row.Ping < 0 ? "—" : row.Ping.ToString();
                ping.style.color = row.Ping < 0 ? Muted : row.Ping < 80 ? new Color(.56f, .85f, .62f)
                    : row.Ping < 150 ? HudMetalwork.Brass : Red;
                bool archery = row.Gear[(int)EquipmentSlot.MainHand - 1]?.IsBow == true;
                for (int i = 0; i < icons.Length; i++)
                {
                    var item = row.Gear[i];
                    if (initialized && item == displayed[i] && bow == archery) continue;
                    displayed[i] = item;
                    var icon = icons[i];
                    var slot = (EquipmentSlot)(i + 1);
                    if (item != null) ForgeIcons.Item(icon, item);
                    else
                    {
                        icon.style.backgroundImage = StyleKeyword.Null;
                        ForgeIcons.EmptySlot(icon, slot, archery && slot == EquipmentSlot.OffHand);
                    }
                    icon.style.opacity = item != null ? 1f : .19f;
                    icon.style.borderBottomColor = item != null ? InventoryEquipmentView.RarityColor(item.Rarity) : Color.clear;
                }
                initialized = true;
                bow = archery;
            }
        }
    }
}
