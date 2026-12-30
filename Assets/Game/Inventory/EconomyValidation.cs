#if UNITY_EDITOR
using System;
using System.Linq;
using System.Text;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.World.Camps;
using UnityEditor;
using UnityEngine;

namespace HeroesOfDragonland.InventorySystem
{
    public static class EconomyValidation
    {
        private const int Samples = 512;

        [MenuItem("Heroes of Dragonland/Battlefield/Validate M118 Economy")]
        public static void Run() => Debug.Log(Report());

        public static string Report()
        {
            const string root = "Assets/Game/Data/Battlefield/";
            var balance = AssetDatabase.LoadAssetAtPath<MatchBalanceConfig>(root + "MatchBalance.asset");
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>("Assets/Game/Data/Items/TestItemCatalog.asset");
            if (!balance.TryValidate(out var error) || !catalog.TryValidate(out error))
                throw new InvalidOperationException(error);
            var gold = balance.Gold;
            var defaults = new MatchGoldRules();
            Check(gold.Starting == defaults.Starting && gold.PlayerKill == defaults.PlayerKill
                && gold.PlayerAssist == defaults.PlayerAssist, "wallet defaults");
            var stock = catalog.Items.Where(BaseShop.Stocks).ToArray();
            Check(stock.Length == 119 && catalog.Items.Count == 301, "live catalog and stock");
            Check(BaseShop.Price(stock.Single(item => item.Consumable?.Effect == ConsumableEffect.TowerScroll)) == 40, "tower scroll");
            foreach (var item in stock)
            {
                int price = BaseShop.Price(item);
                Check(BaseShop.Resale(item) > 0 && BaseShop.Resale(item) < price, item.name);
                if (item.EquipmentSlot == EquipmentSlot.None) continue;
                if (item.Rarity == ItemRarity.Common)
                {
                    if (item.IsBow) price += BaseShop.Price(item.QuiverAt(0));
                    Check(price <= gold.Starting, "starting kit " + item.name);
                }
                else Check(price > gold.Starting && price <= gold.Starting + gold.PlayerKill,
                    "first upgrade " + item.name);
            }

            var output = new StringBuilder("M118 PASS. Mean resale per personal chest, M117 -> M118");
            foreach (CampDifficulty tier in Enum.GetValues(typeof(CampDifficulty)))
            {
                Check(balance.TryGetCamp(tier, out var camp) && gold.Camp(tier) == defaults.Camp(tier), tier.ToString());
                string tableName = new[] { "Low", "Medium", "High", "WardenReliquary" }[(int)tier];
                var table = AssetDatabase.LoadAssetAtPath<LootTable>(root + tableName + "Loot.asset");
                Check(table.TryValidate(catalog, out error), error);
                foreach (float time in new[] { 0f, balance.MidMatchStartsAtSeconds, balance.LateMatchStartsAtSeconds })
                {
                    if (balance.PhaseAt(time) < balance.PhaseAt(camp.FirstSpawnSeconds)) continue;
                    var random = new System.Random(118 + (int)tier);
                    long oldTotal = 0, total = 0;
                    for (int i = 0; i < Samples; i++)
                    {
                        Check(table.TryRoll(random, out var drops, out error, balance.LootWeight(time, tier), camp.LootDropCap), error);
                        foreach (var slot in drops)
                        {
                            Check(catalog.TryGet(slot.ItemId, out var item), "unknown drop");
                            oldTotal += (long)((item.Value > 0 ? item.Value : 20) / 2) * slot.Amount;
                            total += (long)BaseShop.Resale(item) * slot.Amount;
                        }
                    }
                    output.AppendLine().Append($"{tier} {balance.PhaseAt(time)} +{gold.Camp(tier)} gold, ")
                        .Append($"{oldTotal / (double)Samples:F1} -> {total / (double)Samples:F1}");
                }
            }
            return output.ToString();
        }

        private static void Check(bool success, string message)
        {
            if (!success) throw new InvalidOperationException("M118: " + message);
        }
    }
}
#endif
