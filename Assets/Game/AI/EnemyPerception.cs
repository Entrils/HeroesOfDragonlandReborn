using UnityEngine;

namespace HeroesOfDragonland.AI
{
    [DisallowMultipleComponent]
    public sealed class EnemyPerception : MonoBehaviour
    {
        internal bool Blinded { get; set; }
        public bool CanTarget(EnemyThreatTarget target)
        {
            if (!EnemyAuthority.CanSimulate(this) || target == null || !target.IsAlive || target.transform == transform
                || target.transform.IsChildOf(transform)) return false;
            if (HeroesOfDragonland.Teams.TeamIdentity.AreAllies(
                HeroesOfDragonland.Teams.TeamIdentity.Find(gameObject),
                HeroesOfDragonland.Teams.TeamIdentity.Find(target.gameObject))) return false;
            foreach (var policy in GetComponents<IEnemyTargetPolicy>())
                if (!policy.AllowsTarget(target)) return false;
            return true;
        }

        public bool CanSee(EnemyThreatTarget target)
        {
            if (!CanTarget(target)) return false;
            return HasSightFrom(transform.position, target);
        }

        internal bool HasSightFrom(Vector3 position, EnemyThreatTarget target)
        {
            if (Blinded || Multiplayer.NetworkDeployable.BlocksSight(transform, target.AimPosition)) return false;
            Vector3 origin = position + Vector3.up;
            Vector3 ray = target.AimPosition - origin;
            foreach (var hit in Physics.RaycastAll(origin, ray.normalized, ray.magnitude,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform == transform || hit.transform.IsChildOf(transform)
                    || hit.transform == target.transform || hit.transform.IsChildOf(target.transform)) continue;
                return false;
            }
            return true;
        }

        public EnemyThreatTarget FindTarget(float radius, Vector3 home, float leash)
        {
            if (!EnemyAuthority.CanSimulate(this)) return null;
            EnemyThreatTarget best = null;
            float distance = radius * radius;
            foreach (var collider in Physics.OverlapSphere(transform.position, radius,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var target = collider.GetComponentInParent<EnemyThreatTarget>();
                if (target == null || target.transform == transform
                    || (target.NavigationPosition - home).sqrMagnitude > leash * leash) continue;
                float candidateDistance = (target.NavigationPosition - transform.position).sqrMagnitude;
                if (candidateDistance > distance || !CanSee(target)) continue;
                best = target;
                distance = candidateDistance;
            }
            return best;
        }
    }
}
