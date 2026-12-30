namespace HeroesOfDragonland.Multiplayer
{
    internal static class BattlefieldRules
    {
        internal const float PlayerSight = 14f;
        internal const float TowerSight = 16f;
        internal const float BrushRadius = 1.65f;
        internal const float ContactSeconds = .48f;
        internal const float Pulse = .2f;
        internal const float BlessingSeconds = 90f;
        internal const float BlessingDamage = .15f;
        internal const float FinalThreshold = .25f;

        internal static bool Inside(float x, float z, float radius)
        {
            return x*x + z*z <= radius*radius;
        }

        internal static bool Concealed(float dx, float dz, bool sameBrush, bool ward)
        {
            return !ward && !sameBrush && !Inside(dx, dz, 2.5f);
        }

        internal static int Wear(float remaining)
        {
            return remaining <= 0 ? 3 : remaining <= .3f ? 2 : remaining <= .65f ? 1 : 0;
        }

        internal static bool FinalPhase(float health, float max, bool busy)
        {
            return !busy && health > 0 && health <= max * FinalThreshold;
        }

        internal static bool InBand(float squaredDistance, float inner, float outer)
        {
            return squaredDistance >= inner * inner && squaredDistance <= outer * outer;
        }

        internal static float BlessingTime(bool playing, bool winner, float end, float now)
        {
            return playing && winner && now < end ? end - now : 0;
        }
    }
}
