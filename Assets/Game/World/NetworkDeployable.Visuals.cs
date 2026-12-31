using Fusion;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Teams;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    // All variants share the registered mine's meshes. Only the server resolves effects.
    public sealed partial class NetworkDeployable
    {
        private DeployableVisual visual;
        private void PrepareVisuals() => visual = new DeployableVisual(transform, Definition, Team, teamMarker);
        public override void Render() => visual?.Draw(Origin, WorldPosition, ArmTimer.RemainingTime(Runner) ?? 0);
    }

    internal sealed class DeployableVisual
    {
        private readonly Transform transform;
        private readonly DeployableDefinition Definition;
        private TacticalKind Kind => Definition.Kind;
        private Renderer core, field;
        private Material zone;
        private Mesh cube;
        private MaterialPropertyBlock trim;
        private Color tint;
        private static readonly int BaseTint = Shader.PropertyToID("_BaseColor");

        internal void Dispose() { if (zone) Object.Destroy(zone); }

        internal DeployableVisual(Transform root, DeployableDefinition definition, TeamId Team, Renderer teamMarker)
        {
            transform = root;
            Definition = definition;
            core = transform.Find("Core").GetComponent<Renderer>();
            field = transform.Find("Casing").GetComponent<Renderer>();
            cube = core.GetComponent<MeshFilter>().sharedMesh;
            trim = new MaterialPropertyBlock();
            tint = Kind switch
            {
                TacticalKind.FireBomb => new Color(1, .23f, .035f),
                TacticalKind.FrostBomb => new Color(.22f, .78f, 1),
                TacticalKind.FlashBomb => new Color(1, .88f, .52f),
                TacticalKind.SmokeBomb => new Color(.22f, .25f, .29f),
                TacticalKind.HealingTotem => new Color(.16f, 1, .52f),
                TacticalKind.ScoutTotem => new Color(.38f, .85f, 1),
                TacticalKind.WarBanner => Team == TeamId.TeamA ? new Color(.1f, .4f, 1) : new Color(.95f, .12f, .08f),
                _ => new Color(.37f, .18f, .065f)
            };
            trim.SetColor(BaseTint, tint);
            core.SetPropertyBlock(trim);
            if (Kind == TacticalKind.Barricade)
            {
                field.enabled = core.enabled = false;
                teamMarker.transform.localPosition = Vector3.up * 1.65f;
                return;
            }
            var shader = Resources.Load<Shader>("Dragonland/TacticalZone");
            if (shader)
            {
                zone = new Material(shader);
                zone.SetColor("_Tint", tint);
                zone.SetFloat("_Smoke", Kind == TacticalKind.SmokeBomb ? 1 : 0);
                field.sharedMaterial = zone;
            }
            float radius = Definition.EffectRadius;
            float height = Kind == TacticalKind.SmokeBomb ? 1.6f : .03f;
            field.transform.localScale = new Vector3(radius * 2, height, radius * 2);
            field.transform.localPosition = Vector3.up * (height + .045f);
            field.enabled = !TacticalRules.Thrown(Kind);
            if (!TacticalRules.Thrown(Kind))
            {
                core.transform.localPosition = Vector3.up * 1.62f;
                core.transform.localScale = Vector3.one * .38f;
                teamMarker.transform.localPosition = Vector3.up * 1.27f;
                teamMarker.transform.localScale = new Vector3(.54f, .07f, .54f);
            }
        }

        internal void Draw(Vector3 Origin, Vector3 WorldPosition, float remaining)
        {
            if (!core || Kind == TacticalKind.Trap) return;
            if (TacticalRules.Thrown(Kind))
            {
                float t = Mathf.Clamp01(1 - remaining / Mathf.Max(.001f, Definition.ArmingSeconds));
                field.enabled = t >= 1;
                core.enabled = t < 1;
                if (core.enabled)
                {
                    core.transform.position = Vector3.Lerp(Origin + Vector3.up * .7f, WorldPosition, t)
                        + Vector3.up * (5 * t * (1 - t));
                    core.transform.rotation = Quaternion.Euler(540 * t, 300 * t, 40);
                }
                return;
            }
            Color brass = new(.89f, .61f, .23f);
            Color wood = new(.23f, .12f, .055f);
            if (Kind == TacticalKind.Barricade)
            {
                for (int i = -4; i <= 4; i++)
                    Beam(new Vector3(i * .29f, .81f, 0), new Vector3(.28f, 1.58f + .07f * (i & 1), .26f), tint);
                for (int i = 0; i < 2; i++)
                    Beam(Vector3.up * (.35f + .91f * i), new Vector3(2.62f, .14f, .34f), wood);
                return;
            }
            Beam(Vector3.up * .74f, new Vector3(.14f, 1.5f, .14f), wood);
            if (Kind == TacticalKind.WarBanner)
            {
                Beam(new Vector3(.48f, 1.55f, 0), new Vector3(1.2f, .08f, .08f), brass);
                Beam(new Vector3(.57f, 1.06f, 0), new Vector3(.9f, .94f, .05f), tint);
                Beam(new Vector3(.57f, 1.06f, 0), new Vector3(.13f, .94f, .06f), brass);
            }
            else
            {
                core.transform.localRotation = Quaternion.Euler(35, Time.time * 65, 45);
                Beam(Vector3.up * 1.64f, new Vector3(.84f, .1f, .1f), brass);
                if (Kind == TacticalKind.HealingTotem)
                    Beam(Vector3.up * 1.64f, new Vector3(.1f, .88f, .1f), tint);
            }
        }

        private void Beam(Vector3 center, Vector3 size, Color color)
        {
            trim.SetColor(BaseTint, color);
            var draw = new RenderParams(core.sharedMaterial) { matProps = trim, layer = transform.gameObject.layer };
            Graphics.RenderMesh(draw, cube, 0, Matrix4x4.TRS(transform.TransformPoint(center), transform.rotation, size));
        }
    }
}
