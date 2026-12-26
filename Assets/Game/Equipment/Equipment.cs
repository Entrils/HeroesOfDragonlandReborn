using System;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Multiplayer;
using UnityEngine;

namespace HeroesOfDragonland.EquipmentSystem
{
    [DisallowMultipleComponent, RequireComponent(typeof(Inventory))]
    public sealed class Equipment : MonoBehaviour
    {
        [Tooltip("Optional component implementing IEquipmentRequirementSource. Otherwise discovered on this player.")]
        [SerializeField] private MonoBehaviour requirementSource;
        [SerializeField] private ArmorRules armorRules;
        private Inventory inventory;
        private readonly string[] equippedIds = new string[EquipmentSlots.Count];
        private bool transferring;
        public long Revision { get; private set; }
        // Slot, old definition ID, new definition ID; null means empty.
        public event Action<EquipmentSlot, string, string> Changed;
        private Inventory Inventory => inventory != null ? inventory : inventory = GetComponent<Inventory>();

        public string GetItemId(EquipmentSlot slot) => EquipmentSlots.IsValid(slot) ? equippedIds[(int)slot - 1] : null;
        public ItemDefinition GetItem(EquipmentSlot slot)
            => Inventory.TryResolveItem(GetItemId(slot), out var item) ? item : null;

        public float TotalWeight
        {
            get
            {
                float total = 0;
                foreach (string id in equippedIds)
                    if (id != null && Inventory.TryResolveItem(id, out var item)) total += item.Weight;
                return total;
            }
        }
        public float PhysicalDefense => GetModifiedStat(ItemStat.Armor, 0);
        public float MagicalDefense => GetModifiedStat(ItemStat.MagicalDefense, 0);
        public EquipmentWeightClass WeightClass => armorRules != null ? armorRules.Classify(TotalWeight)
            : TotalWeight >= 30 ? EquipmentWeightClass.Heavy : TotalWeight >= 15 ? EquipmentWeightClass.Medium : EquipmentWeightClass.Light;
        public WeightDodgeModifiers DodgeModifiers => armorRules != null ? armorRules.GetDodgeModifiers(TotalWeight)
            : WeightClass == EquipmentWeightClass.Heavy ? WeightDodgeModifiers.Heavy
            : WeightClass == EquipmentWeightClass.Medium ? WeightDodgeModifiers.Medium : WeightDodgeModifiers.Light;
        public float ReducePhysicalDamage(float amount) => armorRules != null
            ? armorRules.ReducePhysicalDamage(amount, PhysicalDefense) : amount * (100f / (100f + PhysicalDefense));

        public WeaponDefinition EquippedWeapon => GetItem(EquipmentSlot.MainHand)?.Weapon;

        public EquipmentSlot PreferredSlot(ItemDefinition item)
        {
            if (item.EquipmentSlot != EquipmentSlot.Ring1) return item.EquipmentSlot;
            var first = GetItem(EquipmentSlot.Ring1);
            var second = GetItem(EquipmentSlot.Ring2);
            return first != null && (second == null || second.Value < first.Value)
                ? EquipmentSlot.Ring2 : EquipmentSlot.Ring1;
        }

        // MainHand and OffHand are gameplay roles. Archery mirrors the physical sockets.
        private static string HandConflict(ItemDefinition main, ItemDefinition off, bool changingMain)
        {
            if (!off) return null;
            if (off.IsQuiver)
            {
                if (main && main.IsBow) return null;
                return changingMain ? "Remove the quiver first." : "Equip a bow first.";
            }
            if (!main) return null;
            if (main.IsBow) return changingMain ? "Remove the shield first." : "A bow can only be paired with a quiver.";
            if (main.TwoHanded) return changingMain ? "Remove the shield first." : "This weapon requires both hands.";
            return null;
        }

        public string HandConflict(EquipmentSlot slot, ItemDefinition replacement) => slot switch
        {
            EquipmentSlot.MainHand => HandConflict(replacement, GetItem(EquipmentSlot.OffHand), true),
            EquipmentSlot.OffHand => HandConflict(GetItem(EquipmentSlot.MainHand), replacement, false),
            _ => null
        };

        public bool TryEquip(int inventorySlot, EquipmentSlot slot, out string reason)
        {
            if (!CanChange(slot, out reason)) return false;
            if (inventorySlot < 0 || inventorySlot >= Inventory.SlotCount) { reason = "Invalid inventory slot."; return false; }
            var source = Inventory.GetSlot(inventorySlot);
            if (source.IsEmpty || !Inventory.TryResolveItem(source.ItemId, out var item)) { reason = "No valid item in that inventory slot."; return false; }
            if (!item.TryValidate(out reason)) return false;
            if (!item.Fits(slot)) { reason = "Item cannot be equipped in " + slot + "."; return false; }
            reason = HandConflict(slot, item);
            if (reason != null) return false;
            if (!MeetsRequirements(item, out reason)) return false;
            return Transfer(inventorySlot, slot, item.Id, out reason);
        }

        public bool TryUnequip(EquipmentSlot slot, out string reason)
        {
            if (!CanChange(slot, out reason)) return false;
            if (GetItemId(slot) == null) { reason = "Equipment slot is empty."; return false; }
            reason = HandConflict(slot, null);
            if (reason != null) return false;
            return Transfer(-1, slot, null, out reason);
        }

        private bool CanChange(EquipmentSlot slot, out string reason)
        {
            reason = null;
            if (!isActiveAndEnabled) reason = "Equipment is disabled.";
            else if (!Inventory.HasAuthority) reason = "Only the session authority may change equipment.";
            else if (GetComponent<IEquipmentChangePolicy>() is IEquipmentChangePolicy policy && !policy.CanChangeEquipment)
                reason = "Equipment cannot change in the current character state.";
            else if (transferring) reason = "An equipment transfer is already in progress.";
            else if (!EquipmentSlots.IsValid(slot)) reason = "Invalid equipment slot.";
            return reason == null;
        }

        public bool CanUseEquippedWeapon(out string reason)
        {
            reason = null;
            var item = GetItem(EquipmentSlot.MainHand);
            return item == null || (item.TryValidate(out reason) && MeetsRequirements(item, out reason));
        }

        private bool MeetsRequirements(ItemDefinition item, out string reason)
        {
            foreach (var requirement in item.EquipmentRequirements)
            {
                if (!TryGetRequirementValue(requirement.Stat, out float value))
                { reason = "Missing attribute: " + requirement.Stat + "."; return false; }
                if (value < requirement.MinimumValue)
                { reason = "Requires " + requirement.Stat + " " + requirement.MinimumValue + " (base + allocated " + value + ")."; return false; }
            }
            reason = null;
            return true;
        }

        // Read-only preview uses the exact same configured source as authoritative equip.
        public bool TryGetRequirementValue(ItemStat stat, out float value)
        {
            value = 0;
            var source = requirementSource != null ? requirementSource as IEquipmentRequirementSource
                : GetComponent<IEquipmentRequirementSource>();
            return source != null && source.TryGetBaseValue(stat, out value)
                && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private bool Transfer(int inventorySlot, EquipmentSlot slot, string newId, out string reason)
        {
            string previous = GetItemId(slot);
            transferring = true;
            try
            {
                if (!Inventory.TryExchange(inventorySlot, previous, () => { equippedIds[(int)slot - 1] = newId; Revision++; }))
                { reason = "Inventory has no room for the unequipped item."; return false; }
                if (newId != null && newId != previous)
                    NetworkMatch.TrackFrequency(this, TelemetryFrequency.ItemEquipped, newId);
                Changed?.Invoke(slot, previous, newId);
                reason = null;
                return true;
            }
            finally { transferring = false; }
        }

        // Trusted replication adapter only; validate and commit all slots before events.
        internal bool ApplyNetworkSnapshot(long revision, string[] ids)
        {
            if (Inventory.HasAuthority || revision <= Revision || ids == null || ids.Length != equippedIds.Length) return false;
            for (int i = 0; i < ids.Length; i++)
                if (ids[i] != null && (!Inventory.TryResolveItem(ids[i], out var item)
                    || !item.TryValidate(out _) || !item.Fits((EquipmentSlot)(i + 1)))) return false;
            Inventory.TryResolveItem(ids[0], out var main);
            Inventory.TryResolveItem(ids[1], out var off);
            if (HandConflict(main, off, true) != null) return false;
            var previous = (string[])equippedIds.Clone();
            Array.Copy(ids, equippedIds, ids.Length);
            Revision = revision;
            for (int i = 0; i < ids.Length; i++)
                if (previous[i] != ids[i]) Changed?.Invoke((EquipmentSlot)(i + 1), previous[i], ids[i]);
            return true;
        }

        // No changes to the bag or network state during previews.
        public int SetCount(ArmorOrder order)
        {
            if (order == ArmorOrder.None) return 0;
            int count = 0;
            foreach (string id in equippedIds)
                if (id != null && Inventory.TryResolveItem(id, out var item) && RelicRules.Order(item) == order) count++;
            return count;
        }

        public ItemRarity BestRelic()
        {
            var best = ItemRarity.Common;
            foreach (string id in equippedIds)
                if (id != null && Inventory.TryResolveItem(id, out var item) && item.IsArsenal && item.Rarity > best)
                    best = item.Rarity;
            return best;
        }

        public float GetModifiedStat(ItemStat stat, float baseValue)
            => PreviewStat(stat, baseValue, EquipmentSlot.None, null);

        public float PreviewStat(ItemStat stat, float baseValue, EquipmentSlot replace, ItemDefinition candidate)
        {
            float flat = 0, percent = 0;
            int vigil = 0, rime = 0, briar = 0;
            for (int i = 0; i < equippedIds.Length; i++)
            {
                var slot = (EquipmentSlot)(i + 1);
                var item = slot == replace ? candidate : GetItem(slot);
                if (item == null) continue;
                switch (RelicRules.Order(item))
                {
                    case ArmorOrder.Vigil: vigil++; break;
                    case ArmorOrder.Rime: rime++; break;
                    case ArmorOrder.Briar: briar++; break;
                }
                foreach (var modifier in item.StatModifiers)
                {
                    if (modifier.Stat != stat) continue;
                    if (modifier.Operation == StatModifierOperation.Flat) flat += modifier.Value;
                    else if (modifier.Operation == StatModifierOperation.AdditivePercent) percent += modifier.Value;
                }
            }
            flat += Bonus(ArmorOrder.Vigil, vigil) + Bonus(ArmorOrder.Rime, rime) + Bonus(ArmorOrder.Briar, briar);
            return Mathf.Max(0, (baseValue + flat) * (1 + percent));

            float Bonus(ArmorOrder order, int count)
            {
                float sum = 0;
                for (int step = 2; step <= 4 && count >= step; step += 2)
                {
                    var bonus = RelicRules.Bonus(order, step);
                    if (bonus.Stat == stat) sum += bonus.Value;
                }
                return sum;
            }
        }
    }
}
