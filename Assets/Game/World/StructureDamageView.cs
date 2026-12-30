using HeroesOfDragonland.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeroesOfDragonland.Multiplayer
{
    // Cosmetic only. Each peer derives wear from replicated health, including late joins.
    internal sealed class StructureDamageView : MonoBehaviour
    {
        private GameAudioService audioService;
        private Material surface, ink, ash, glow;
        private Mesh chunk;
        private GameObject cracks;
        private ParticleSystem dust, flame;
        private Vector3 size;
        private bool tower, gate;
        private int stage;
        private float nextPuff, elapsed;
        private int plume;
        private bool landed;

        internal static StructureDamageView Attach(Component owner, GameAudioService sound, Material stone, Vector3 dimensions)
        {
            if (Application.isBatchMode) return null;
            var view = owner.gameObject.AddComponent<StructureDamageView>();
            view.tower = owner is Watchtower;
            view.gate = owner is NetworkFortressGate;
            view.audioService = sound;
            view.surface = stone;
            view.size = dimensions;
            view.enabled = false;
            return view;
        }

        internal void Apply(float fraction, bool feedback)
        {
            int next = BattlefieldRules.Wear(fraction);
            if (next == stage) return;
            stage = next;
            enabled = false;
            if (cracks) cracks.SetActive(stage is 1 or 2);
            if (stage == 0)
            {
                if (dust) dust.Clear();
                if (flame) flame.Clear();
                return;
            }
            if (stage < 3 && !cracks) BuildCracks();
            if (stage == 1 || (stage == 3 && !feedback)) return;
            if (!dust)
            {
                ash = new Material(Resources.Load<Shader>("SiegeDust"));
                dust = Emitter(ash, "Ash and stone dust");
            }
            if (stage == 2 && !flame)
            {
                glow = new Material(Resources.Load<Shader>("Arsenal/Cinders"));
                flame = Emitter(glow, "Burning breaches");
            }
            nextPuff = elapsed = 0;
            enabled = true;
            if (stage != 3) return;
            landed = false;
            if (audioService) audioService.PlayImpact(AudioCue.Block, transform.position, this, .66f);
            if ((gate || tower) && surface && !chunk)
            {
                var form = new WatchtowerGeometry();
                form.Fragment(gate);
                chunk = WatchtowerView.Bake(form, "Falling masonry");
            }
            Burst(size.y * .48f);
        }

        private Vector3 AtFace(int side, float across, float height)
        {
            if (tower)
                return Quaternion.Euler(0, side * 60 + across * 32, 0) * Vector3.forward * 1.53f + Vector3.up * height;
            int sign = side % 2 == 0 ? 1 : -1;
            return gate ? new Vector3(sign * (size.x * .5f + .035f), height, size.z * across)
                        : new Vector3(size.x * across, height, sign * (size.z * .5f + .025f));
        }

        private void BuildCracks()
        {
            cracks = new GameObject("Splintered seams");
            cracks.transform.SetParent(transform, false);
            ink = new Material(Shader.Find("Sprites/Default"));
            int faces = tower ? 6 : 2;
            for (int face = 0; face < faces; face++)
            for (int branch = 0; branch < 2; branch++)
            {
                var line = new GameObject("Fracture").AddComponent<LineRenderer>();
                line.transform.SetParent(cracks.transform, false);
                line.useWorldSpace = false;
                line.sharedMaterial = ink;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.startColor = line.endColor = new Color(.055f, .033f, .027f, .96f);
                line.startWidth = (tower || gate ? .094f : .042f) * (branch == 0 ? 1 : .65f);
                line.endWidth = .006f;
                line.positionCount = branch == 0 ? 9 : 5;
                float top = tower ? 4.1f : size.y * .94f;
                float step = tower ? .39f : size.y * .092f;
                for (int j = 0; j < line.positionCount; j++)
                {
                    int n = branch == 0 ? j : j + 3;
                    float x = Mathf.Sin(2.4f*n + face) * .067f + (n - 4) * .018f;
                    if (branch != 0) x -= j * .075f;
                    line.SetPosition(j, AtFace(face, x, top - step * (n - branch * j * .48f)));
                }
            }
        }

        private ParticleSystem Emitter(Material material, string label)
        {
            var ps = new GameObject(label).AddComponent<ParticleSystem>();
            ps.transform.SetParent(transform, false);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.maxParticles = 84;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var tint = ps.colorOverLifetime;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.gray, 1) },
                new[] { new GradientAlphaKey(.85f, 0), new GradientAlphaKey(0, 1) });
            tint.enabled = true;
            tint.color = gradient;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        private static void Emit(ParticleSystem ps, Vector3 p, Vector3 velocity, Color tint, float radius, float life)
        {
            ps.Emit(new ParticleSystem.EmitParams { position = p, velocity = velocity, startColor = tint,
                startSize = radius, startLifetime = life, rotation = p.x * 310 }, 1);
        }

        private void Burn()
        {
            if (elapsed < nextPuff) return;
            nextPuff = elapsed + .065f;
            float scale = tower || gate ? 1 : .52f;
            for (int i = 0; i < (tower ? 3 : 2); i++)
            {
                Vector3 p = AtFace(tower ? i * 2 : i, Mathf.Sin(plume * 1.8f) * .09f, size.y * .78f);
                if (tower) p += p.normalized * .65f;
                p = transform.TransformPoint(p);
                var drift = new Vector3(.35f + .35f * Mathf.Cos(plume + i), 1.7f, .26f * Mathf.Sin(plume)) * scale;
                Emit(flame, p, drift, new Color(1, .31f, .035f), 1.25f * scale, .5f);
                Emit(flame, p, drift * 1.35f, new Color(1, .67f, .14f), .22f * scale, .75f);
                if (plume % 3 == 0) Emit(dust, p + Vector3.up * scale * .6f, drift, new Color(.18f,.155f,.14f,.6f), 1.7f * scale, 2.4f);
            }
            plume++;
        }

        private void Burst(float height)
        {
            float scale = tower || gate ? 1 : .52f;
            for (int i = 0; i < 28; i++)
            {
                Vector3 d = Quaternion.Euler(0, i * 137.5f, 0) * Vector3.forward;
                var p = transform.position + d * scale * .88f + Vector3.up * height;
                Emit(dust, p, (d * (1 + i % 4) + Vector3.up * (i % 5) * .55f) * scale,
                    new Color(.56f, .46f, .35f, .69f), scale * (1.7f + i % 3 * .55f), 1.45f);
            }
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            if (stage == 2) { Burn(); return; }
            if (!landed && elapsed > (tower ? .8f : .42f))
            {
                landed = true;
                Burst(.18f);
                if (audioService) audioService.PlayImpact(AudioCue.Hit, transform.position, this, .65f);
            }
            if (elapsed > 1.6f) { enabled = false; return; }
            if (!chunk || !surface) return;
            var draw = new RenderParams(surface) { worldBounds = new Bounds(transform.position, Vector3.one * 20),
                shadowCastingMode = ShadowCastingMode.Off };
            for (int i = 0; i < (gate ? 22 : 52); i++)
            {
                float t = Mathf.Max(0, elapsed - (i % 6) * .026f);
                float y = size.y * (.25f + .73f * (i % 13) / 12f) + (i % 4) * .55f * t - 7.6f * t * t;
                if (y <= .12f) continue;
                var d = Quaternion.Euler(0, i * 137.5f, 0) * Vector3.forward;
                var start = gate ? Vector3.forward * ((i % 11 - 5) * .58f) : d * 1.38f;
                var p = transform.position + transform.rotation * start + d * t * (.45f + i % 4 * .42f) + Vector3.up * y;
                var turn = Quaternion.Euler(i * 16 + 265*t, i * 31, 285*t);
                Graphics.RenderMesh(draw, chunk, 0, Matrix4x4.TRS(p, turn, Vector3.one * (.72f + i % 4 * .11f)));
            }
        }

        private void OnDestroy()
        {
            if (chunk) Destroy(chunk);
            if (ink) Destroy(ink);
            if (ash) Destroy(ash);
            if (glow) Destroy(glow);
        }
    }
}
