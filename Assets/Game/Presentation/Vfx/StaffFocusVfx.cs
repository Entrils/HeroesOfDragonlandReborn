using HeroesOfDragonland.Abilities;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeroesOfDragonland.Presentation
{
    [DisallowMultipleComponent]
    public sealed class StaffFocusVfx : MonoBehaviour
    {
        private const float FlashDuration = .16f;
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private AbilityCaster caster;
        private Transform weapon, hand;
        private MeshRenderer[] surfaces;
        private MaterialPropertyBlock properties;
        private ParticleSystem motes;
        private Color emissionTint;
        private bool syncCast;
        private float chargeStart, chargeDuration, flashUntil;

        internal static void Attach(GameObject staff, Transform hand, AbilityCaster caster, Material material)
        {
            var surface = staff.GetComponentInChildren<MeshRenderer>();
            if (surface == null || surface.sharedMaterial == null || !surface.sharedMaterial.HasProperty(EmissionColor)) return;
            foreach (var socket in staff.GetComponentsInChildren<Transform>(true))
            {
                if (socket.name != "Socket_Focus") continue;
                var root = new GameObject("Staff crystal focus");
                root.SetActive(false);
                root.transform.SetParent(staff.transform, false);
                root.transform.localPosition = staff.transform.InverseTransformPoint(socket.position);
                var effect = root.AddComponent<StaffFocusVfx>();
                effect.weapon = staff.transform;
                effect.hand = hand;
                effect.caster = caster;
                effect.surfaces = System.Array.FindAll(staff.GetComponentsInChildren<MeshRenderer>(),
                    mesh => mesh.sharedMaterial == surface.sharedMaterial);
                effect.properties = new MaterialPropertyBlock();
                effect.emissionTint = surface.sharedMaterial.GetColor(EmissionColor);
                effect.motes = root.AddComponent<ParticleSystem>();
                effect.ConfigureMotes(material);
                root.SetActive(true);
                return;
            }
        }

        private void ConfigureMotes(Material material)
        {
            var main = motes.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 12;
            main.startLifetime = .25f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(.015f, .036f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(.29f, .82f, .92f), new Color(.77f, 1f, 1f));
            var shape = motes.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .25f;
            shape.radiusThickness = 0f;
            var velocity = motes.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.radial = -1f;
            var emission = motes.emission;
            emission.rateOverTime = 22f;
            var renderer = motes.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void OnEnable()
        {
            syncCast = true;
            if (caster != null) caster.Presentation += OnAbility;
        }

        private void OnDisable()
        {
            if (caster != null) caster.Presentation -= OnAbility;
            StopCharge();
            flashUntil = 0f;
        }

        private void OnAbility(AbilityDefinition ability, AbilityCue cue, Vector3 position, Vector3 direction, uint projectileId)
        {
            if (weapon.parent != hand) return;
            switch (cue)
            {
                case AbilityCue.CastStarted:
                    BeginCharge(ability.CastTime);
                    break;
                case AbilityCue.Released:
                    StopCharge();
                    syncCast = false;
                    flashUntil = Time.time + FlashDuration;
                    break;
                case AbilityCue.Interrupted:
                    StopCharge();
                    syncCast = false;
                    flashUntil = 0f;
                    break;
            }
        }

        private void BeginCharge(float duration)
        {
            StopCharge();
            syncCast = false;
            flashUntil = 0f;
            chargeStart = Time.time;
            chargeDuration = duration;
            if (duration <= 0f) return;
            motes.Play(false);
            motes.Emit(3);
        }

        private void StopCharge()
        {
            if (chargeDuration > 0f) motes.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            chargeDuration = 0f;
        }

        private void LateUpdate()
        {
            if (weapon.parent != hand)
            {
                StopCharge();
                flashUntil = 0f;
                syncCast = true;
            }
            else if (syncCast && caster != null && caster.CastRemaining > 0f)
                BeginCharge(caster.CastRemaining);

            float now = Time.time;
            float intensity = 1.45f + .22f * Mathf.Sin(now * 2.8f);
            if (chargeDuration > 0f)
            {
                float progress = (now - chargeStart) / chargeDuration;
                if (progress >= 1f) StopCharge();
                else intensity = Mathf.Lerp(2f, 4.5f, progress);
            }
            intensity += 6f * Mathf.Clamp01((flashUntil - now) / FlashDuration);
            // Weapon skins also use the property block on this material slot.
            foreach (var surface in surfaces)
            {
                if (!surface) continue;
                surface.GetPropertyBlock(properties, 0);
                properties.SetColor(EmissionColor, emissionTint * intensity);
                surface.SetPropertyBlock(properties, 0);
            }
        }
    }
}
