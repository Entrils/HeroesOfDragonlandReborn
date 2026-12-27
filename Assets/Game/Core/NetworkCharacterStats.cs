using Fusion;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Stats;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    [DisallowMultipleComponent, RequireComponent(typeof(CharacterStats))]
    public sealed class NetworkCharacterStats : NetworkBehaviour, ICharacterStatsAuthority, IBeforeTick
    {
        [Networked] public float Health { get; private set; }
        [Networked] public float MaxHealth { get; private set; }
        [Networked] public NetworkBool Dead { get; private set; }
        [Networked] public CombatStatus Status { get; private set; }
        private DamageReceiver receiver;
        private NetworkInventory inventory;
        private CharacterStats stats;
        private bool initializing;
        private bool IsServerOwner => Object != null && Object.IsValid && Runner.IsServer && HasStateAuthority;
        public bool CanMutateStats => IsServerOwner && (initializing || (NetworkMatch.AllowsGameplay(Runner)
            && (GetComponent<NetworkTestPlayer>() == null || NetworkParticipant.IsAdmitted(Object))));

        private void Awake()
        {
            stats = GetComponent<CharacterStats>();
            receiver = GetComponent<DamageReceiver>();
            inventory = GetComponent<NetworkInventory>();
        }
        public override void Spawned()
        {
            if (HasStateAuthority)
            {
                stats.HealthChanged += PublishHealth;
                InitializeForSpawn();
                PublishHealth(stats.CurrentHealth, stats.MaxHealth);
            }
            else ApplySnapshot();
        }
        internal void InitializeForSpawn(CharacterStatsConfig configuration = null, float healthScale = 1)
        {
            if (!IsServerOwner) return;
            initializing = true;
            try
            {
                if (configuration != null) stats.ConfigureForSpawn(configuration, healthScale);
                else stats.ResetToFull();
            }
            finally { initializing = false; }
        }
        public void BeforeTick()
        {
            if (!CanMutateStats) return;
            stats.TickRegeneration(Runner.DeltaTime);
            // A snapshot survives late joins and dropped cosmetic RPCs.
            var status = receiver != null ? receiver.ActiveStatus : CombatStatus.None;
            if (inventory != null)
            {
                if (inventory.IncomingPotionMultiplier < 1) status |= CombatStatus.Fortified;
                if (inventory.OutgoingPotionMultiplier > 1) status |= CombatStatus.Empowered;
            }
            Status = status;
        }
        private void PublishHealth(float current, float maximum)
        {
            // The lethal health snapshot must still publish after its death event ends the match.
            if (!IsServerOwner) return;
            Health = current; MaxHealth = maximum; Dead = stats.IsDead;
            if (stats.IsDead) Status = CombatStatus.None;
        }
        private void ApplySnapshot()
        {
            if (MaxHealth > 0f) stats.ApplyReplicatedHealth(Health, MaxHealth);
        }
        internal void ShowRelic(HeroesOfDragonland.Items.RelicPower effect, Vector3 from, Vector3 at)
        {
            if (IsServerOwner && Runner.IsForward) RPC_Relic(effect, from, at);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All, Channel = RpcChannel.Unreliable)]
        private void RPC_Relic(HeroesOfDragonland.Items.RelicPower effect, Vector3 from, Vector3 at)
            => HeroesOfDragonland.Presentation.RelicFeedback.Play(effect, from, at);

        public override void Render() { if (!HasStateAuthority) ApplySnapshot(); }
        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            stats.HealthChanged -= PublishHealth;
        }
    }
}
