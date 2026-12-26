using System;

namespace HeroesOfDragonland.Presentation.Vfx
{
    // Local ballistic frame: X across the strike, Y vertical, Z along the strike.
    // No UnityEngine.Random calls: rendering a hit must not perturb the simulation.
    internal static class ImpactPattern
    {
        internal struct Fragment
        {
            public float Across, Up, Forward, Drag, Lifetime, Radius, Heat;
            public bool Spark;

            internal void Sample(float age, out float x, out float y, out float z)
            {
                float flight = age / (1 + Drag * age);
                x = Across * flight;
                z = Forward * flight;
                y = Up * flight - 4.905f * age * age;
            }
        }

        internal static float Unit(ref uint state)
        {
            state = unchecked(state * 1664525u + 1013904223u);
            return (state >> 8) * (1f / 16777216f);
        }

        internal static Fragment Launch(ref uint seed, bool spark, float force, float spread, float bias)
        {
            float angle = Unit(ref seed) * 6.2831853f;
            float radius = .22f + .78f * Unit(ref seed);
            float speed = force * (spark ? 4.1f : 2.45f) * (.44f + 1.12f * Unit(ref seed));
            float heat = Unit(ref seed);
            return new Fragment
            {
                Spark = spark, Heat = heat,
                Across = speed * ((float)Math.Cos(angle) * radius * spread + bias),
                Up = speed * (.29f + (float)Math.Sin(angle) * radius * .78f),
                Forward = speed * (spark ? -.25f - .64f * Unit(ref seed) : .22f + .63f * Unit(ref seed)),
                Drag = (spark ? 2f : 1f) + .8f * Unit(ref seed),
                Lifetime = spark ? .12f + heat * .39f : .31f + heat * .39f,
                Radius = force * (spark ? .004f + .008f * heat : .009f + .023f * heat * heat)
            };
        }
    }
}
