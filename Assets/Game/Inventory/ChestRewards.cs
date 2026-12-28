using System;
using System.Collections.Generic;

namespace HeroesOfDragonland.InventorySystem
{
    internal static class ChestRewards
    {
        // Item IDs include the enchantment. Never group by display name or base item.
        internal static Dictionary<string, int> Amounts(IReadOnlyList<InventorySlot> offered,
            IReadOnlyList<InventorySlot> remaining = null)
        {
            var amounts = new Dictionary<string, int>();
            foreach (var slot in offered)
            {
                int count;
                amounts.TryGetValue(slot.ItemId, out count);
                amounts[slot.ItemId] = count + slot.Amount;
            }
            if (remaining != null)
                foreach (var slot in remaining) amounts[slot.ItemId] -= slot.Amount;
            return amounts;
        }

        internal static int FreeSlots(Inventory bag)
        {
            int free = 0;
            for (int i = 0; i < bag.SlotCount; i++)
                if (bag.GetSlot(i).IsEmpty) free++;
            return free;
        }

        // Only called on the server after an atomic refusal. Credit each partial
        // stack once, then share the empty slots across all distinct rewards.
        internal static int MissingSlots(Inventory bag, IReadOnlyList<InventorySlot> offered)
        {
            int needed = -FreeSlots(bag);
            foreach (var pair in Amounts(offered))
            {
                HeroesOfDragonland.Items.ItemDefinition item;
                if (!bag.TryResolveItem(pair.Key, out item)) return 0;
                int size = item.MaximumStackSize;
                int left = pair.Value;
                for (int i = 0; i < bag.SlotCount && left > 0; i++)
                {
                    var slot = bag.GetSlot(i);
                    if (slot.ItemId == pair.Key) left -= size - slot.Amount;
                }
                if (left > 0) needed += 1 + (left - 1) / size;
            }
            return Math.Max(0, needed);
        }
    }
}
