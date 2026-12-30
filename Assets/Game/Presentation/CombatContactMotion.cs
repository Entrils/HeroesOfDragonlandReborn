using HeroesOfDragonland.Combat;
using UnityEngine;

namespace HeroesOfDragonland.Presentation
{
    // All vectors are expressed in the actor's local frame. Opposing pushes may cancel,
    // but the torso still compresses under the combined load.
    internal sealed class CombatContactMotion
    {
        private struct Impulse
        {
            internal double Start;
            internal float Duration, Load;
            internal Vector3 Shift, Bend;
        }

        private readonly Impulse[] hits = new Impulse[6];
        private int cursor;

        internal void Clear()
        {
            System.Array.Clear(hits, 0, hits.Length);
            cursor = 0;
        }

        internal void Add(double now, DamageImpactCue cue, Vector3 incoming, float strength, bool attacker)
        {
            Vector3 direction = Vector3.ProjectOnPlane(incoming, Vector3.up).normalized;
            if (direction == Vector3.zero) direction = attacker ? Vector3.forward : Vector3.back;
            float twist = Mathf.Abs(direction.x) > .12f ? Mathf.Sign(direction.x) : 1;
            float weight = Mathf.Clamp(strength / .04f, .4f, 2);
            float lean, turn, load, duration;
            if (attacker)
            {
                direction = -direction;
                // The weapon bounces back off a guard. A parry opens the attacking shoulder.
                (lean, turn, load, duration) = cue switch
                {
                    DamageImpactCue.Parried => (8f, 13f, .8f, .29f),
                    DamageImpactCue.Blocked => (4f, 6f, .35f, .17f),
                    _ => (1.7f, -2f, .15f, .115f)
                };
                if (cue != DamageImpactCue.Parried) strength *= .42f;
            }
            else
            {
                (lean, turn, load, duration) = cue switch
                {
                    DamageImpactCue.Blocked => (3f, -2f, .75f, .15f),
                    DamageImpactCue.Parried => (-2f, -9f, .15f, .18f),
                    DamageImpactCue.GuardBreak => (9f, 5f, 1.15f, .32f),
                    _ => (6f, 4f, .45f, .21f)
                };
                if (cue == DamageImpactCue.Parried) strength *= -.2f;
            }

            hits[cursor] = new Impulse
            {
                Start = now, Duration = duration, Load = load * weight,
                Shift = direction * strength,
                Bend = (Vector3.Cross(Vector3.up, direction) * lean + Vector3.up * (turn * twist)) * weight
            };
            cursor = (cursor + 1) % hits.Length;
        }

        internal void Sample(double now, out Vector3 offset, out Vector3 angles)
        {
            offset = angles = Vector3.zero;
            float compression = 0;
            foreach (var hit in hits)
            {
                if (hit.Duration <= 0) continue;
                float t = (float)(now - hit.Start) / hit.Duration;
                if (t < 0 || t >= 1) continue;
                // Fast load, slower release and a small spring back to the authored pose.
                float load = t < .17f ? Mathf.SmoothStep(.25f, 1, t / .17f)
                    : Mathf.SmoothStep(1, 0, (t - .17f) / .83f);
                float rebound = t > .58f ? .13f * Mathf.Sin((t - .58f) * Mathf.PI / .42f) : 0;
                offset += hit.Shift * load;
                angles += hit.Bend * (load - rebound);
                compression += hit.Load * load;
            }
            offset.y -= .018f * Mathf.Min(1.6f, compression);
            offset = Vector3.ClampMagnitude(offset, .08f);
            angles = Vector3.ClampMagnitude(angles, 17);
        }
    }
}
