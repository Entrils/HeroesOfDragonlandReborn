using System;
using HeroesOfDragonland.Combat;

namespace HeroesOfDragonland.Multiplayer
{
    // Server-only ballistic motion on the battlefield's level floor. NetworkTransform
    // replicates the result. The client can request a jump but cannot supply velocity.
    internal sealed class ArenaJump
    {
        private const float Height = 1.5f;
        private const float Gravity = 25f;
        private readonly AttackPressSequence presses = new AttackPressSequence();
        private float velocity;
        internal float GroundY { get; private set; }
        internal bool Airborne { get; private set; }

        internal bool ReadPress(uint sequence, bool sampled, bool suppressed)
        {
            AttackInputKind ignored;
            return sampled && presses.TryRead(sequence, 0, out ignored) && !suppressed && !Airborne;
        }

        internal void ResetInput() { presses.Reset(); }

        internal void Start(float groundY)
        {
            if (Airborne) return;
            GroundY = groundY;
            velocity = (float)Math.Sqrt(2 * Gravity * Height);
            Airborne = true;
        }

        internal float Advance(float y, float seconds)
        {
            if (!Airborne) return y;
            float next = y + (velocity - .5f * Gravity * seconds) * seconds;
            velocity -= Gravity * seconds;
            if (next > GroundY) return next;
            Land();
            return GroundY;
        }

        internal void HitCeiling() { velocity = 0; }
        internal void Land() { Airborne = false; velocity = 0; }
    }
}
