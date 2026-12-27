using HeroesOfDragonland.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeroesOfDragonland.Presentation.Vfx
{
    // One bounded set of ribbons and two emitters per casting actor. No projectile GameObjects.
    internal sealed class WeaponArtTrails
    {
        private static Material light, ember;
        private readonly GameObject root;
        private readonly LineRenderer[] lines = new LineRenderer[5];
        private readonly ParticleSystem sparks, arrows;
        private readonly Vector3[] curve = new Vector3[49];
        private Color tint;
        private int used, burst, volley;
        private static int emissionFrame = -1, particlesLeft;
        private float previous;
        private WeaponArt active;
        private Vector3 f, r;
        private static readonly Vector3 Up = Vector3.up;

        internal WeaponArtTrails(Transform actor)
        {
            root = new GameObject("Weapon art light") { hideFlags = HideFlags.DontSave };
            root.transform.SetParent(actor, false);
            if (!light) light = new Material(Resources.Load<Shader>("Arsenal/RelicLight")) { hideFlags = HideFlags.HideAndDontSave };
            if (!ember) ember = new Material(Resources.Load<Shader>("Arsenal/Cinders")) { hideFlags = HideFlags.HideAndDontSave };
            for (int i = 0; i < lines.Length; i++)
            {
                var ribbon = new GameObject("Filament");
                ribbon.transform.SetParent(root.transform, false);
                var line = lines[i] = ribbon.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.sharedMaterial = light;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.positionCount = curve.Length;
                line.enabled = false;
            }
            sparks = Emitter(false);
            arrows = Emitter(true);
        }

        private ParticleSystem Emitter(bool shafts)
        {
            var obj = new GameObject(shafts ? "Volley" : "Motes");
            obj.transform.SetParent(root.transform, false);
            var ps = obj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = shafts ? 72 : 64;
            main.gravityModifier = shafts ? 0 : .65f;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = !shafts;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, 0));
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = shafts ? light : ember;
            if (shafts)
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = .064f;
                renderer.lengthScale = 1;
            }
            return ps;
        }

        internal void Hide()
        {
            active = WeaponArt.None;
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            arrows.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (var line in lines) line.enabled = false;
        }

        private void Stroke(float width, float opacity, bool even = false)
        {
            var line = lines[used++];
            line.enabled = true;
            line.startWidth = width;
            line.endWidth = even ? width : width * .18f;
            line.startColor = new Color(tint.r, tint.g, tint.b, opacity);
            line.endColor = even ? line.startColor : new Color(tint.r, tint.g, tint.b, 0);
            line.SetPositions(curve);
        }

        private Vector3 Radial(float angle) => f * Mathf.Cos(angle) + r * Mathf.Sin(angle);
        private void Arc(Vector3 center, float radius, float angle, float sweep, float slope, float width, float alpha)
        {
            for (int i = 0; i < curve.Length; i++)
            {
                float v = i / 48f;
                curve[i] = center + Radial(angle + sweep * v) * radius + Up * (v * slope);
            }
            Stroke(width, alpha, Mathf.Abs(sweep) > 6.27f);
        }

        internal void Draw(WeaponArtRules rules, float t, Vector3 origin, Vector3 center, Vector3 facing)
        {
            if (active != rules.Art || t < previous)
            {
                Hide();
                active = rules.Art;
                sparks.Play();
                arrows.Play();
                burst = volley = 0;
            }
            previous = t;
            f = facing;
            r = Vector3.Cross(Up, facing);
            used = 0;
            tint = active switch
            {
                WeaponArt.BladeDance => new Color(1, .62f, .15f),
                WeaponArt.Bastion => new Color(.52f, .84f, 1),
                WeaponArt.Impale => new Color(.1f, 1, .85f),
                WeaponArt.Earthsplitter => new Color(1, .36f, .055f),
                WeaponArt.Whirlwind => new Color(1, .035f, .08f),
                WeaponArt.ArrowRain => new Color(1, .65f, .26f),
                _ => new Color(.65f, .22f, 1)
            };
            float a = Mathf.Clamp01((rules.Duration - t) * 5);
            float radius = rules.Radius;
            float age = t - rules.First;
            Vector3 floor = center - Up * (rules.Ranged ? .82f : 1.24f);
            if (rules.Ranged)
            {
                Arc(floor, radius, 0, Mathf.PI * 2, 0, .13f, .56f * a);
                Arc(floor, radius * .92f, -t * 5, 2.8f, 0, .22f, a);
            }
            switch (active)
            {
                case WeaponArt.BladeDance:
                    int cut = Mathf.Clamp(Mathf.RoundToInt(age / rules.Interval), 0, 2);
                    float swing = (age - cut * rules.Interval) / rules.Interval;
                    float sign = cut == 1 ? -1 : 1;
                    float intensity = Mathf.Clamp01(1 - Mathf.Abs(swing * 2));
                    for (int i = 0; i <= 1 + rules.Rank; i++)
                        Arc(origin - Up * (.22f + swing * sign), radius - .11f * i, -3 * swing * sign,
                            2.1f * sign, .45f * sign, i == 0 ? .38f : .092f, intensity);
                    break;
                case WeaponArt.Bastion:
                    for (int i = 0; i < curve.Length; i++)
                    {
                        float angle = Mathf.PI * 2 * i / 48;
                        curve[i] = origin + f * (1 + age) - Up * .15f
                            + (r * Mathf.Cos(angle) + Up * Mathf.Sin(angle)) * Mathf.Clamp01(age * 5 + .31f);
                    }
                    Stroke(.24f, a, true);
                    Arc(origin - Up, radius * Mathf.Clamp01(age * 7), -1.05f, 2.1f, .14f, .31f, a);
                    break;
                case WeaponArt.Impale:
                    for (int j = 0; j < 2 + rules.Rank; j++)
                    {
                        var tip = origin + f * radius * Mathf.Clamp01((t - .12f) * 4);
                        for (int i = 0; i < curve.Length; i++)
                        {
                            float v = i / 48f, angle = 10 * v + j * 2.9f + 16 * t;
                            curve[i] = Vector3.Lerp(tip, center, v) + (r * Mathf.Cos(angle) + Up * Mathf.Sin(angle)) * v * .48f;
                        }
                        Stroke(.19f, a);
                    }
                    break;
                case WeaponArt.Earthsplitter:
                    float front = radius * Mathf.Clamp01((age + rules.Interval) / (rules.Interval * rules.Pulses));
                    for (int j = 0; j < 2 + rules.Rank; j++)
                    {
                        for (int i = 0; i < curve.Length; i++)
                        {
                            float noise = Mathf.Sin(43 * i + j * 25 + t * 38);
                            curve[i] = floor + Radial(-1 + i / 24f) * Mathf.Max(0, front - .27f * j + noise * .12f)
                                + Up * (.19f + .16f * noise);
                        }
                        Stroke(j == 0 ? .6f : .18f, age >= 0 ? a : 0, true);
                    }
                    break;
                case WeaponArt.Whirlwind:
                    for (int j = 0; j < 2 + rules.Rank; j++)
                        Arc(origin - Up * (.65f - j * .24f), radius - j * .19f, t * 11 + j * 2.2f,
                            -4.5f, .62f, .39f, a * Mathf.Clamp01(t * 4));
                    break;
                case WeaponArt.ArrowRain:
                    while (volley < rules.Pulses && t >= rules.At(volley) - .29f)
                    {
                        float until = rules.At(volley++) - t;
                        if (until > 0) Emit(arrows, floor, radius, 19 + rules.Rank * 8, until);
                    }
                    break;
                case WeaponArt.Abyss:
                    for (int j = 0; j < 3; j++)
                    {
                        for (int i = 0; i < curve.Length; i++)
                        {
                            float v = i / 48f;
                            curve[i] = floor + Radial(-t * 6 + v * 8 + j * 2.094f) * v * radius
                                + Up * ((1 - v) * (1 - v) * 2.2f);
                        }
                        Stroke(.52f, a);
                    }
                    break;
            }
            while (used < lines.Length) lines[used++].enabled = false;
            while (burst < rules.Pulses && t >= rules.At(burst))
            {
                ++burst;
                Vector3 point = rules.Ranged ? floor : origin + f * 1.2f;
                if (active == WeaponArt.Earthsplitter) point = floor + f * (radius * burst / rules.Pulses);
                if (active == WeaponArt.Whirlwind) point = origin - Up * .35f;
                if (t - rules.At(burst - 1) > .18f) continue;
                ImpactBursts.ElementsAt(point)?.Burst(Motif.Art, point, .32f, f, radius, active, burst);
                Emit(sparks, point, rules.Ranged ? radius : .6f, 10 + 5 * rules.Rank, 0);
            }
        }

        private void Emit(ParticleSystem ps, Vector3 center, float radius, int count, float flight)
        {
            if (emissionFrame != Time.frameCount)
            {
                emissionFrame = Time.frameCount;
                particlesLeft = 120;
            }
            count = Mathf.Min(count, particlesLeft);
            particlesLeft -= count;
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Radial(i * 2.4f + (flight > 0 ? volley : burst));
                Vector3 velocity = flight > 0 ? -Up * 26 + f * 4 : dir * 2 + Up * (1 + i % 6);
                if (active == WeaponArt.Abyss) velocity = -dir * 6 + Up * 4;
                ps.Emit(new ParticleSystem.EmitParams
                {
                    position = center + dir * (radius * Mathf.Sqrt((i + .5f) / count)) - velocity * flight,
                    velocity = velocity,
                    startColor = Color.Lerp(tint, Color.white, (i % 5) * .1f),
                    startLifetime = flight > 0 ? flight + .02f : .18f + i % 5 * .05f,
                    startSize = flight > 0 ? .105f : .085f + .02f * (i % 4)
                }, 1);
            }
        }
    }
}
