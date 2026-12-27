using HeroesOfDragonland.Items;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeroesOfDragonland.Presentation
{
    // Short, local-only cues. Combat state and damage never depend on their lifetime.
    internal static class RelicFeedback
    {
        private static Material light;
        internal static void Play(RelicPower effect, Vector3 start, Vector3 point)
        {
            Vfx.ImpactBursts.ElementsAt(point)?.Relic(effect, start, point);
        }

        internal static void Beacon(Vector3 point, Color tint, int tier)
        {
            if (Application.isBatchMode) return;
            float height = 1.65f + tier * .36f;
            Ray(point, point + Vector3.up * height, tint, .52f, 3.2f);
            Ray(point, point + Vector3.up * height, Color.Lerp(tint, Color.white, .34f), .078f, 3.2f);
        }

        private static void Ray(Vector3 from, Vector3 to, Color color, float width, float lifetime)
        {
            if (!light)
            {
                var shader = Resources.Load<Shader>("Arsenal/RelicLight");
                if (!shader) return;
                light = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            var go = new GameObject("Relic light") { hideFlags = HideFlags.DontSave };
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.sharedMaterial = light;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.startWidth = width;
            line.endWidth = width * .27f;
            line.startColor = color;
            line.endColor = new Color(color.r,color.g,color.b,0);
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            Object.Destroy(go, lifetime);
        }
    }
}
