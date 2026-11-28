using UnityEngine;
using UnityEngine.Rendering;

namespace HeroesOfDragonland.Presentation.Vfx
{
    internal sealed class NeutralProjectileFlightVfx
    {
        private readonly LineRenderer trail;
        private readonly ParticleSystem motes;
        private readonly float tailOffset;
        private readonly float trailLength;

        public NeutralProjectileFlightVfx(Transform projectile, bool amethyst, Material material)
        {
            // Both projectile models use the tip as their origin and +Z as forward.
            tailOffset = amethyst ? .48f : .70f;
            trailLength = amethyst ? 1.25f : .85f;
            var tail = new GameObject(amethyst ? "Amethyst wake" : "Arrow slipstream");
            tail.transform.SetParent(projectile, false);
            tail.transform.localPosition = Vector3.back * tailOffset;

            trail = tail.AddComponent<LineRenderer>();
            trail.sharedMaterial = material;
            trail.useWorldSpace = false;
            trail.positionCount = 2;
            trail.SetPosition(0, Vector3.zero);
            trail.SetPosition(1, Vector3.zero);
            trail.startWidth = amethyst ? .105f : .035f;
            trail.endWidth = 0f;
            trail.startColor = amethyst ? new Color(.82f, .52f, 1f, .92f) : new Color(1f, .83f, .49f, .82f);
            trail.endColor = amethyst ? new Color(.36f, .12f, .85f, 0f) : new Color(.83f, .65f, .38f, 0f);
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;

            if (amethyst) motes = CreateMotes(tail.transform, material);
        }

        public void Present(float distanceFromLaunch, bool newShot)
        {
            // Straight, committed shots can reconstruct their visible trail from any network snapshot.
            float length = Mathf.Clamp(distanceFromLaunch - tailOffset, 0f, trailLength);
            trail.SetPosition(1, Vector3.back * length);
            if (newShot && motes != null)
            {
                motes.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                motes.Play(false);
                motes.Emit(3);
            }
        }

        private static ParticleSystem CreateMotes(Transform tail, Material material)
        {
            var sparks = new GameObject("Amethyst sparks");
            sparks.transform.SetParent(tail, false);
            var particles = sparks.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = 16;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.12f, .24f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.25f, .85f);
            main.startSize = new ParticleSystem.MinMaxCurve(.025f, .055f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(.65f, .30f, 1f), new Color(.98f, .84f, 1f));
            var emission = particles.emission;
            emission.rateOverTime = 32f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .075f;
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.5f;
            renderer.velocityScale = .04f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return particles;
        }
    }
}
