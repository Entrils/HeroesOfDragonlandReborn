using UnityEngine;
using UnityEngine.Rendering;

namespace HeroesOfDragonland.Presentation
{
    internal static class WeaponSwingEmbers
    {
        internal static ParticleSystem Create(Transform weapon, Material material)
        {
            Transform grip = null, tip = null;
            foreach (var socket in weapon.GetComponentsInChildren<Transform>(true))
            {
                if (socket.name == "Socket_Grip") grip = socket;
                if (socket.name == "Socket_Tip") tip = socket;
            }
            if (grip == null || tip == null) return null;
            var origin = weapon.InverseTransformPoint(grip.position);
            var blade = weapon.InverseTransformPoint(tip.position) - origin;
            if (blade.sqrMagnitude < .0001f) return null;

            var emitter = new GameObject("Swing embers");
            emitter.transform.SetParent(weapon, false);
            emitter.transform.localPosition = origin + blade * .66f;
            emitter.transform.localRotation = Quaternion.FromToRotation(Vector3.forward, blade.normalized);
            var particles = emitter.AddComponent<ParticleSystem>();
            particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = .4f;
            main.maxParticles = 16;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.18f, .38f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.45f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(.018f, .036f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .25f, .045f), new Color(1f, .78f, .3f));
            main.gravityModifier = .22f;

            var emission = particles.emission;
            emission.enabled = false; // The swing cue emits each burst explicitly.
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(.018f, .018f, blade.magnitude * .52f);
            shape.randomDirectionAmount = .8f;
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.6f;
            renderer.velocityScale = .05f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return particles;
        }
    }
}
