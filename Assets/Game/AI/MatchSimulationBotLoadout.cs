using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Items;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    // One instance per server bot, shared by live matches and automated matches.
    internal sealed class MatchSimulationBotLoadout
    {
        private readonly NetworkTestPlayer player;
        private readonly Inventory bag;
        private readonly Equipment gear;
        private readonly NetworkEquipment policy;
        internal readonly BotBuildPlan Plan;
        internal int Purchases, Sales, CounterPurchases;
        private float shopAt;

        internal MatchSimulationBotLoadout(NetworkTestPlayer player)
        {
            this.player = player;
            Plan = new BotBuildPlan(player.SpawnLane);
            bag = player.GetComponent<Inventory>();
            gear = player.GetComponent<Equipment>();
            policy = player.GetComponent<NetworkEquipment>();
        }

        internal void Improve(float now)
        {
            if (!gear || !bag || !policy || !policy.CanChangeEquipment) return;
            EquipLoot();
            if (now < shopAt || !player.AtBaseShop || !bag.Catalog) return;
            shopAt = now + 5;
            SellSurplus();
            // Re-evaluate the hands after each transfer, before selecting the next purchase.
            for (int i = 0; i < 8 && player.MatchGold > 0; i++)
            {
                ItemDefinition best = null;
                float highest = 0;
                foreach (var item in bag.Catalog.Items)
                {
                    if (!BaseShop.Stocks(item) || BaseShop.Price(item) > player.MatchGold) continue;
                    float priority = Priority(item);
                    if (priority <= highest || !bag.CanAdd(item.Id)) continue;
                    best = item;
                    highest = priority;
                }
                if (!best || player.TradeForBot(BaseShop.Buy, best.Id) != TradeResult.Bought) break;
                Purchases++;
                if (Plan.IsCounterPurchase(best)) CounterPurchases++;
                if (best.EquipmentSlot != EquipmentSlot.None) EquipLoot();
            }
        }

        private float Priority(ItemDefinition item)
        {
            if (item.Consumable)
            {
                long count = bag.GetAmount(item.Id);
                return item.Consumable.Effect switch
                {
                    ConsumableEffect.Health when count == 0 => 90,
                    ConsumableEffect.Health when count == 1 => 38,
                    ConsumableEffect.Mana when count == 0 && Plan.Role == BotRole.Battlemage => 40,
                    ConsumableEffect.Stamina when count == 0 && Plan.Role != BotRole.Battlemage => 40,
                    _ => 0
                };
            }
            if (item.Deployable)
                return item.Deployable.Kind == Plan.Tactic && bag.GetAmount(item.Id) == 0 ? 56 : 0;
            if (item.EquipmentSlot == EquipmentSlot.None || bag.GetAmount(item.Id) != 0) return 0;
            var slot = gear.PreferredSlot(item);
            float gain = Upgrade(item, slot);
            if (gain <= 0) return 0;
            float priority = slot == EquipmentSlot.MainHand ? 115 : item.IsQuiver ? 105 :
                slot == EquipmentSlot.Chest ? 66 : slot == EquipmentSlot.OffHand ? 60 : 20;
            return priority + Mathf.Min(18, gain * .5f) - BaseShop.Price(item) * .025f;
        }

        private float Upgrade(ItemDefinition item, EquipmentSlot slot)
        {
            var current = gear.GetItem(slot);
            if (current == item || gear.HandConflict(slot, item) != null) return 0;
            float gain = Plan.Score(item) - Plan.Score(current);
            if (gain <= (current ? 3 : 0)) return 0;
            foreach (var requirement in item.EquipmentRequirements)
                if (!gear.TryGetRequirementValue(requirement.Stat, out float value) || value < requirement.MinimumValue)
                    return 0;
            return gain;
        }

        private void EquipLoot()
        {
            for (int i = 0; i < bag.SlotCount; i++)
            {
                var source = bag.GetSlot(i);
                if (source.IsEmpty || !bag.TryResolveItem(source.ItemId, out var item) ||
                    item.EquipmentSlot == EquipmentSlot.None) continue;
                var slot = gear.PreferredSlot(item);
                if (Upgrade(item, slot) > 0) gear.TryEquip(i, slot, out _);
            }
        }

        private void SellSurplus()
        {
            for (int i = 0; i < bag.SlotCount; i++)
            {
                var slot = bag.GetSlot(i);
                if (slot.IsEmpty || !bag.TryResolveItem(slot.ItemId, out var item) ||
                    item.EquipmentSlot == EquipmentSlot.None || item.Rarity > ItemRarity.Uncommon ||
                    item.Enchantment != 0) continue;
                var current = gear.GetItem(gear.PreferredSlot(item));
                // Keep future upgrades even when their stat requirement isn't met yet.
                if (Plan.Score(item) > 0 && (!current || Plan.Score(item) > Plan.Score(current))) continue;
                if (player.TradeForBot(i, item.Id) == TradeResult.Sold) Sales++;
            }
        }
    }
}
