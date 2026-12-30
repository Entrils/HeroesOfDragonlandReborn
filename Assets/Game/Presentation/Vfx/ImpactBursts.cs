using System.Collections.Generic;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Profiles;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HeroesOfDragonland.Presentation.Vfx
{
    // One dynamic mesh per viewing camera. Fixed rings recycle the oldest cosmetics in a crowded fight.
    [DisallowMultipleComponent, RequireComponent(typeof(Camera)), DefaultExecutionOrder(390)]
    public sealed class ImpactBursts : MonoBehaviour
    {
        private struct Flying
        {
            public ImpactPattern.Fragment Fragment;
            public Vector3 Point, Side, Forward;
            public Color Tint;
            public float Start, Floor;
        }

        private struct Flash
        {
            public Vector3 Point, Forward;
            public Color Tint;
            public float Force, Start;
            public bool Parry, Execution, Pierce, Chop, Block, Broken;
        }

        private struct Spot
        {
            public Vector3 Point, Axis, Side;
            public float Start;
        }

        private readonly Flying[] flying = new Flying[768];
        private readonly Flash[] flashes = new Flash[18];
        private readonly (Vector3 point, float weight, bool heavy)[] windups = new (Vector3, float, bool)[12];
        private int windupFrame = -1, windupCount;
        private readonly Spot[] spots = new Spot[48];
        private readonly RaycastHit[] groundHits = new RaycastHit[12];
        private int nextParticle, nextFlash, nextSpot;
        private uint seed = 193;
        private readonly List<Vector3> vertices = new(9216);
        private readonly List<Vector3> coords = new(9216);
        private readonly List<Color> colors = new(9216);
        private readonly List<int> indices = new(13824);
        private ElementalFx elements;
        internal static ElementalFx ElementsAt(Vector3 point)
        {
            var display = DisplayAt(point);
            return display ? (display.elements ??= new ElementalFx(display)) : null;
        }
        private Camera view;
        private Mesh mesh;
        private Material material;
        private float liveUntil, airUntil;
        private static bool Blood => !LocalPlayerProfile.Current.Data.Settings.HideBlood;

        internal static void Windup(Vector3 tip, float weight, bool heavy)
        {
            if (weight < .2f || !Camera.main || (Camera.main.transform.position - tip).sqrMagnitude > 25 * 25) return;
            var display = DisplayAt(tip);
            if (!display) return;
            if (display.windupFrame != Time.frameCount)
            {
                display.windupCount = 0;
                display.windupFrame = Time.frameCount;
            }
            if (display.windupCount < display.windups.Length)
                display.windups[display.windupCount++] = (tip, weight, heavy);
        }

        internal static bool Play(GameObject target, DamageImpactCue cue, DamageImpact impact)
        {
            if (cue == DamageImpactCue.OtherDamage) return false;
            var display = DisplayAt(impact.Point);
            if (!display) return false;
            display.Emit(target, cue, impact);
            return true;
        }

        private static ImpactBursts DisplayAt(Vector3 point)
        {
            if (Application.isBatchMode) return null;
            var camera = Camera.main;
            if (!camera || (camera.transform.position - point).sqrMagnitude > 55 * 55) return null;
            if (!camera.TryGetComponent<ImpactBursts>(out var display))
                display = camera.gameObject.AddComponent<ImpactBursts>();
            return display.isActiveAndEnabled && display.material ? display : null;
        }

        private void Awake()
        {
            view = GetComponent<Camera>();
            var shader = Resources.Load<Shader>("Dragonland/Impact");
            if (!shader || !shader.isSupported) { enabled = false; return; }
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            mesh = new Mesh { name = "Battle impacts", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
        }

        private void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (material) Destroy(material);
        }

        private float Unit() => ImpactPattern.Unit(ref seed);

        private void Emit(GameObject target, DamageImpactCue cue, DamageImpact hit)
        {
            bool guard = cue != DamageImpactCue.MeleeHit;
            bool parry = cue == DamageImpactCue.Parried;
            bool arcane = hit.Weapon == ImpactWeapon.Magic;
            bool fatal = (hit.Flags & ContactFlags.Fatal) != 0;
            bool bleed = !guard && !arcane && Blood && (hit.Flags & ContactFlags.Flesh) != 0;
            bool metal = guard || (hit.Flags & ContactFlags.Metal) != 0;
            bool pierce = hit.Weapon is ImpactWeapon.Bow or ImpactWeapon.Spear;
            float force = hit.Execution ? 1.65f : parry || cue == DamageImpactCue.GuardBreak ? 1.38f :
                fatal || hit.Heavy || hit.Weapon == ImpactWeapon.Greatsword ? 1.23f : hit.Weapon == ImpactWeapon.Bow ? .76f : 1;
            var forward = Vector3.ProjectOnPlane(hit.Direction, Vector3.up);
            forward = forward.sqrMagnitude > .0001f ? forward.normalized : Vector3.forward;
            var side = Vector3.Cross(Vector3.up, forward);
            var point = hit.Point;
            float now = Time.time;
            var tint = cue == DamageImpactCue.Blocked ? new Color(.32f,.78f,1) :
                cue == DamageImpactCue.GuardBreak ? new Color(1,.26f,.075f) :
                arcane && !guard ? new Color(.22f,.62f,1) : parry ? new Color(1,.88f,.58f) :
                hit.Execution ? new Color(1,.22f,.045f) : new Color(1,.51f,.11f);
            flashes[nextFlash++ % flashes.Length] = new Flash
            {
                Point = point, Forward = forward, Force = force, Start = now, Tint = tint,
                Execution = hit.Execution, Parry = parry, Pierce = pierce,
                Block = cue == DamageImpactCue.Blocked, Broken = cue == DamageImpactCue.GuardBreak,
                Chop = (hit.Flags & ContactFlags.Greataxe) != 0
            };
            float floor = float.NegativeInfinity;
            if (bleed && Ground(target, point, forward, out var surface))
            {
                floor = surface.point.y;
                var axis = Vector3.ProjectOnPlane(forward, surface.normal).normalized;
                float scale = (.12f + Unit() * .085f) * force;
                spots[nextSpot++ % spots.Length] = new Spot
                {
                    Point = surface.point + surface.normal * .012f,
                    Axis = axis * scale * 1.52f, Side = Vector3.Cross(surface.normal, axis) * scale,
                    Start = now + Mathf.Clamp(Mathf.Sqrt(Mathf.Abs(point.y - floor) * .204f), .1f, .52f)
                };
                liveUntil = now + 5.6f;
            }
            airUntil = now + .8f;
            liveUntil = Mathf.Max(liveUntil, airUntil);
            int drops = bleed ? hit.Execution ? 38 : fatal ? 26 : pierce ? 10 : 16 : 0;
            int sparks = parry ? 38 : guard || hit.Execution ? 28 : arcane ? 16 : metal ? 13 : bleed ? 2 : 6;
            float bias = pierce ? 0 : (Unit() < .5f ? -.56f : .56f);
            for (int i = 0; i < drops + sparks; i++)
            {
                bool spark = i >= drops;
                var fragment = ImpactPattern.Launch(ref seed, spark, force, spark ? 1.13f : pierce ? .44f : 1f, spark ? 0 : bias);
                flying[nextParticle++ % flying.Length] = new Flying
                {
                    Fragment = fragment, Point = point, Side = side, Forward = forward, Start = now, Floor = floor,
                    Tint = spark ? tint : Color.Lerp(new Color(.105f,.001f,.004f), new Color(.49f,.008f,.009f), Unit())
                };
            }
        }

        private bool Ground(GameObject target, Vector3 point, Vector3 forward, out RaycastHit surface)
        {
            surface = default;
            var scene = target.scene.GetPhysicsScene();
            if (!scene.IsValid()) return false;
            int count = scene.Raycast(point + forward * (.12f + .38f * Unit()) + Vector3.up * .12f,
                Vector3.down, groundHits, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = groundHits[i];
                if (hit.distance >= best || hit.normal.y < .72f || hit.rigidbody ||
                    hit.collider.GetComponentInParent<DamageReceiver>()) continue;
                best = hit.distance;
                surface = hit;
            }
            return best < float.PositiveInfinity;
        }

        private void LateUpdate()
        {
            float now = Time.time;
            if (!view.isActiveAndEnabled || !material ||
                windupFrame != Time.frameCount && now >= liveUntil && (elements == null || !elements.Active)) return;
            vertices.Clear(); colors.Clear(); coords.Clear(); indices.Clear();
            if (windupFrame == Time.frameCount)
                for (int i = 0; i < windupCount; i++)
                {
                    var (tip, weight, heavy) = windups[i];
                    float radius = (heavy ? .18f : .092f) * weight;
                    var color = heavy ? new Color(1, .52f, .13f, weight * .88f) : new Color(1, .9f, .64f, weight * .62f);
                    Quad(tip, transform.right * radius, transform.up * radius, color, 2);
                    if (heavy) Quad(tip, transform.right * radius * 1.35f, transform.up * .016f, color, 1);
                }
            bool blood = Blood;
            if (blood)
                foreach (var spot in spots)
                {
                    float age = now - spot.Start;
                    if (age < 0 || age > 5 || spot.Axis == Vector3.zero) continue;
                    float size = .4f + .6f * Mathf.SmoothStep(0, 1, age * 10);
                    Quad(spot.Point, spot.Axis * size, spot.Side * size,
                        new Color(.082f,.002f,.004f,.8f * Mathf.Clamp01(5 - age)), 3);
                }
            if (now < airUntil) DrawFragments(now, blood);
            elements?.Draw(now, blood);
            if (indices.Count == 0) return;
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, coords);
            mesh.SetTriangles(indices, 0);
            var draw = new RenderParams(material)
            {
                camera = view, worldBounds = mesh.bounds, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false
            };
            Graphics.RenderMesh(draw, mesh, 0, Matrix4x4.identity);
        }

        private void DrawFragments(float now, bool blood)
        {
            foreach (var drop in flying)
            {
                float age = now - drop.Start;
                var f = drop.Fragment;
                if (age < 0 || age >= f.Lifetime || (!f.Spark && !blood)) continue;
                f.Sample(age, out float x, out float y, out float z);
                var position = drop.Point + drop.Side * x + drop.Forward * z + Vector3.up * y;
                if (position.y <= drop.Floor) continue;
                float fade = Mathf.Clamp01((1 - age / f.Lifetime) * 3);
                float radius = f.Radius * (.5f + .5f * fade);
                float drag = 1 + f.Drag * age;
                var velocity = (drop.Side * f.Across + drop.Forward * f.Forward + Vector3.up * f.Up)
                    / (drag * drag) - Vector3.up * (9.81f * age);
                var along = Vector3.ProjectOnPlane(velocity, transform.forward);
                var axis = along.sqrMagnitude < .0001f ? transform.up : along.normalized;
                float length = radius + Mathf.Min(.155f, along.magnitude * (f.Spark ? .019f : .011f));
                var tint = drop.Tint;
                tint.a = fade;
                Quad(position, axis * length, Vector3.Cross(transform.forward, axis) * radius, tint, f.Spark ? 1 : 0);
            }
            foreach (var flash in flashes)
            {
                float age = now - flash.Start;
                if (flash.Force <= 0 || age < 0 || age >= .3f) continue;
                float t = age / .3f;
                Color gold = flash.Tint;
                gold.a = Mathf.Pow(1 - t, 3);
                float size = (.29f + t * .18f) * flash.Force;
                Quad(flash.Point, transform.right * size, transform.up * size, gold, 2);
                if (flash.Block || flash.Broken)
                {
                    // A short shield arc stays intact on block and splits apart on guard break.
                    float split = flash.Broken ? t * .46f : 0;
                    float radius = .16f + .18f * (1 - (1 - t) * (1 - t));
                    for (int i = -10; i <= 10; i++)
                    {
                        if (flash.Broken && i == 0) continue;
                        float angle = i * .115f;
                        var normal = transform.up * Mathf.Cos(angle) + transform.right * Mathf.Sin(angle);
                        var center = flash.Point + (normal - transform.up * .75f) * radius
                            + transform.right * (Mathf.Sign(i) * split) - transform.up * (split * t);
                        Quad(center, Vector3.Cross(transform.forward, normal) * radius * .105f,
                            normal * (.025f * (1 - t)), gold, 1);
                    }
                }
                if (flash.Parry || flash.Execution)
                {
                    var across = Vector3.Cross(Vector3.up, flash.Forward);
                    if (Vector3.Dot(across, transform.right) < 0) across = -across;
                    var tangent = (transform.right + across * .36f + Vector3.up * (flash.Pierce ? .12f : .55f)).normalized;
                    if (flash.Execution && flash.Chop) tangent = (transform.right * .32f - transform.up).normalized;
                    var normal = Vector3.Cross(transform.forward, tangent).normalized;
                    gold.a = (1 - t) * (1 - t);
                    if (flash.Execution)
                    {
                        // A tapered cutting arc; thrusts leave a straighter, narrower trace.
                        float sweep = 1 - Mathf.Pow(1 - Mathf.Clamp01(age / .095f), 3);
                        float width = flash.Pierce ? .022f : flash.Chop ? .077f : .049f;
                        var last = flash.Point - tangent * .92f;
                        for (int i = 1; i <= 24; i++)
                        {
                            float u = i / 24f * (.5f + .5f * sweep);
                            float curve = Mathf.Sin(u * Mathf.PI);
                            var end = flash.Point + tangent * ((u * 2 - 1) * .92f)
                                + normal * ((flash.Pierce ? .032f : .21f) * curve * curve);
                            Quad((last + end) * .5f, (end - last) * .73f,
                                normal * (.008f + width * curve * (1 - t)), gold, 1);
                            last = end;
                        }
                    }
                    else
                    {
                        float radius = .14f + .49f * (1 - (1 - t) * (1 - t));
                        for (int i = 0; i < 32; i++)
                        {
                            float a = i * (Mathf.PI / 16);
                            var radial = tangent * Mathf.Cos(a) + normal * Mathf.Sin(a);
                            Quad(flash.Point + radial * radius, Vector3.Cross(transform.forward, radial) * radius * .14f,
                                radial * .014f, gold, 1);
                        }
                    }
                }
            }
        }

        // Modes 0–3 are droplet, spark, flash and stain. Modes 4–6 add filament, shard and vortex.
        internal void Quad(Vector3 p, Vector3 a, Vector3 b, Color color, float mode)
        {
            int n = vertices.Count;
            vertices.Add(p-a-b); vertices.Add(p+a-b); vertices.Add(p+a+b); vertices.Add(p-a+b);
            coords.Add(new Vector3(-1,-1,mode)); coords.Add(new Vector3(1,-1,mode));
            coords.Add(new Vector3(1,1,mode)); coords.Add(new Vector3(-1,1,mode));
            for (int i = 0; i < 4; i++) colors.Add(color);
            indices.Add(n); indices.Add(n+1); indices.Add(n+2);
            indices.Add(n); indices.Add(n+2); indices.Add(n+3);
        }
    }
}
