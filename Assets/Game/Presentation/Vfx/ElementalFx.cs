using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Items;
using UnityEngine;

namespace HeroesOfDragonland.Presentation.Vfx
{
    internal enum Motif
    {
        Charge, ChargeFire, ChargeLife, Projectile, Explosion, Heal, Ward, Shatter, Burn, Frost, Stun, Bleed,
        Storm, Drain, Mirror, Ignite, Wound, Freeze, Enrage, Warden, Collapse, Art, Fortify, Empower
    }

    // Submissions are values, not GameObjects. The camera submits these quads with the impact mesh.
    internal sealed partial class ElementalFx
    {
        private struct Cue
        {
            public Motif Kind;
            public Vector3 Point, Direction;
            public float Start, Life, Radius, Progress;
            public WeaponArt Art;
            public int Index;
        }

        private readonly ImpactBursts owner;
        private readonly Cue[] frame = new Cue[48];
        private readonly Cue[] bursts = new Cue[24];
        internal const int Limit = 768;
        private int frameCount, next, stamp = -1;
        private float until;
        private Vector3 right, up, forward;
        private static readonly Vector3 Y = Vector3.up;
        private static readonly Color Fire = new(1, .21f, .021f);
        private static readonly Color Ice = new(.17f, .79f, 1);
        private static readonly Color Life = new(.15f, 1, .52f);
        private static readonly Color Gold = new(1, .62f, .08f);
        private static readonly Color Void = new(.51f, .09f, 1);
        private static readonly Color Red = new(.94f, .018f, .028f);
        private const float Tau = Mathf.PI * 2;

        internal ElementalFx(ImpactBursts owner) => this.owner = owner;
        internal bool Active => until > Time.time || stamp == Time.frameCount && frameCount != 0;
        internal int Quads { get; private set; }

        internal void Frame(Motif kind, Vector3 point, float progress = 0, Vector3 direction = default, float radius = 1)
        {
            if (stamp != Time.frameCount) { stamp = Time.frameCount; frameCount = 0; }
            if (frameCount == frame.Length) return;
            frame[frameCount++] = new Cue { Kind = kind, Point = point, Direction = direction,
                Radius = radius, Progress = Mathf.Clamp01(progress) };
        }

        internal void Burst(Motif kind, Vector3 point, float life, Vector3 direction = default, float radius = 1,
            WeaponArt art = WeaponArt.None, int index = 0)
        {
            bursts[next] = new Cue { Kind = kind, Point = point, Direction = direction, Start = Time.time,
                Life = life, Radius = radius, Art = art, Index = index };
            next = (next + 1) % bursts.Length;
            until = Mathf.Max(until, Time.time + life);
        }

        internal void Relic(RelicPower effect, Vector3 from, Vector3 point)
        {
            switch (effect)
            {
                case RelicPower.Storm: Burst(Motif.Storm, point, .32f, from - point); break;
                case RelicPower.Drain: Burst(Motif.Drain, point, .48f, from - point); break;
                case RelicPower.Mirror: Burst(Motif.Mirror, point, .35f, from - point); break;
                case RelicPower.Fire: Burst(Motif.Ignite, point, .32f); break;
                case RelicPower.Frost: Burst(Motif.Freeze, point, .42f); break;
                case RelicPower.Rend: Burst(Motif.Wound, point, .33f); break;
            }
        }

        internal void Status(CombatStatus status, Vector3 point)
        {
            if ((status & CombatStatus.Burning) != 0) Frame(Motif.Burn, point);
            if ((status & CombatStatus.Frozen) != 0) Frame(Motif.Frost, point);
            if ((status & CombatStatus.Stunned) != 0) Frame(Motif.Stun, point + Y * .92f);
            if ((status & CombatStatus.Bleeding) != 0) Frame(Motif.Bleed, point);
            if ((status & CombatStatus.Fortified) != 0) Frame(Motif.Fortify, point);
            if ((status & CombatStatus.Empowered) != 0) Frame(Motif.Empower, point);
        }

        internal void Draw(float now, bool blood)
        {
            Quads = 0;
            right = owner.transform.right;
            up = owner.transform.up;
            forward = owner.transform.forward;
            if (stamp == Time.frameCount)
                for (int i = 0; i < frameCount && Quads < Limit; i++)
                    DrawContinuous(frame[i], now, blood);
            frameCount = 0;
            for (int i = 1; i <= bursts.Length && Quads < Limit; i++)
            {
                ref var cue = ref bursts[(next + bursts.Length - i) % bursts.Length];
                float age = now - cue.Start;
                if (age >= 0 && age < cue.Life) DrawBurst(cue, age / cue.Life, blood);
            }
        }

        private void Quad(Vector3 p, Vector3 axis, Vector3 side, Color color, float alpha, int mode)
        {
            if (Quads >= Limit || alpha <= .001f) return;
            color.a = Mathf.Clamp01(alpha);
            owner.Quad(p, axis, side, color, mode);
            Quads++;
        }

        private void Light(Vector3 p, Color color, float size, float alpha)
            => Quad(p, right * size, up * size, color, alpha, 2);

        private void Stroke(Vector3 start, Vector3 end, Color color, float width, float alpha, int mode = 4)
        {
            var axis = end - start;
            Quad((start + end) * .5f, axis * (mode == 5 ? .5f : .69f),
                Vector3.Cross(forward, axis).normalized * width, color, alpha, mode);
        }

        private static Vector3 Orbit(float a) => new(Mathf.Cos(a), 0, Mathf.Sin(a));

        private void Arc(Vector3 p, Vector3 x, Vector3 y, float radius, float a, float sweep,
            Color color, float width, float alpha, int segments)
        {
            Vector3 last = p + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * radius;
            for (int i = 1; i <= segments; i++)
            {
                float angle = a + sweep * i / segments;
                Vector3 tip = p + (x * Mathf.Cos(angle) + y * Mathf.Sin(angle)) * radius;
                Stroke(last, tip, color, width, alpha);
                last = tip;
            }
        }

        private void DrawContinuous(Cue cue, float time, bool blood)
        {
            Vector3 p = cue.Point;
            float t = cue.Progress;
            float pulse = .5f + .5f * Mathf.Sin(time * 6);
            switch (cue.Kind)
            {
                case Motif.Charge:
                case Motif.ChargeFire:
                case Motif.ChargeLife:
                    Color energy = cue.Kind == Motif.ChargeFire ? Fire : cue.Kind == Motif.ChargeLife ? Life : Ice;
                    Light(p, energy, .24f + .39f * t, .55f + t * .45f);
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * 2.4f + time * 5;
                        var ray = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                        float r = .08f + .32f * Mathf.Repeat(i * .37f - time * 1.65f, 1);
                        Stroke(p + ray * r, p + ray * (r + .08f), energy, .031f, .85f, cue.Kind == Motif.ChargeLife ? 5 : 4);
                    }
                    break;
                case Motif.Projectile:
                    float size = Mathf.Clamp(cue.Radius, .12f, .4f);
                    Light(p, Fire, size * 2.6f, .9f);
                    for (int i = 0; i < 7; i++)
                    {
                        float s = i / 7f;
                        var point = p - cue.Direction * (size * 4.7f * s * t) + Y * (.15f * s * s);
                        point += right * (Mathf.Sin(time * 25 - i) * s * .06f);
                        Light(point, Color.Lerp(Gold, Fire, s), size * (1.3f - s), .8f * (1 - s));
                    }
                    break;
                case Motif.Ward:
                    for (int i = 0; i < 3; i++)
                    {
                        float a = time * 1.25f + i * Tau / 3;
                        var center = p + Orbit(a) * .55f + Y * (.055f * pulse);
                        Arc(center, Orbit(a + Mathf.PI / 2), Y, .17f, Mathf.PI / 2, Tau, Ice, .023f, .5f, 6);
                        Light(center, Ice, .21f, .16f);
                    }
                    break;
                case Motif.Burn:
                case Motif.Bleed:
                    if (cue.Kind == Motif.Bleed && !blood) break;
                    for (int i = 0; i < 9; i++)
                    {
                        bool hot = cue.Kind == Motif.Burn;
                        float u = Mathf.Repeat(time * (hot ? 1.8f : 1.3f) + i * .38f, 1);
                        var q = p + Orbit(i * 2.4f + u * .43f) * .4f + Y * (hot ? u - .62f : .17f - u * .8f);
                        if (hot) Stroke(q, q + Y * (.14f + .22f * (1 - u)) + right * (.055f * Mathf.Sin(i + time * 15)),
                            Color.Lerp(Gold, Fire, u), .105f * (1 - u), .9f * (1 - u));
                        else Quad(q, -up * .052f, right * .023f, Red * .45f, 1 - u, 0);
                    }
                    break;
                case Motif.Frost:
                    for (int i = 0; i < 11; i++)
                    {
                        var dir = Orbit(i * Tau / 11);
                        var basePoint = p - Y * .73f + dir * .25f;
                        Stroke(basePoint, basePoint + dir * .31f + Y * (.46f + i % 3 * .19f), Ice, .13f, .86f, 5);
                    }
                    break;
                case Motif.Stun:
                    for (int i = 0; i < 3; i++)
                    {
                        var star = p + Orbit(time * 4 + Tau * i / 3) * .32f + Y * (.07f * Mathf.Sin(i + time * 5));
                        Light(star, Gold, .16f, .91f);
                        Stroke(star - up * .09f, star + up * .09f, Gold, .025f, .9f);
                    }
                    break;
                case Motif.Fortify:
                case Motif.Empower:
                    bool power = cue.Kind == Motif.Empower;
                    for (int i = 0; i < 6; i++)
                    {
                        float a = Tau * i / 6 + time * (power ? 1.6f : -.85f);
                        var q = p + Orbit(a) * .52f - Y * (power ? .38f : .63f);
                        if (power) Stroke(q, q + Y * (.25f + pulse * .16f), Fire, .05f, .8f, 5);
                        else Stroke(q, q - Orbit(a + Mathf.PI / 2) * .22f, Gold, .06f, .77f, 5);
                    }
                    break;
                case Motif.Enrage:
                    for (int i = 0; i < 10; i++)
                    {
                        var ray = Orbit(i * Tau / 10 + t * 5);
                        var q = p + ray * (1.35f - t * .4f) + Y * (.25f + 2.5f * Mathf.Repeat(i * .33f + t * 2, 1));
                        Stroke(q, q + Y * .59f - ray * .16f, Color.Lerp(Ice, Fire, t), .14f, .86f, 5);
                    }
                    break;
                case Motif.Warden:
                    Light(p + Y * 1.95f + cue.Direction * .74f, Gold, .38f + t * .58f, t * .72f);
                    break;
            }
        }
    }
}
