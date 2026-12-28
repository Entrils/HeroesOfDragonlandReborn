using System;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using UnityEngine;

namespace HeroesOfDragonland.InventorySystem
{
    [DisallowMultipleComponent]
    public sealed class Inventory : MonoBehaviour
    {
        [SerializeField] private ItemCatalog catalog;
        [SerializeField, Range(1, InventoryState.MaximumSlots)] private int slotCount = 16;
        [Tooltip("Offline authority only. A network authority component overrides this flag.")]
        [SerializeField] private bool hasAuthority = true;
        private InventoryState state;
        public bool HasAuthority => GetComponent<IInventoryAuthority>()?.CanMutateInventory ?? hasAuthority;
        public ItemCatalog Catalog => catalog;
        public event Action<ItemDefinition> RareLoot;
        internal event Action<ItemDefinition, int, bool> LootReceived;
        internal void ShowLoot(string id, int amount, bool first)
        {
            if (amount <= 0 || !TryResolveItem(id, out var item)) return;
            LootReceived?.Invoke(item, amount, first);
            if (item.Rarity >= ItemRarity.Rare) RareLoot?.Invoke(item);
        }

        internal void NotifyLoot(ItemDefinition item, int amount, bool first)
        {
            if (TryGetComponent<NetworkInventory>(out var net)) net.NotifyLoot(item.Id, amount, first);
            else ShowLoot(item.Id, amount, first);
        }
        internal bool TryDeposit(InventorySlot[] rewards, Action<InventorySlot[]> commitRemainder, bool requireAll = false)
        {
            if (!HasAuthority) return false;
            return State.TryDeposit(rewards, remaining =>
            {
                long added = 0;
                foreach (var reward in rewards) added += reward.Amount;
                foreach (var reward in remaining) added -= reward.Amount;
                MatchSessionData.Credit(this, new MatchStatistics { ItemsAcquired = added });
                NetworkMatch.TrackDeposit(this, rewards, remaining);
                commitRemainder(remaining);
            }, requireAll);
        }
        public bool TryResolveItem(string id, out ItemDefinition item)
        {
            item = null;
            return catalog != null && catalog.TryGet(id, out item);
        }
        internal bool TryExchange(int sourceIndex, string returnedId, Action commitEquipment)
            => HasAuthority && State.TryExchange(sourceIndex, returnedId, commitEquipment);
        public int SlotCount => State.SlotCount;
        public bool IsFull => State.IsFull;
        public bool HasEmptySlot => State.HasEmptySlot;
        public long Revision => State.Revision;
        public event Action<InventorySnapshot> Changed;

        private InventoryState State
        {
            get
            {
                if (state == null)
                {
                    state = new InventoryState(catalog, slotCount);
                    state.Changed += snapshot => Changed?.Invoke(snapshot);
                }
                return state;
            }
        }

        private void Awake() { _ = State; }
        public void SetAuthority(bool authority) => hasAuthority = authority;
        public InventorySlot GetSlot(int index) => State.GetSlot(index);
        public long GetAmount(string id) => State.GetAmount(id);
        public bool CanAdd(string id, int amount = 1) => State.CanAdd(id, amount);
        public bool TryAdd(string id, int amount = 1)
        {
            if (!HasAuthority || !State.TryAdd(id, amount)) return false;
            MatchSessionData.Credit(this, new MatchStatistics { ItemsAcquired = amount });
            NetworkMatch.TrackFrequency(this, TelemetryFrequency.ItemAcquired, id, amount);
            return true;
        }
        public bool TryAdd(ItemDefinition item, int amount = 1) => item != null && TryAdd(item.Id, amount);
        public bool TryRemove(string id, int amount = 1) => HasAuthority && State.TryRemove(id, amount);
        public bool TryRemove(ItemDefinition item, int amount = 1) => item != null && TryRemove(item.Id, amount);
        public bool TryRemoveAt(int index, int amount) => HasAuthority && State.TryRemoveAt(index, amount);
        internal bool TryConsumeAt(int index, Action applyEffect)
            => HasAuthority && State.TryRemoveAt(index, 1, applyEffect);
        public bool Clear() => HasAuthority && State.Clear();
        public InventorySnapshot CaptureSnapshot() => State.CaptureSnapshot();
        public bool TryApplySnapshot(InventorySnapshot snapshot)
            => GetComponent<IInventoryAuthority>() == null && !hasAuthority && State.TryApplySnapshot(snapshot);
        internal bool ApplyNetworkSnapshot(InventorySnapshot snapshot)
            => !HasAuthority && State.TryApplySnapshot(snapshot);
    }
}
