using System;
using Fusion;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Stats;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    public struct NetworkInventorySlot : INetworkStruct
    {
        public NetworkString<_32> ItemId;
        public int Amount;
    }

    [DisallowMultipleComponent, RequireComponent(typeof(Inventory), typeof(NetworkCharacterStats))]
    public sealed partial class NetworkInventory : NetworkBehaviour, IInventoryAuthority
    {
        public const int Capacity = 32;
        [Networked, Capacity(Capacity)] public NetworkArray<NetworkInventorySlot> Slots => default;
        // Revision + 1 gives the initial empty inventory a nonzero snapshot revision.
        [Networked] public long SnapshotRevision { get; private set; }
        [Networked] public int SlotCount { get; private set; }
        private Inventory inventory;
        private CharacterStats stats;
        private int nextRequestTick;
        public bool IsAdmitted => NetworkParticipant.IsAdmitted(Object);
        public bool CanMutateInventory => isActiveAndEnabled && IsAdmitted && !stats.IsDead && NetworkMatch.AllowsGameplay(Runner);
        public bool CanRequest => isActiveAndEnabled && Object != null && Object.IsValid && HasInputAuthority;
        public event Action<bool, string> RemoveResolved;

        internal void NotifyLoot(string id, int amount, bool first)
        {
            if (Object != null && Object.IsValid && HasStateAuthority && Runner.IsServer
                && Object.InputAuthority != PlayerRef.None) RPC_Loot(id, amount, first);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority)]
        private void RPC_Loot(string id, int amount, bool first) => inventory.ShowLoot(id, amount, first);

        private void Awake()
        {
            inventory = GetComponent<Inventory>();
            stats = GetComponent<CharacterStats>();
        }
        public override void Spawned()
        {
            potionInputGate = Runner.GetComponentInParent<HeroesOfDragonland.Player.LocalGameplayInputGate>();
            if (inventory.SlotCount > Capacity) throw new InvalidOperationException("Network inventory exceeds 32 slots.");
            if (HasStateAuthority)
            {
                for (int i = 0; i < EffectCount; i++) PotionCooldowns.Set(i, TickTimer.None);
                GlobalPotionCooldown = TacticalCooldown = TickTimer.None;
                stats.HealthChanged += CheckBandage;
                ClearPotionBuffs();
                stats.Died += ClearPotionBuffs;
                // Filter this entire behaviour, including quantities and revision, before publishing.
                ReplicateToAll(false);
                if (Object.InputAuthority != PlayerRef.None) ReplicateTo(Object.InputAuthority, true);
                inventory.Changed += Publish;
                Publish(inventory.CaptureSnapshot());
            }
        }
        private void Publish(InventorySnapshot snapshot)
        {
            if (!Runner.IsServer || !HasStateAuthority) return;
            SlotCount = snapshot.Slots.Count;
            for (int i = 0; i < SlotCount; i++)
                Slots.Set(i, new NetworkInventorySlot { ItemId = snapshot.Slots[i].ItemId ?? "", Amount = snapshot.Slots[i].Amount });
            SnapshotRevision = snapshot.Revision + 1;
        }
        public override void Render()
        {
            if (HasStateAuthority || !HasInputAuthority || SnapshotRevision <= inventory.Revision || SlotCount != inventory.SlotCount) return;
            var slots = new InventorySlot[SlotCount];
            for (int i = 0; i < slots.Length; i++)
                slots[i] = Slots[i].Amount == 0 ? default : new InventorySlot(Slots[i].ItemId.ToString(), Slots[i].Amount);
            inventory.ApplyNetworkSnapshot(new InventorySnapshot(SnapshotRevision, slots));
        }
        // Trusted server game systems (loot/rewards) call these. Deliberately no Add RPC.
        public bool TryAddItem(string id, int amount = 1) => CanMutateInventory && inventory.TryAdd(id, amount);
        public bool TryRemoveItem(string id, int amount = 1) => CanMutateInventory && inventory.TryRemove(id, amount);

        // Shared per-avatar request budget for inventory and equipment RPCs.
        internal bool AdmitRequest(PlayerRef sender)
        {
            if (!NetworkParticipant.OwnsRequest(Object, sender))
            {
                ServerActionAudit.Record(Runner, sender, ServerRejection.Sender);
                return false;
            }
            if (Runner.Tick.Raw < nextRequestTick) return false;
            nextRequestTick = Runner.Tick.Raw + Mathf.Max(1, Mathf.CeilToInt(0.1f / Runner.DeltaTime));
            return true;
        }
        private bool ValidInventoryIndex(int index) => index >= 0 && index < inventory.SlotCount;

        public bool RequestRemove(int index, int amount)
        {
            if (!CanRequest) return false;
            RPC_Remove(index, amount, HasStateAuthority ? SnapshotRevision : inventory.Revision);
            return true;
        }
        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        private void RPC_Remove(int index, int amount, long expectedRevision, RpcInfo info = default)
        {
            if (!AdmitRequest(info.Source)) return;
            bool valid = ValidInventoryIndex(index) && amount > 0;
            if (!valid) ServerActionAudit.Record(Runner, info.Source, ServerRejection.InventorySlot);
            bool accepted = valid && CanMutateInventory && expectedRevision == SnapshotRevision && inventory.TryRemoveAt(index, amount);
            RPC_RemoveResult(accepted, accepted ? "Removed" : "Invalid or stale remove request");
        }
        [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority)]
        private void RPC_RemoveResult(bool accepted, string reason) => RemoveResolved?.Invoke(accepted, reason);
        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            quickSlots?.Dispose();
            quickSlots = null;
            inventory.Changed -= Publish;
            stats.Died -= ClearPotionBuffs;
            stats.HealthChanged -= CheckBandage;
        }
    }
}
