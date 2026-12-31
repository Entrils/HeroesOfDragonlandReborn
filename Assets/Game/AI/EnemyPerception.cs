using UnityEngine;

namespace HeroesOfDragonland.AI
{
    [DisallowMultipleComponent]
    public sealed class EnemyPerception : MonoBehaviour
    {
        private readonly System.Collections.Generic.List<IEnemyTargetPolicy> policies = new(2);
        private RaycastHit[] hits = new RaycastHit[8];
        private Collider[] nearby = new Collider[16];

        internal bool Blinded { get; set; }
        public bool CanTarget(EnemyThreatTarget target)
        {
            if (!EnemyAuthority.CanSimulate(this) || target == null || !target.IsAlive || target.transform == transform
                || target.transform.IsChildOf(transform)) return false;
            if (HeroesOfDragonland.Teams.TeamIdentity.AreAllies(
                HeroesOfDragonland.Teams.TeamIdentity.Find(gameObject),
                HeroesOfDragonland.Teams.TeamIdentity.Find(target.gameObject))) return false;
            GetComponents(policies);
            foreach (var policy in policies)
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
            if (target.TryGetComponent<InventorySystem.LocalConsumables>(out var local)
                && local.Tactics.Obscured(position, target.AimPosition)) return false;
            Vector3 origin = position + Vector3.up;
            Vector3 ray = target.AimPosition - origin;
            int count;
            while ((count = Physics.RaycastNonAlloc(origin, ray.normalized, hits, ray.magnitude,
                       Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == hits.Length)
                System.Array.Resize(ref hits, hits.Length * 2);
            for (int i = 0; i < count; ++i)
            {
                var hit = hits[i];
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
            // A full buffer can be truncated. Retry so dense fights never hide valid targets.
            int count;
            while ((count = Physics.OverlapSphereNonAlloc(transform.position, radius, nearby,
                       Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == nearby.Length)
                System.Array.Resize(ref nearby, nearby.Length * 2);
            for (int i = 0; i < count; ++i)
            {
                var collider = nearby[i];
                nearby[i] = null;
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
