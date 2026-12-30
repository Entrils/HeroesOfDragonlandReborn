using HeroesOfDragonland.Multiplayer;
using UnityEngine;

namespace HeroesOfDragonland.World
{
    // Pure sampling makes spectating, reconnects and rematches independent of local frame time.
    internal readonly struct BattlefieldWeather
    {
        internal const float CycleSeconds = 720f;
        internal readonly float Seconds, Hour, Daylight, Twilight, Cloud, Rain, Mist;
        internal readonly Quaternion LightRotation;
        internal readonly bool Active;

        internal static BattlefieldWeather ForMatch(NetworkMatch match)
        {
            if (match == null || match.Object == null || !match.Object.IsValid ||
                match.State is not (MatchPhase.Playing or MatchPhase.Finished))
                return new BattlefieldWeather(0, 0);
            return new BattlefieldWeather(match.PlayingSeconds, match.RoundNumber);
        }

        internal BattlefieldWeather(float seconds, int round)
        {
            Active = round > 0;
            Seconds = Mathf.Max(0, seconds);
            Hour = Mathf.Repeat(16.5f + Seconds * (24f / CycleSeconds), 24);
            float angle = (Hour - 6) * Mathf.PI / 12;
            float elevation = Mathf.Sin(angle);
            Daylight = Ease(-.32f, .32f, elevation);
            Twilight = 1 - Ease(0, .56f, Mathf.Abs(elevation));
            // One shadow caster. Cross the horizon with soft shadows and a continuous bearing.
            LightRotation = Quaternion.Euler(12 + 48 * Mathf.Abs(elevation), 95 + (Hour - 6) * 15, 0);

            // Two fronts per day, alternating the order of the rain and the mist.
            const float interval = CycleSeconds * .5f;
            float t = Mathf.Repeat(Seconds, interval);
            bool wetFirst = ((Mathf.FloorToInt(Seconds / interval) + round) & 1) != 0;
            float front = wetFirst ? t : interval - t;
            Cloud = .12f + .84f * Window(front, 24, 84, 146, 208);
            Rain = Window(front, 72, 98, 134, 168);
            Mist = Window(front, 184, 232, 274, 334);
        }

        private static float Window(float t, float start, float full, float fade, float end)
            => Ease(start, full, t) * (1 - Ease(fade, end, t));

        private static float Ease(float a, float b, float t)
            => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
    }
}
