using System.Collections.Generic;
using HeroesOfDragonland.Multiplayer;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace HeroesOfDragonland.Combat
{
    internal sealed class WeaponArtArea
    {
        private readonly Collider[] overlaps = new Collider[96];
        private readonly RaycastHit[] rays = new RaycastHit[48];

        // Aim is only a direction. The authoritative scene supplies range, blockers and ground.
        internal Vector3 Aim(Transform owner, Vector3 origin, Vector3 aim, float range)
        {
            var scene = owner.gameObject.scene.GetPhysicsScene();
            int count = scene.Raycast(origin, aim, rays, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float distance = range;
            for (int i = 0; i < count; i++)
                if (!rays[i].transform.IsChildOf(owner)) distance = Mathf.Min(distance, rays[i].distance);
            Vector3 point = origin + aim * Mathf.Max(0, distance - .1f);
            point.y = Mathf.Min(point.y, origin.y + 2);
            count = scene.Raycast(point + Vector3.up, Vector3.down, rays, 10, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float ground = 10;
            for (int i = 0; i < count; i++)
                if (!rays[i].collider.GetComponentInParent<DamageReceiver>() && rays[i].distance < ground)
                    ground = rays[i].distance;
            point.y = ground < 10 ? point.y + 1.9f - ground : origin.y - .45f;
            return point;
        }

        private bool Clear(PhysicsScene scene, Vector3 origin, Vector3 end)
        {
            Vector3 delta = end - origin;
            if (delta.sqrMagnitude < .0001f) return true;
            int n = scene.Raycast(origin, delta.normalized, rays, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (n == rays.Length) return false;
            for (int i = 0; i < n; i++)
            {
                var actor = rays[i].collider.GetComponentInParent<DamageReceiver>();
                if (!actor || actor.TryGetComponent<NetworkFortressGate>(out _)) return false;
            }
            return true;
        }

        internal void Resolve(WeaponArts cast, int wave, HashSet<DamageReceiver> hit)
        {
            var scene = cast.gameObject.scene.GetPhysicsScene();
            var rules = cast.Rules;
            bool line = rules.Art == WeaponArt.Impale;
            var center = rules.Ranged || line ? cast.Center : cast.ImpactOrigin;
            float radius = rules.Radius;
            if (line) radius += Mathf.Max(0, Vector3.Dot(cast.ImpactOrigin - center, cast.Facing));
            if (rules.Art == WeaponArt.Earthsplitter) radius *= (float)wave / rules.Pulses;
            int count = scene.OverlapSphere(center, radius + .6f, overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count && cast.Busy; i++)
            {
                var body = overlaps[i];
                if (!body) continue;
                var victim = body.GetComponentInParent<DamageReceiver>();
                if (!victim || victim.gameObject == cast.gameObject || !victim.IsAlive || hit.Contains(victim)) continue;
                Vector3 point = body.bounds.center;
                Vector3 delta = point - center;
                if (Mathf.Abs(delta.y) > 2.2f) continue;
                delta.y = 0;
                float forward = Vector3.Dot(delta, cast.Facing);
                if (delta.sqrMagnitude > radius * radius) continue;
                if (line)
                {
                    if (forward < 0 || (delta - forward * cast.Facing).sqrMagnitude > .92f) continue;
                }
                else if (!rules.Ranged && rules.Art != WeaponArt.Whirlwind &&
                    forward < delta.magnitude * (rules.Art == WeaponArt.BladeDance ? .12f : .52f)) continue;
                if (!Clear(scene, center, point)) continue;
                hit.Add(victim);
                cast.Strike(victim, point);
            }
            System.Array.Clear(overlaps, 0, count);
        }

        internal static void Pull(DamageReceiver victim, Vector3 center, float distance)
        {
            Vector3 offset = center - victim.transform.position;
            offset.y = 0;
            offset = Vector3.ClampMagnitude(offset, distance);
            if (victim.TryGetComponent<NetworkTestPlayer>(out var player)) player.RequestPull(offset);
            else if (victim.TryGetComponent<NavMeshAgent>(out var agent) && agent.isActiveAndEnabled && agent.isOnNavMesh)
                agent.Move(offset);
        }
    }
}
