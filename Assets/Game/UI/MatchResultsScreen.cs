using System;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Teams;
using UnityEngine;

namespace HeroesOfDragonland.UI
{
    internal sealed class MatchResultsScreen
    {
        internal static MatchResultsScreen Current { get; private set; } = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Current = new();
        private MatchResult result;
        private Vector2 scroll;
        private int playerIndex;
        private TeamId localTeam;
        private Texture2D banner;
        private GUIStyle headline;
        public bool IsOpen { get; private set; }
        public bool HasResult => result != null;

        public void Observe(MatchResult next, bool show, int localParticipant)
        {
            if (next == null) return;
            bool firstObservation = result?.Id != next.Id;
            if (firstObservation)
            {
                result = next;
                scroll = default;
                playerIndex = 0;
                localTeam = TeamId.Unassigned;
                IsOpen = show;
            }
            if (localTeam != TeamId.Unassigned || localParticipant <= 0) return;
            for (int i = 0; i < result.Players.Count; i++)
            {
                var player = result.Players[i];
                if (player.IsBot || player.ParticipantNumber != localParticipant) continue;
                localTeam = player.Team;
                if (firstObservation) playerIndex = i;
                break;
            }
        }

        public void Open() => IsOpen = HasResult;
        public void Close() => IsOpen = false;

        public void Draw()
        {
            float width = Mathf.Min(920, Screen.width - 32);
            float titleHeight = Mathf.Clamp(Screen.height * .21f, 60, 230);
            float height = Mathf.Min(760, Screen.height - titleHeight - 22);
            var bounds = new Rect((Screen.width - width) * .5f, (Screen.height - height + titleHeight) * .5f, width, height);
            DrawBackdrop(bounds, titleHeight);
            bounds.xMin += 18;
            bounds.xMax -= 18;
            bounds.yMin += 12;
            bounds.yMax -= 12;
            GUILayout.BeginArea(bounds);
            GUILayout.BeginHorizontal();
            GUILayout.Label(L.Format("{0} wins  ·  Round {1}  ·  {2}", TeamName(result.Winner), result.RoundNumber,
                FormatDuration(result.DurationSeconds)), DragonlandMenuSkin.Section, GUILayout.ExpandWidth(true));
            if (GUILayout.Button(L.Tr("Close"), GUILayout.Width(80))) Close();
            GUILayout.EndHorizontal();
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Space(8);
            if (result.Rated) GUILayout.Label(L.Tr("Ranked result"));
            GUILayout.Label(L.Tr("Team comparison"), DragonlandMenuSkin.Section);
            DrawTotals(result.TeamA, result.TeamB);

            if (result.Players.Count > 0)
            {
                GUILayout.Space(10);
                GUILayout.Label(L.Tr("Individual statistics"), DragonlandMenuSkin.Section);
                var labels = new string[result.Players.Count];
                for (int i = 0; i < labels.Length; i++)
                {
                    var row = result.Players[i];
                    labels[i] = $"{TeamName(row.Team)} / {(row.IsBot ? "Bot" : "P")}{row.ParticipantNumber}";
                }
                playerIndex = GUILayout.SelectionGrid(playerIndex, labels, Mathf.Min(3, labels.Length));
                Row("Match duration", FormatDuration(result.DurationSeconds), "", false);
                DrawTotals(result.Players[playerIndex].Statistics, null);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawBackdrop(Rect bounds, float titleHeight)
        {
            bool neutral = localTeam == TeamId.Unassigned || result.Winner == TeamId.Unassigned;
            bool lost = !neutral && localTeam != result.Winner;
            var screen = new Rect(0, 0, Screen.width, Screen.height);
            var tint = GUI.color;
            var accent = lost ? new Color32(239, 117, 90, 255) : new Color32(241, 207, 142, 255);
            if (!banner) banner = Resources.Load<Texture2D>("Dragonland/ForgeBanner");
            GUI.color = lost ? new Color(.75f, .42f, .38f) : Color.white;
            if (banner) GUI.DrawTexture(screen, banner, ScaleMode.ScaleAndCrop);
            GUI.color = new Color(.03f, .02f, .018f, banner ? .47f : 1f);
            GUI.DrawTexture(screen, Texture2D.whiteTexture);
            GUI.color = new Color(.046f, .041f, .035f, .92f);
            GUI.DrawTexture(bounds, Texture2D.whiteTexture);
            GUI.color = accent;
            GUI.DrawTexture(new Rect(bounds.x, bounds.y, bounds.width, 1), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(bounds.x, bounds.yMax, bounds.width, 1), Texture2D.whiteTexture);
            GUI.color = tint;
            headline ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            headline.font = GUI.skin.font;
            string text = (neutral ? L.Tr("Match results") : lost ? L.Tr("Defeat") : L.Tr("Victory")).ToUpperInvariant();
            headline.fontSize = Mathf.RoundToInt(Mathf.Min(72, titleHeight * .46f));
            float measured = headline.CalcSize(new GUIContent(text)).x;
            if (measured > bounds.width) headline.fontSize = Mathf.FloorToInt(headline.fontSize * bounds.width / measured);
            var title = new Rect(bounds.x, bounds.y - titleHeight, bounds.width, titleHeight);
            headline.normal.textColor = Color.black;
            GUI.Label(new Rect(title.x, title.y + 3, title.width, title.height), text, headline);
            headline.normal.textColor = accent;
            GUI.Label(title, text, headline);
        }

        private static string TeamName(TeamId team) => team == TeamId.TeamA ? L.Tr("Team A") : L.Tr("Team B");

        internal static string FormatDuration(double seconds)
        {
            long duration = (long)Math.Max(0, seconds);
            return $"{duration / 60}:{duration % 60:00}";
        }

        private static void DrawTotals(MatchStatistics a, MatchStatistics? other)
        {
            var b = other.GetValueOrDefault();
            bool compare = other.HasValue;
            if (compare) Row("", TeamName(TeamId.TeamA), TeamName(TeamId.TeamB), true);
            Row("Kills", a.Kills, b.Kills, compare);
            Row("Deaths", a.Deaths, b.Deaths, compare);
            Row("Assists", a.Assists, b.Assists, compare);
            Row("Player damage", a.PlayerDamage, b.PlayerDamage, compare);
            Row("Damage taken", a.DamageTaken, b.DamageTaken, compare);
            Row("Healing", a.Healing, b.Healing, compare);
            Row("Camps cleared", a.CampsCleared, b.CampsCleared, compare);
            Row("Boss encounters joined", a.BossParticipation, b.BossParticipation, compare);
            Row("Chests opened", a.ChestsOpened, b.ChestsOpened, compare);
            Row("XP earned", a.ExperienceEarned, b.ExperienceEarned, compare);
            Row("Highest level", a.HighestLevel, b.HighestLevel, compare);
            Row("King damage", a.KingDamage, b.KingDamage, compare);
            Row("Guards killed", a.GuardsKilled, b.GuardsKilled, compare);
            Row("Items acquired", a.ItemsAcquired, b.ItemsAcquired, compare);
        }

        private static void Row(string label, long a, long b, bool compare) => Row(label, a.ToString("N0"), b.ToString("N0"), compare);
        private static void Row(string label, float a, float b, bool compare) => Row(label, a.ToString("N1"), b.ToString("N1"), compare);

        private static void Row(string label, string a, string b, bool compare)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(L.Tr(label), GUILayout.ExpandWidth(true));
            GUILayout.Label(a, GUILayout.Width(100));
            if (compare) GUILayout.Label(b, GUILayout.Width(100));
            GUILayout.EndHorizontal();
        }
    }
}
