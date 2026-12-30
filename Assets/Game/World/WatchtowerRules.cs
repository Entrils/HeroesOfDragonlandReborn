using System;
using HeroesOfDragonland.Teams;

namespace HeroesOfDragonland.Multiplayer
{
    internal static class WatchtowerRules
    {
        internal const int Durability = 420;
        internal const float Flank = 40.5f;
        internal const float Radius = 1.55f;
        internal const float Range = 5f;
        internal const float Damage = 18f;
        internal const float ShotInterval = 1.5f;
        internal const float ArrowSpeed = 26f;
        internal const float LandingDistance = 2.85f;
        internal const int Windows = 12;
        internal const int LandingSlots = 12;
        internal const float SillHeight = 5.45f;
        internal const float MuzzleRadius = 1.77f;

        internal static int Index(TeamId team)
        {
            return team == TeamId.TeamA ? 0 : team == TeamId.TeamB ? 1 : -1;
        }

        internal static float LandingDegrees(int slot)
        {
            return (slot % 2 == 0 ? 1 : -1) * ((slot + 1) / 2) * (360f / LandingSlots);
        }

        internal static bool Enemy(TeamId owner, TeamId other)
        {
            return Index(owner) >= 0 && Index(other) >= 0 && owner != other;
        }

        internal static bool InRange(float dx, float dz)
        {
            return dx * dx + dz * dz <= Range * Range;
        }

        internal static int Strike(int previous, float amount)
        {
            if (!(amount > 0) || float.IsInfinity(amount)) return previous;
            return Math.Min(Durability, previous + (int)Math.Ceiling(Math.Min(amount, Durability)));
        }

        internal static bool CanTravel(TeamId owner, TeamId player, int damage, bool grounded, bool busy)
        {
            return Index(owner) >= 0 && owner == player && damage >= 0 && damage < Durability && grounded && !busy;
        }
    }
}
