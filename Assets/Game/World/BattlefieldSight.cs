using System.Collections.Generic;
using Fusion;
using HeroesOfDragonland.Teams;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HeroesOfDragonland.Multiplayer
{
    // Bushes only affect detection. Projectiles and manually aimed attacks still collide normally.
    internal sealed class BattlefieldSight
    {
        private static readonly Dictionary<Scene, BattlefieldSight> active = new();
        private readonly List<Vector3> brush = new();
        private readonly List<NetworkTestPlayer> heroes = new(6);
        private readonly Scene scene;
        private readonly GameObject foliage;
        private float nextPulse;

        internal BattlefieldSight(Scene battlefield)
        {
            scene = battlefield;
            active[scene] = this;
            GameObject template = null;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var group in root.GetComponentsInChildren<LODGroup>())
            {
                if (!group.name.StartsWith("SM_AF_Bush", System.StringComparison.Ordinal)) continue;
                brush.Add(group.transform.position);
                if (group.name.StartsWith("SM_AF_Bush02", System.StringComparison.Ordinal)) template = group.gameObject;
            }
            if (!template) return;
            foliage = new GameObject("Ambush thickets");
            SceneManager.MoveGameObjectToScene(foliage, scene);
            // Mirror six dense thickets on the mid approaches, outside the Warden's arena.
            for (int side = -1; side <= 1; side += 2)
            for (int row = -1; row <= 1; row++)
            {
                var point = row == 0 ? new Vector3(side * 13, .03f, 0)
                    : side == row ? new Vector3(side * 9.5f, .03f, row * 14)
                    : new Vector3(side * 15, .03f, row * 18.5f);
                brush.Add(point);
                for (int i = 0; i < 3; i++)
                {
                    var turn = Quaternion.Euler(0, side * 31 + i * 120, 0);
                    var plant = Object.Instantiate(template, point + turn * Vector3.forward * .65f, turn, foliage.transform);
                    plant.name = "Ambush leaves";
                    plant.transform.localScale = new Vector3(1.75f, 2.25f, 1.75f);
                    foreach (var collider in plant.GetComponentsInChildren<Collider>()) collider.enabled = false;
                }
            }
        }

        internal void Dispose()
        {
            if (active.TryGetValue(scene, out var current) && current == this) active.Remove(scene);
            if (foliage) Object.Destroy(foliage);
        }

        private static bool Within(Vector3 a, Vector3 b, float radius)
            => BattlefieldRules.Inside(a.x - b.x, a.z - b.z, radius);

        internal static bool InBrush(Scene scene, Vector3 point)
        {
            if (active.TryGetValue(scene, out var sight))
                foreach (var center in sight.brush)
                    if (Within(point, center, BattlefieldRules.BrushRadius)) return true;
            return false;
        }

        internal static bool Hidden(Transform viewer, Vector3 target)
        {
            if (!active.TryGetValue(viewer.gameObject.scene, out var sight)) return false;
            var origin = viewer.position;
            foreach (var center in sight.brush)
            {
                if (!Within(target, center, BattlefieldRules.BrushRadius)) continue;
                return BattlefieldRules.Concealed(origin.x-target.x, origin.z-target.z,
                    Within(origin, center, BattlefieldRules.BrushRadius), NetworkDeployable.Watches(viewer, target));
            }
            return false;
        }

        internal void Tick(NetworkMatch match, MultiplayerBootstrap bootstrap)
        {
            if (!match.CanPlay || !match.Runner.IsForward || match.PlayingSeconds < nextPulse) return;
            nextPulse = match.PlayingSeconds + BattlefieldRules.Pulse;
            heroes.Clear();
            foreach (var actor in bootstrap.Avatars)
                if (NetworkParticipant.IsAdmitted(actor) && actor.Runner == match.Runner &&
                    actor.TryGetComponent<NetworkTestPlayer>(out var player) &&
                    actor.TryGetComponent<NetworkCharacterStats>(out var stats) && !stats.Dead) heroes.Add(player);

            foreach (var target in heroes)
            {
                var team = target.Team == TeamId.TeamA ? TeamId.TeamB : TeamId.TeamA;
                if (!WatchtowerRules.Enemy(team, target.Team)) continue;
                var tower = match.TowerFor(team);
                bool seen = tower && tower.IsAlive && Sees(tower.transform, target.transform, BattlefieldRules.TowerSight, WatchtowerRules.SillHeight);
                if (!seen)
                    foreach (var observer in heroes)
                        if (observer.Team == team && Sees(observer.transform, target.transform, BattlefieldRules.PlayerSight, .45f))
                        { seen = true; break; }
                if (!seen && !NetworkDeployable.Watches(match.Runner, team, target.transform.position)) continue;
                foreach (var ally in heroes)
                    if (ally.Team == team && ally.Object.InputAuthority != PlayerRef.None)
                        ally.GetComponent<NetworkInventory>()?.Reveal(target.Object);
            }
        }

        internal void Reset() => nextPulse = 0;

        private bool Sees(Transform observer, Transform target, float radius, float height)
        {
            if (!Within(observer.position, target.position, radius) ||
                NetworkDeployable.BlocksSight(observer, target.position)) return false;
            return !scene.GetPhysicsScene().LinecastToActor(observer.position + Vector3.up * height,
                target.position + Vector3.up * .15f, observer, ignorePlayers: true);
        }
    }
}
