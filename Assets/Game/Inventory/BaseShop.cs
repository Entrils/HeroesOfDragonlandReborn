using System;
using HeroesOfDragonland.Items;

namespace HeroesOfDragonland.InventorySystem
{
    internal enum TradeResult { Unavailable, Stale, NotForSale, InsufficientGold, Full, Bought, Sold }

    internal static class BaseShop
    {
        internal const int Buy = -1;

        internal static bool Stocks(ItemDefinition item)
        {
            if (item == null || item.Enchantment != 0) return false;
            if (item.Category == ItemCategory.Consumable || item.Category == ItemCategory.Deployable) return true;
            return item.EquipmentSlot != EquipmentSlot.None && item.Rarity <= ItemRarity.Uncommon;
        }

        // Keep the catalog's equipment scores independent of shop prices.
        internal static int Price(ItemDefinition item)
        {
            int value = item.Value > 0 ? item.Value : 20;
            if (item.Category == ItemCategory.Consumable || item.Category == ItemCategory.Deployable)
                return Math.Max(20, value - value / 5);
            // A common bow and its separately equipped quiver fit the starting wallet.
            if (item.IsQuiver && item.Rarity == ItemRarity.Common) return Math.Max(1, value / 2);
            if (item.EquipmentSlot != EquipmentSlot.None && item.Rarity == ItemRarity.Uncommon)
                return Math.Min(int.MaxValue - 50, value) + 50;
            return value;
        }

        internal static int Resale(ItemDefinition item) { return Math.Min(100, Price(item) / 2); }

        // One unit per request. Commit the wallet in the inventory transaction,
        // before any Changed observer sees the new slots.
        internal static TradeResult Trade(Inventory bag, int slot, string id, int gold, Action<int> commit)
        {
            ItemDefinition item;
            if (string.IsNullOrEmpty(id) || id.Length > 32 || !bag.TryResolveItem(id, out item))
                return TradeResult.NotForSale;
            if (slot == Buy)
            {
                if (!Stocks(item)) return TradeResult.NotForSale;
                int cost = Price(item);
                if (gold < cost) return TradeResult.InsufficientGold;
                return bag.TryExchange(-1, id, () => commit(gold - cost)) ? TradeResult.Bought : TradeResult.Full;
            }
            if (slot < 0 || slot >= bag.SlotCount || bag.GetSlot(slot).ItemId != id) return TradeResult.Stale;
            int payout = Resale(item);
            if (payout <= 0 || gold > int.MaxValue - payout) return TradeResult.Unavailable;
            return bag.TryConsumeAt(slot, () => commit(gold + payout)) ? TradeResult.Sold : TradeResult.Stale;
        }
    }
}
