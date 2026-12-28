using System;
using System.Globalization;
using System.Text;

namespace HeroesOfDragonland.Multiplayer
{
    internal static class ScoreboardRules
    {
        internal static float LevelFraction(long current, int required, bool maximum)
        {
            if (maximum) return 1f;
            if (current <= 0 || required <= 0) return 0f;
            return Math.Min(1f, (float)current / required);
        }

        internal static int Ping(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0) return -1;
            return (int)Math.Max(1, Math.Round(Math.Min(9999, seconds * 1000), MidpointRounding.AwayFromZero));
        }

        // Match the profile's 28-character budget without cutting through a surrogate pair.
        internal static string Nickname(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "Player";
            var name = new StringBuilder(28);
            for (int i = 0; i < input.Length && name.Length < 28; i++)
            {
                char c = input[i];
                if (char.IsSurrogatePair(input, i))
                {
                    if (name.Length + 2 > 28) break;
                    name.Append(c).Append(input[++i]);
                    continue;
                }
                if (char.IsControl(c) || char.IsSurrogate(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format) continue;
                name.Append(char.IsWhiteSpace(c) ? ' ' : c);
            }
            string text = name.ToString().Trim();
            return text.Length == 0 ? "Player" : text;
        }
    }
}
