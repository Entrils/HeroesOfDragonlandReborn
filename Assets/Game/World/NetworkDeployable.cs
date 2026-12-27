using Fusion;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Presentation.Vfx;
using HeroesOfDragonland.Teams;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HeroesOfDragonland.Multiplayer
{
    [DisallowMultipleComponent, RequireComponent(typeof(NetworkObject), typeof(TeamIdentity))]
    public sealed partial class NetworkDeployable : NetworkBehaviour, IDamagePolicy
    {
        [SerializeField] private DeployableDefinition definition;
        [SerializeField] private Renderer teamMarker;
        [Networked] public NetworkId OwnerId { get; private set; }
        [Networked] public TeamId Team { get; private set; }
        [Networked] public Vector3 WorldPosition { get; private set; }
        [Networked] private TickTimer ArmTimer { get; set; }
        [Networked] private TickTimer Expiry { get; set; }
        private bool active;
        private bool resolving;
        public DeployableDefinition Definition => tacticalDefinition ? tacticalDefinition : definition;

        internal void Initialize(NetworkId owner, TeamId team, Vector3 point, TacticalKind kind = TacticalKind.Trap,
            Vector3 origin = default)
        {
            OwnerId = owner;
            Team = team;
            WorldPosition = point;
            Kind = kind;
            Origin = origin;
            ResolveDefinition();
        }

        internal void Arm()
        {
            active = true;
            ArmTimer = TickTimer.CreateFromSeconds(Runner, Definition.ArmingSeconds);
            Expiry = TickTimer.CreateFromSeconds(Runner, Definition.Lifetime);
        }

        public override void Spawned()
        {
            ResolveDefinition();
            transform.position = WorldPosition;
            GetComponent<TeamIdentity>().TryConfigure(Team, CombatantKind.NPC, Definition.FriendlyFire);
            if (Kind != TacticalKind.Trap) SetupTactical();
            if (teamMarker == null) return;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", Team == TeamId.TeamA ? new Color(.12f,.48f,1) : new Color(.9f,.16f,.1f));
            teamMarker.SetPropertyBlock(properties);
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || !Runner.IsServer || !active || !NetworkMatch.AllowsGameplay(Runner)) return;
            if (Expiry.Expired(Runner)) { Runner.Despawn(Object); return; }
            if (!ArmTimer.ExpiredOrNotRunning(Runner)) return;
            if (Kind != TacticalKind.Trap) { TickTactical(); return; }
            var bootstrap = Runner.GetComponentInParent<MultiplayerBootstrap>();
            if (bootstrap == null) return;
            foreach (var candidate in bootstrap.Avatars)
            {
                if (!Eligible(candidate, definition.TriggerRadius)) continue;
                active = false;
                resolving = true;
                try
                {
                    foreach (var target in bootstrap.Avatars)
                        if (Eligible(target, definition.EffectRadius)) Apply(target);
                    RPC_Triggered(WorldPosition);
                }
                finally { resolving = false; Runner.Despawn(Object); }
                return;
            }
        }

        private bool Eligible(NetworkObject target, float radius, bool ally = false)
        {
            if (!NetworkParticipant.IsAdmitted(target) || target.Runner != Runner
                || !target.TryGetComponent<NetworkCharacterStats>(out var stats) || stats.Dead
                || !(ally ? target.GetComponent<NetworkTestPlayer>()?.Team == Team
                    : TeamIdentity.CanDamage(gameObject, target.gameObject))) return false;
            var offset = target.transform.position - WorldPosition;
            if (Mathf.Abs(offset.y) > 2 || offset.x * offset.x + offset.z * offset.z > radius * radius) return false;
            var start = WorldPosition + Vector3.up * .12f;
            return !gameObject.scene.GetPhysicsScene().LinecastToActor(start, target.transform.position, target.transform, ignorePlayers: true);
        }

        private void Apply(NetworkObject target)
        {
            foreach (var immunity in target.GetComponents<IInvulnerabilityProvider>())
                if (immunity.IsInvulnerable) return;
            if (Definition.Damage > 0) target.GetComponent<DamageReceiver>()?.TakeDamage(Definition.Damage, gameObject, Definition.name);
            if (Definition.MovementSeconds > 0)
                target.GetComponent<NetworkPlayerCombat>()?.ApplyDeployableMovement(Definition.MovementMultiplier, Definition.MovementSeconds);
            if (Kind == TacticalKind.FlashBomb) target.GetComponent<NetworkInventory>()?.Flash(2);
        }

        internal bool AllowsTrapDamage(NetworkRunner runner, GameObject victim) => resolving && Object != null && Object.IsValid
            && Runner == runner && Runner.IsServer && HasStateAuthority && NetworkMatch.AllowsGameplay(Runner)
            && TeamIdentity.CanDamage(gameObject, victim);

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_Triggered(Vector3 point)
        {
            VfxAudience.Pool(Runner)?.Play(Definition.Damage > 0 ? VfxKind.MeleeHit : VfxKind.MagicShield, point,
                VfxAudience.Relation(Runner, Team, true, Definition.FriendlyFire));
        }
    }
}
