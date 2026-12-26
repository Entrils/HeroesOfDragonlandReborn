using HeroesOfDragonland.Items;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeroesOfDragonland.Presentation
{
    // Short, local-only cues. Combat state and damage never depend on their lifetime.
    internal static class RelicFeedback
    {
        private static Material light, embers;
        internal static void Play(RelicPower effect, Vector3 start, Vector3 point)
        {
            if (Application.isBatchMode) return;
            Color color = effect switch
            {
                RelicPower.Fire => new Color(1,.28f,.035f),
                RelicPower.Rend => new Color(1,.04f,.09f),
                RelicPower.Frost => new Color(.2f,.81f,1),
                RelicPower.Drain => new Color(.48f,1,.37f),
                RelicPower.Mirror => new Color(1,.62f,.22f),
                _ => new Color(.49f,.65f,1)
            };
            if ((point - start).sqrMagnitude > .001f)
                Ray(start, point, color, .079f, .22f, true);
            if (!embers)
            {
                var shader = Resources.Load<Shader>("Arsenal/Cinders");
                if (!shader) return;
                embers = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            var go = new GameObject("Relic sparks") { hideFlags = HideFlags.DontSave };
            go.transform.position = point;
            var sparks = go.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = .4f;
            main.startColor = color;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.17f, .4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(.06f, .19f);
            var shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .1f;
            var emission = sparks.emission;
            emission.rateOverTime = 0;
            var size = sparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0));
            sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial = embers;
            sparks.Play();
            sparks.Emit(18);
            Object.Destroy(go, .85f);
        }

        internal static void Beacon(Vector3 point, Color tint, int tier)
        {
            if (Application.isBatchMode) return;
            float height = 1.65f + tier * .36f;
            Ray(point, point + Vector3.up * height, tint, .52f, 3.2f, false);
            Ray(point, point + Vector3.up * height, Color.Lerp(tint, Color.white, .34f), .078f, 3.2f, false);
        }

        private static void Ray(Vector3 from, Vector3 to, Color color, float width, float lifetime, bool fork)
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
            line.endWidth = fork ? width * .7f : width * .27f;
            line.startColor = color;
            line.endColor = fork ? color : new Color(color.r,color.g,color.b,0);
            line.positionCount = fork ? 11 : 2;
            for (int i = 0; i < line.positionCount; i++)
            {
                float t = i / (line.positionCount - 1f);
                var jitter = fork ? Mathf.Sin(t * Mathf.PI) * new Vector3(Mathf.Sin(i * 43), Mathf.Cos(i * 22), Mathf.Sin(i * 14)) * .13f : Vector3.zero;
                line.SetPosition(i, Vector3.Lerp(from,to,t) + jitter);
            }
            Object.Destroy(go, lifetime);
        }
    }
}
