using System;
using UnityEngine;

namespace HeroesOfDragonland.Items
{
    public enum RelicPower { None, Fire, Frost, Rend, Storm, Drain, Mirror }
    public enum ArmorOrder { None, Vigil, Rime, Briar }

    // Only the six fitted armour pieces count. Jewellery, quivers and hands holding weapons are independent.
    public static class RelicRules
    {
        public const int EnchantmentCount = 5;
        public static ArmorOrder Order(ItemDefinition item)
        {
            if (!item || !item.IsArsenal) return ArmorOrder.None;
            return item.EquipmentSlot is EquipmentSlot.Head or EquipmentSlot.Chest or EquipmentSlot.Hands
                or EquipmentSlot.Shoulders or EquipmentSlot.Legs or EquipmentSlot.Boots
                ? (ArmorOrder)(1 + item.ArsenalOrder) : ArmorOrder.None;
        }

        public static RelicPower Power(ItemDefinition item)
        {
            if (!item || !item.IsArsenal || item.Rarity < ItemRarity.Rare) return RelicPower.None;
            if (item.IsQuiver) return RelicPower.None;
            if (item.EquipmentSlot == EquipmentSlot.OffHand) return RelicPower.Mirror;
            return item.Weapon?.Archetype switch
            {
                WeaponArchetype.Sword or WeaponArchetype.Greatsword => RelicPower.Fire,
                WeaponArchetype.Spear => RelicPower.Frost,
                WeaponArchetype.Greataxe => RelicPower.Rend,
                WeaponArchetype.Bow => RelicPower.Storm,
                WeaponArchetype.Staff => RelicPower.Drain,
                _ => RelicPower.None
            };
        }

        public static bool CanEnchant(ItemDefinition item) => item && item.IsArsenal
            && item.Rarity > ItemRarity.Common && item.Enchantment == 0 && item.MaximumStackSize == 1;

        // Preserve the existing 32-char Fusion identity. Catalog indexes every legal variant,
        // rejects collisions and never interprets arbitrary network bytes as stat values.
        internal static string VariantId(string original, int roll)
        {
            var bytes = Guid.ParseExact(original, "N").ToByteArray();
            bytes[0] ^= 0xAD;
            bytes[1] ^= 0x73;
            bytes[15] ^= (byte)roll;
            return new Guid(bytes).ToString("N");
        }

        internal static string DropId(ItemDefinition item, System.Random rng)
            => CanEnchant(item) ? VariantId(item.Id, rng.Next(1, EnchantmentCount + 1)) : item.Id;

        public static ItemStatModifier Enchantment(int roll, ItemRarity tier)
        {
            int rank = (int)tier;
            return roll switch
            {
                1 => new ItemStatModifier(ItemStat.MaxHealth, 3 + 2 * rank),
                2 => new ItemStatModifier(ItemStat.MaxStamina, 2 + 2 * rank),
                3 => new ItemStatModifier(ItemStat.MaxMana, 4 + 2 * rank),
                4 => new ItemStatModifier(ItemStat.Armor, 1 + rank),
                5 => new ItemStatModifier(ItemStat.AttackDamage, 1 + rank / 2),
                _ => throw new ArgumentOutOfRangeException(nameof(roll))
            };
        }

        public static ItemStatModifier Bonus(ArmorOrder order, int threshold)
            => (order, threshold) switch
            {
                (ArmorOrder.Vigil, 2) => new ItemStatModifier(ItemStat.Armor, 5),
                (ArmorOrder.Vigil, 4) => new ItemStatModifier(ItemStat.MaxHealth, 20),
                (ArmorOrder.Rime, 2) => new ItemStatModifier(ItemStat.MaxStamina, 15),
                (ArmorOrder.Rime, 4) => new ItemStatModifier(ItemStat.AttackDamage, 4),
                (ArmorOrder.Briar, 2) => new ItemStatModifier(ItemStat.MaxMana, 18),
                (ArmorOrder.Briar, 4) => new ItemStatModifier(ItemStat.MagicalDefense, 10),
                _ => throw new ArgumentOutOfRangeException(nameof(threshold))
            };
    }
}
