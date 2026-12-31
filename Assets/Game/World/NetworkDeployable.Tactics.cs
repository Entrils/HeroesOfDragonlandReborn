using System.Collections.Generic;
using Fusion;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Stats;
using HeroesOfDragonland.Teams;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace HeroesOfDragonland.Multiplayer
{
    public sealed partial class NetworkDeployable
    {
        [Networked] private TacticalKind Kind { get; set; }
        [Networked] private Vector3 Origin { get; set; }
        private DeployableDefinition tacticalDefinition;
        private TickTimer nextPulse;
        private bool detonated;
        private CharacterStats barricade;
        private static readonly HashSet<NetworkDeployable> smoke = new();
        private static readonly HashSet<NetworkDeployable> wards = new();
        internal static IEnumerable<NetworkDeployable> Wards => wards;

        internal bool Scouting(NetworkRunner runner, TeamId team)
            => Object && Object.IsValid && Runner == runner && Team == team && Expiry.IsRunning &&
                !Expiry.Expired(Runner) && ArmTimer.ExpiredOrNotRunning(Runner);

        internal static bool Watches(Transform observer, Vector3 point)
        {
            if (wards.Count == 0 || !observer.TryGetComponent<TeamIdentity>(out var identity)) return false;
            var runner = observer.TryGetComponent<NetworkObject>(out var actor) && actor.IsValid
                ? actor.Runner : observer.GetComponent<Watchtower>()?.OwnerRunner;
            return runner && Watches(runner, identity.Team, point);
        }

        internal static bool Watches(NetworkRunner runner, TeamId team, Vector3 point)
        {
            foreach (var ward in wards)
            {
                if (!ward || !ward.Scouting(runner, team)) continue;
                var delta = point - ward.WorldPosition;
                if (!BattlefieldRules.Inside(delta.x, delta.z, ward.Definition.EffectRadius)
                    || Obscured(ward.transform, point)) continue;
                if (!ward.gameObject.scene.GetPhysicsScene().LinecastToActor(ward.WorldPosition + Vector3.up * 1.55f,
                    point, ward.transform, ignorePlayers: true)) return true;
            }
            return false;
        }
        private readonly HashSet<NetworkEnemy> affected = new();
        private Collider[] nearby;

        internal GameObject DamageOwner => resolving && Kind == TacticalKind.FireBomb &&
            Runner.TryFindObject(OwnerId, out var owner) && NetworkParticipant.IsAdmitted(owner)
            && owner.GetComponent<NetworkTestPlayer>().Team == Team ? owner.gameObject : null;

        // Reuse the registered Fusion host. Only the server chooses its immutable variant.
        private void ResolveDefinition()
        {
            tacticalDefinition = Kind == TacticalKind.Trap ? null : Resources.Load<DeployableDefinition>("Tactics/" + Kind);
            if (Kind != TacticalKind.Trap && (!tacticalDefinition || tacticalDefinition.Kind != Kind))
                throw new System.InvalidOperationException("Missing tactical definition " + Kind);
        }

        private void SetupTactical()
        {
            nextPulse = TickTimer.None;
            detonated = false;
            if (Kind == TacticalKind.SmokeBomb) smoke.Add(this);
            if (Kind == TacticalKind.ScoutTotem) wards.Add(this);
            if (Kind == TacticalKind.Barricade)
            {
                var facing = Vector3.ProjectOnPlane(WorldPosition - Origin, Vector3.up);
                transform.rotation = Quaternion.LookRotation(facing.normalized);
                var wall = gameObject.AddComponent<BoxCollider>();
                wall.size = new Vector3(2.6f, 1.65f, .34f);
                wall.center = Vector3.up * .825f;
                if (HasStateAuthority)
                {
                    var obstacle = gameObject.AddComponent<NavMeshObstacle>();
                    obstacle.shape = NavMeshObstacleShape.Box;
                    obstacle.size = wall.size;
                    obstacle.center = wall.center;
                    obstacle.carving = true;
                    gameObject.AddComponent<DamageReceiver>();
                    barricade = GetComponent<CharacterStats>();
                }
            }
            if (!Application.isBatchMode) PrepareVisuals();
        }

        public bool AllowsDamage(GameObject source)
        {
            if (Kind != TacticalKind.Barricade || !source || !HasStateAuthority || !Runner.IsServer
                || !NetworkMatch.AllowsGameplay(Runner) || !TeamIdentity.CanDamage(source, gameObject)) return false;
            if (source.TryGetComponent<Abilities.NetworkAbilities>(out var magic) && magic.AllowsProjectileDamage(Runner)) return true;
            return source.TryGetComponent<NetworkPlayerCombat>(out var attacker) &&
                (attacker.AllowsMeleeDamage(Runner) || attacker.AllowsArrowDamage(Runner) || attacker.AllowsArtDamage(Runner));
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            smoke.Remove(this);
            wards.Remove(this);
            visual?.Dispose();
            visual = null;
            active = resolving = false;
        }

        internal static bool BlocksSight(Transform viewer, Vector3 target)
            => Obscured(viewer, target) || BattlefieldSight.Hidden(viewer, target);

        private static bool Obscured(Transform viewer, Vector3 target)
        {
            if (viewer.TryGetComponent<NetworkInventory>(out var bag) && bag.BlindSeconds > 0) return true;
            foreach (var cloud in smoke)
            {
                if (!cloud || !cloud.Object || !cloud.Object.IsValid || cloud.gameObject.scene != viewer.gameObject.scene
                    || !cloud.ArmTimer.ExpiredOrNotRunning(cloud.Runner) || cloud.Expiry.Expired(cloud.Runner)) continue;
                var a = viewer.position - cloud.WorldPosition;
                var b = target - cloud.WorldPosition;
                if (Mathf.Min(a.y, b.y) <= 3 && Mathf.Max(a.y, b.y) >= -1
                    && TacticalRules.Obscured(a.x, a.z, b.x, b.z, cloud.Definition.EffectRadius)) return true;
            }
            return false;
        }

        private void TickTactical()
        {
            if (Kind == TacticalKind.Barricade)
            {
                if (!barricade || barricade.IsDead) Runner.Despawn(Object);
                return;
            }
            if (Kind == TacticalKind.SmokeBomb || detonated || !nextPulse.ExpiredOrNotRunning(Runner)) return;
            if (Kind == TacticalKind.ScoutTotem && NetworkMatchPacing.MatchFor(Runner)?.TowerFor(Team) != null) return;
            var bootstrap = Runner.GetComponentInParent<MultiplayerBootstrap>();
            if (!bootstrap) return;
            nextPulse = TickTimer.CreateFromTicks(Runner, Mathf.RoundToInt(1 / Runner.DeltaTime));
            bool support = Kind is TacticalKind.WarBanner or TacticalKind.HealingTotem;
            detonated = Kind is TacticalKind.FrostBomb or TacticalKind.FlashBomb;
            resolving = true;
            try
            {
                foreach (var target in bootstrap.Avatars)
                {
                    if (!Eligible(target, Definition.EffectRadius, support)) continue;
                    switch (Kind)
                    {
                        case TacticalKind.WarBanner: target.GetComponent<NetworkInventory>()?.RefreshBanner(); break;
                        case TacticalKind.HealingTotem:
                            float healed = target.GetComponent<CharacterStats>().Heal(5);
                            if (healed > 0 && Runner.TryFindObject(OwnerId, out var owner) && NetworkParticipant.IsAdmitted(owner))
                                MatchSessionData.Credit(owner, new MatchStatistics { Healing = healed });
                            break;
                        case TacticalKind.ScoutTotem:
                            if (BlocksSight(transform, target.transform.position)) break;
                            foreach (var ally in bootstrap.Avatars)
                                if (NetworkParticipant.IsAdmitted(ally) && ally.InputAuthority != PlayerRef.None
                                    && ally.GetComponent<NetworkTestPlayer>().Team == Team)
                                    ally.GetComponent<NetworkInventory>()?.Reveal(target);
                            break;
                        default: Apply(target); break;
                    }
                }
                if (TacticalRules.Thrown(Kind))
                {
                    AffectCreatures();
                    RPC_Triggered(WorldPosition);
                }
            }
            finally { resolving = false; }
        }

        private void AffectCreatures()
        {
            nearby ??= new Collider[32];
            var scene = gameObject.scene.GetPhysicsScene();
            float radius = Definition.EffectRadius;
            int count;
            while ((count = scene.OverlapSphere(WorldPosition, radius, nearby, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore)) == nearby.Length)
                System.Array.Resize(ref nearby, nearby.Length * 2);
            affected.Clear();
            for (int i = 0; i < count; i++)
            {
                var enemy = nearby[i].GetComponentInParent<NetworkEnemy>();
                if (!enemy || !enemy.Object || !enemy.Object.IsValid || enemy.Runner != Runner || !enemy.CanSimulateEnemy
                    || !affected.Add(enemy) || !TeamIdentity.CanDamage(gameObject, enemy.gameObject)
                    || (enemy.transform.position - WorldPosition).sqrMagnitude > radius * radius
                    || scene.LinecastToActor(WorldPosition + Vector3.up * .25f, enemy.transform.position + Vector3.up * .6f,
                        enemy.transform, ignorePlayers: true)) continue;
                if (Kind == TacticalKind.FireBomb) Apply(enemy.Object);
                else if (enemy.Definition.Boss == null) enemy.ApplyBombControl(Definition);
            }
            System.Array.Clear(nearby, 0, count);
        }
    }
}
