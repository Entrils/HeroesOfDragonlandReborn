using UnityEngine;
using UnityEngine.AI;

namespace HeroesOfDragonland.Multiplayer
{
    // Computes intentions only. The normal player motor performs movement/collision.
    internal sealed class DeveloperBotNavigation
    {
        private static readonly float[] DetourAngles = { 55, -55, 90, -90, 125, -125, 165, -165 };
        private readonly NavMeshPath path = new NavMeshPath();
        private RaycastHit[] hits = new RaycastHit[12];
        private Vector3[] corners = new Vector3[12];
        private int cornerCount;
        private float refresh;
        private int corner;
        private Vector3 lastGoal;
        private Vector3 progressAnchor, detour;
        private float stalledFor, detourRemaining;
        private int recoveryAttempt;
        private bool hasPath;
        private int areaMask;
        public bool HasPath => hasPath;
        public void Stop()
        {
            hasPath = false;
            refresh = stalledFor = detourRemaining = 0;
            recoveryAttempt = 0;
        }

        public Vector3 Steer(NetworkTestPlayer player, Vector3 goal, float deltaTime)
        {
            Vector3 position = player.transform.position - Vector3.up;
            areaMask = FortressPassage.NavigationMask(player.Team);
            goal.y = position.y;
            // A new destination must not inherit a previous obstacle's timer or detour.
            if ((lastGoal - goal).sqrMagnitude > 9) Stop();
            if ((position - progressAnchor).sqrMagnitude >= .36f)
            {
                progressAnchor = position;
                stalledFor = 0;
            }
            stalledFor += deltaTime;
            refresh -= deltaTime;
            if (detourRemaining > 0)
            {
                detourRemaining -= deltaTime;
                var offset = Planar(detour - position);
                if (detourRemaining > 0 && offset.sqrMagnitude > .16f && CanStep(player, position, offset))
                    return offset.normalized;
                detourRemaining = 0;
                refresh = 0;
            }
            if (refresh <= 0)
            {
                refresh = 1.25f; lastGoal = goal; corner = 1;
                hasPath = NavMesh.SamplePosition(position, out var start, 2, areaMask)
                    && NavMesh.SamplePosition(goal, out var end, 3, areaMask)
                    && NavMesh.CalculatePath(start.position, end.position, areaMask, path)
                    && path.status == NavMeshPathStatus.PathComplete;
                cornerCount = 0;
                if (hasPath)
                    while ((cornerCount = path.GetCornersNonAlloc(corners)) == corners.Length)
                        System.Array.Resize(ref corners, corners.Length * 2);
            }
            while (corner < cornerCount - 1 && Planar(corners[corner] - position).sqrMagnitude < .36f
                && CanStep(player, position, Planar(corners[corner + 1] - position))) corner++;
            var desired = Planar((cornerCount > 1 ? corners[corner] : goal) - position);
            if (stalledFor >= 1.5f)
            {
                stalledFor = 0;
                progressAnchor = position;
                var heading = desired.sqrMagnitude > .04f ? desired : Planar(goal - position);
                if (TryDetour(player, position, heading)) return Planar(detour - position).normalized;
                // A dodge or pull can leave the actor just outside the walkable surface.
                // Walk back to its edge using the same motor and collision checks.
                if (NavMesh.SamplePosition(position, out var nearest, 2, areaMask))
                {
                    var recovery = Planar(nearest.position - position);
                    if (recovery.sqrMagnitude > .01f && Clear(player, recovery))
                        return recovery.normalized;
                }
            }
            return hasPath && CanStep(player, position, desired) ? desired.normalized : Vector3.zero;
        }

        private bool TryDetour(NetworkTestPlayer player, Vector3 position, Vector3 heading)
        {
            if (heading.sqrMagnitude < .001f) return false;
            // Paired lanes use identical timing. Alternate handedness on repeated attempts.
            // If both flanks lead back to the same corner, start the next pair
            // farther around the obstacle instead of alternating those two routes forever.
            int first = recoveryAttempt / 2 % (DetourAngles.Length / 2) * 2;
            float sign = (player.SpawnLane + recoveryAttempt++) % 2 == 0 ? 1 : -1;
            for (int i = 0; i < DetourAngles.Length; i++)
            {
                float angle = DetourAngles[(first + i) % DetourAngles.Length];
                var direction = Quaternion.Euler(0, angle * sign, 0) * heading.normalized;
                if (!CanStep(player, position, direction)
                    || !NavMesh.SamplePosition(position + direction * 1.8f, out var anchor, .5f, areaMask)
                    || Planar(anchor.position - position).sqrMagnitude < 1
                    || NavMesh.Raycast(position, anchor.position, out _, areaMask)
                    || !Clear(player, Planar(anchor.position - position), 1.2f)) continue;
                detour = anchor.position;
                detourRemaining = 1.25f;
                return true;
            }
            // Near a crowd or a wall the full detour can be blocked on both sides.
            // Take a short step into free space before recalculating the route.
            for (int i = 0; i < DetourAngles.Length; i++)
            {
                float angle = DetourAngles[(first + i) % DetourAngles.Length];
                var direction = Quaternion.Euler(0, angle * sign, 0) * heading.normalized;
                if (!CanStep(player, position, direction) || !Clear(player, direction, .55f)
                    || !NavMesh.SamplePosition(position + direction * .7f, out var step, .25f, areaMask)
                    || NavMesh.Raycast(position, step.position, out _, areaMask)) continue;
                detour = step.position;
                detourRemaining = .6f;
                return true;
            }
            return false;
        }

        private bool CanStep(NetworkTestPlayer player, Vector3 feet, Vector3 direction)
        {
            if (direction.sqrMagnitude < .0001f) return false;
            var offset = direction.normalized * .25f;
            var root = player.transform.position;
            var spawn = player.Runner.GetComponentInParent<TeamSpawnService>();
            return (spawn == null || spawn.ConstrainPlayerMovement(player.Team, root, root + offset) != root)
                && NavMesh.SamplePosition(feet + offset, out var probe, .45f, areaMask)
                && Planar(probe.position - feet).sqrMagnitude > .01f
                && !NavMesh.Raycast(feet, probe.position, out _, areaMask)
                && Clear(player, direction);
        }
        private bool Clear(NetworkTestPlayer player, Vector3 direction, float distance = .2f)
        {
            var root = player.transform;
            int count;
            while ((count = Physics.CapsuleCastNonAlloc(root.position + Vector3.up * .5f, root.position - Vector3.up * .5f,
                .48f, direction.normalized, hits, distance, ~0, QueryTriggerInteraction.Ignore)) == hits.Length)
                System.Array.Resize(ref hits, hits.Length * 2);
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.transform != root && !hit.transform.IsChildOf(root) && hit.normal.y < .7f
                    && !NetworkTestPlayer.OverlapsSpawnedChest(hit, root.position)
                    && !(hit.collider.TryGetComponent<FortressPassage>(out var passage) && passage.Admits(player.Team))) return false;
            }
            return true;
        }
        private static Vector3 Planar(Vector3 value) { value.y = 0; return value; }
    }
}
