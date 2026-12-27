using UnityEngine;
using UnityEngine.AI;

namespace HeroesOfDragonland.AI
{
    [DisallowMultipleComponent, RequireComponent(typeof(NavMeshAgent))]
    public sealed class EnemyNavigation : MonoBehaviour
    {
        private NavMeshAgent agent;
        private float speedScale = 1;
        internal void SetSpeedScale(float value)
        {
            if (value <= 0) return;
            if (IsReady) Agent.speed *= value / speedScale;
            speedScale = value;
        }
        private NavMeshPath path;
        private Vector3[] corners;
        private NavMeshAgent Agent => agent != null ? agent : agent = GetComponent<NavMeshAgent>();
        public bool IsReady => Agent.enabled && Agent.isOnNavMesh;
        public bool HasArrived => IsReady && !Agent.pathPending && (!Agent.hasPath || Agent.remainingDistance <= Agent.stoppingDistance + 0.1f);
        public bool MoveTo(Vector3 destination, float speed, float stoppingDistance)
            => MoveTo(destination, speed, stoppingDistance, default, float.PositiveInfinity);

        internal bool MoveTo(Vector3 destination, float speed, float stoppingDistance, Vector3 home, float leash)
        {
            if (!EnemyAuthority.CanSimulate(this)) return false;
            if (path == null) path = new NavMeshPath();
            if (!IsReady || !NavMesh.SamplePosition(destination, out var hit, 1.5f, Agent.areaMask)
                || (hit.position - home).sqrMagnitude > leash * leash
                || !Agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) return false;
            if (!float.IsInfinity(leash))
            {
                corners ??= new Vector3[16];
                int count = path.GetCornersNonAlloc(corners);
                if (count == corners.Length) return false;
                for (int i = 0; i < count; i++)
                    if ((corners[i] - home).sqrMagnitude > leash * leash) return false;
            }
            Agent.speed = speed * speedScale;
            Agent.stoppingDistance = stoppingDistance;
            Agent.isStopped = false;
            return Agent.SetPath(path);
        }
        internal bool StraightPath(Vector3 destination) => IsReady && !Agent.Raycast(destination, out _);
        public void Stop()
        {
            if (!IsReady) return;
            Agent.ResetPath();
            // ResetPath clears the stop flag in the current Unity runtime.
            Agent.isStopped = true;
        }
        public void Face(Vector3 point, float deltaTime)
        {
            if (!EnemyAuthority.CanSimulate(this)) return;
            Vector3 direction = point - transform.position;
            direction.y = 0;
            if (direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 540 * deltaTime);
        }
        public void Die() { Stop(); Agent.enabled = false; }
        private void OnDisable() => Stop();
    }
}
