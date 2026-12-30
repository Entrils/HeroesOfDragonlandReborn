using Fusion;
using HeroesOfDragonland.Audio;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Presentation.Vfx;
using HeroesOfDragonland.Stats;
using HeroesOfDragonland.Teams;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using static HeroesOfDragonland.Multiplayer.WatchtowerRules;

namespace HeroesOfDragonland.Multiplayer
{
    // One fixed emplacement per team. NetworkMatch owns the replicated state.
    [DisallowMultipleComponent]
    internal sealed class Watchtower : MonoBehaviour, IDamageable
    {
        private NetworkMatch match;
        private GameAudioService sound;
        private CapsuleCollider solid;
        private NavMeshObstacle obstacle;
        private WatchtowerView view;
        private StructureDamageView wear;
        private float nextScan, distanceLeft;
        private Vector3 arrow, direction;
        private NetworkTestPlayer resolving;
        private int damage = -1;
        private int landingTick, reservedSlots;
        private readonly Collider[] occupied = new Collider[1];
        internal TeamId Team { get; private set; }
        internal NetworkRunner OwnerRunner => match.Runner;
        internal int Health => Durability - damage;
        public bool IsAlive => damage >= 0 && damage < Durability;

        internal void Bind(NetworkMatch owner, TeamId team, Material material, GameAudioService audio)
        {
            match = owner;
            sound = audio;
            wear = StructureDamageView.Attach(this, audio, material, new Vector3(3, 6.8f, 3));
            Team = team;
            gameObject.AddComponent<TeamIdentity>().TryConfigure(team, CombatantKind.NPC);
            solid = gameObject.AddComponent<CapsuleCollider>();
            solid.center = Vector3.up * 3.1f;
            solid.height = 7.3f;
            solid.radius = Radius;
            obstacle = gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.center = Vector3.up * 3;
            obstacle.height = 6;
            obstacle.radius = Radius;
            obstacle.carving = true;
            if (!Application.isBatchMode && material)
            {
                view = gameObject.AddComponent<WatchtowerView>();
                view.Build(material, team == TeamId.TeamA);
            }
        }

        public float TakeDamage(float amount, GameObject source)
            => match && IsAlive ? match.StrikeTower(this, source, amount) : 0;

        internal void ResetRound()
        {
            nextScan = distanceLeft = 0;
            reservedSlots = 0;
            resolving = null;
            Apply(0, false);
            view?.StopArrow();
        }

        internal void Apply(int value, bool feedback)
        {
            if (value == damage) return;
            bool struck = damage >= 0 && value > damage;
            damage = value;
            solid.enabled = obstacle.enabled = IsAlive;
            view?.SetStanding(IsAlive);
            wear?.Apply((float)Health / Durability, feedback && struck);
            if (!IsAlive) distanceLeft = 0;
            if (!struck || !feedback || Application.isBatchMode) return;
            if (sound && IsAlive) sound.Play(AudioCue.Hit, transform.position, this);
            if (!IsAlive)
                VfxAudience.Pool(match.Runner)?.Play(VfxKind.GuardBreak, transform.position + Vector3.up,
                    VfxAudience.Relation(match.Runner, Team));
        }

        private bool Eligible(NetworkTestPlayer player)
        {
            if (!player || !NetworkParticipant.IsAdmitted(player.Object) || player.Runner != match.Runner ||
                !Enemy(Team, player.Team) || player.GetComponent<CharacterStats>() is not { IsDead: false } ||
                player.GetComponent<NetworkPlayerRespawn>() is { IsSpawnProtected: true }) return false;
            Vector3 offset = player.transform.position - transform.position;
            return InRange(offset.x, offset.z) && !NetworkDeployable.BlocksSight(transform, player.transform.position);
        }

        internal bool AllowsArrowHit(NetworkTestPlayer player)
            => resolving == player && IsAlive && match.IsServerOwner && match.CanPlay && Eligible(player);

        internal void Tick(MultiplayerBootstrap bootstrap, float dt)
        {
            if (distanceLeft > 0) AdvanceArrow(dt);
            nextScan -= dt;
            if (nextScan > 0 || !IsAlive || !match.CanPlay) return;
            nextScan = .15f;
            float best = float.PositiveInfinity;
            Vector3 start = default, end = default;
            var scene = gameObject.scene.GetPhysicsScene();
            Physics.SyncTransforms();
            foreach (var actor in bootstrap.Avatars)
            {
                if (!actor.TryGetComponent<NetworkTestPlayer>(out var player) || !Eligible(player)) continue;
                var aim = player.transform.position + Vector3.up * .15f;
                var delta = aim - transform.position;
                float distance = delta.x * delta.x + delta.z * delta.z;
                if (distance >= best) continue;
                float step = 360f / WatchtowerRules.Windows;
                float bearing = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                var muzzle = transform.position + Vector3.up * SillHeight +
                    Quaternion.Euler(0, Mathf.Round(bearing / step) * step, 0) * Vector3.forward * MuzzleRadius;
                if (scene.LinecastToActor(muzzle, aim, player.transform)) continue;
                best = distance;
                start = muzzle;
                end = aim;
            }
            if (float.IsPositiveInfinity(best)) return;
            arrow = start;
            distanceLeft = (end - start).magnitude;
            direction = (end - start).normalized;
            nextScan = ShotInterval;
            if (match.Runner.IsForward) match.RPC_WatchtowerArrow(match.RoundNumber, Team, start, end);
        }

        private void AdvanceArrow(float dt)
        {
            // Fixed trajectory. A roll can evade a shot and new cover can intercept it.
            float step = Mathf.Min(distanceLeft, dt * ArrowSpeed);
            if (!gameObject.scene.GetPhysicsScene().Raycast(arrow, direction, out var hit, step,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                arrow += direction * step;
                distanceLeft -= step;
                return;
            }
            distanceLeft = 0;
            var victim = hit.collider.GetComponentInParent<NetworkTestPlayer>();
            if (!Eligible(victim)) return;
            resolving = victim;
            try
            {
                victim.GetComponent<DamageReceiver>()?.TakeDamage(Damage, gameObject, "Watchtower",
                    new DamageImpact(ImpactWeapon.Bow, hit.point, direction));
            }
            finally { resolving = null; }
        }

        internal void ShowArrow(Vector3 start, Vector3 end)
        {
            if (!IsAlive) return;
            view?.Launch(start, end);
            if (sound) sound.Play(AudioCue.Attack, start, this);
        }

        // Try the gate facing mid first, then alternate left and right around the base.
        internal bool TryLanding(out Vector3 destination)
        {
            destination = default;
            if (!IsAlive || !match.IsServerOwner || !match.CanPlay) return false;
            var scene = gameObject.scene.GetPhysicsScene();
            // A second use can arrive before Fusion has applied the first pose.
            if (landingTick != match.Runner.Tick.Raw)
            {
                landingTick = match.Runner.Tick.Raw;
                reservedSlots = 0;
            }
            Physics.SyncTransforms();
            for (int i = 0; i < LandingSlots; i++)
            {
                if ((reservedSlots & (1 << i)) != 0) continue;
                float angle = LandingDegrees(i);
                var radial = Quaternion.Euler(0, angle, 0) * (Team == TeamId.TeamA ? Vector3.back : Vector3.forward);
                var p = transform.position + radial * LandingDistance;
                if (!scene.Raycast(p + Vector3.up * .25f, Vector3.down, out var floor, .5f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    floor.normal.y < .9f || floor.collider.GetComponentInParent<NetworkObject>() ||
                    Mathf.Abs(floor.point.y - transform.position.y) > .08f) continue;
                var center = floor.point + Vector3.up;
                if (scene.OverlapBox(center, new Vector3(.55f, .98f, .55f), occupied,
                        Quaternion.identity, ~0, QueryTriggerInteraction.Ignore) != 0) continue;
                destination = center;
                reservedSlots |= 1 << i;
                return true;
            }
            return false;
        }
    }
}
