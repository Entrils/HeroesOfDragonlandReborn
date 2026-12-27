using System;

namespace HeroesOfDragonland.Items
{
    // Stable values identify a definition on both peers. Zero keeps legacy traps unchanged.
    public enum TacticalKind { Trap, FireBomb, FrostBomb, SmokeBomb, FlashBomb, ScoutTotem, HealingTotem, Barricade, WarBanner }

    internal static class TacticalRules
    {
        internal static bool Thrown(TacticalKind kind) { return kind >= TacticalKind.FireBomb && kind <= TacticalKind.FlashBomb; }
        internal static float Cooldown(TacticalKind kind) { return kind == TacticalKind.Trap ? 0 : Thrown(kind) ? 8 : 15; }

        // Test a sight segment against the horizontal smoke disc. Very close targets remain visible.
        internal static bool Obscured(float ax, float az, float bx, float bz, float radius)
        {
            float x = bx - ax, z = bz - az, length = x * x + z * z;
            if (length <= 4) return false;
            float t = Math.Max(0, Math.Min(1, -(ax * x + az * z) / length));
            float dx = ax + x * t, dz = az + z * t;
            return dx * dx + dz * dz <= radius * radius;
        }
    }

    internal struct TimedRestoration
    {
        private float left, total;
        internal bool Active { get { return left > 0; } }
        internal TimedRestoration(float amount, float seconds) { left = seconds; total = amount; }
        internal float Advance(float seconds)
        {
            if (left <= 0 || seconds <= 0) return 0;
            float step = Math.Min(seconds, left);
            float amount = step == left ? total : total * (step / left);
            left -= step;
            total -= amount;
            return amount;
        }
    }
}
