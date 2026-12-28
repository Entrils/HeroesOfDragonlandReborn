using System.Text;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.Items;
using UnityEngine;

namespace HeroesOfDragonland.UI
{
    internal static class RelicText
    {
        private static readonly ItemStat[] compared = { ItemStat.AttackDamage, ItemStat.ArrowDamage,
            ItemStat.Armor, ItemStat.MagicalDefense, ItemStat.MaxHealth, ItemStat.MaxStamina, ItemStat.MaxMana,
            ItemStat.Strength, ItemStat.Dexterity, ItemStat.Intelligence, ItemStat.Vitality, ItemStat.Endurance, ItemStat.Mind };
        private static readonly EquipmentSlot[] armor = { EquipmentSlot.Head, EquipmentSlot.Shoulders,
            EquipmentSlot.Chest, EquipmentSlot.Hands, EquipmentSlot.Legs, EquipmentSlot.Boots };

        internal static string Name(ItemDefinition item)
        {
            string name = L.Tr(item.DisplayName);
            string rune = item.Enchantment switch
            {
                1 => L.Tr("Bloodstone"), 2 => L.Tr("Gale"), 3 => L.Tr("Moonwell"),
                4 => L.Tr("Ironbark"), 5 => L.Tr("Fang"), _ => ""
            };
            return rune.Length == 0 ? name : name + "  ·  " + rune;
        }

        private static string Stat(ItemStat stat) => L.Tr(stat == ItemStat.Armor ? "Physical defense" : stat.ToString());

        private static string Collection(ArmorOrder order) => order switch
        {
            ArmorOrder.Vigil => L.Tr("Last Vigil"),
            ArmorOrder.Rime => L.Tr("White Ash"),
            ArmorOrder.Briar => L.Tr("Thorn King"), _ => ""
        };

        internal static void Append(StringBuilder text, ItemDefinition item, Equipment gear)
        {
            if (item.Enchantment != 0)
            {
                var enchantment = RelicRules.Enchantment(item.Enchantment, item.Rarity);
                text.AppendLine(L.Tr("Enchantment") + "   " + Stat(enchantment.Stat) + " +" + enchantment.Value);
            }
            int rank = (int)item.Rarity;
            string power = RelicRules.Power(item) switch
            {
                RelicPower.Fire => L.Format("Emberbrand · Burn for {0} damage per second for 3 s.", rank + 1),
                RelicPower.Frost => L.Format("Winterbind · Three hits in 5 s freeze for {0:0.0} s.", .4f + .1f * rank),
                RelicPower.Rend => L.Format("Bloodletting · Three hits in 5 s deal {0} extra damage.", 10 + 5 * rank),
                RelicPower.Storm => L.Format("Stormcall · Lightning jumps to {0} nearby enemies within 5 m.", rank >= 4 ? 2 : 1),
                RelicPower.Drain => L.Format("Soul siphon · Staff strikes and spell hits heal for {0}% of damage.", 6 + 3 * rank),
                RelicPower.Mirror => L.Format("Mirror · Return {0}% of magic damage taken.", 10 + 5 * rank),
                _ => ""
            };
            if (power.Length > 0) text.AppendLine(power);
            if (item.IsArsenal && item.Rarity >= ItemRarity.Legendary)
                text.AppendLine(item.Rarity == ItemRarity.Arcane
                    ? L.Tr("Soul feast · Direct kills restore 12 HP and 15 mana. Does not stack.")
                    : L.Tr("Second wind · Direct kills restore 12 HP. Does not stack."));
            var order = RelicRules.Order(item);
            if (order == ArmorOrder.None) return;
            int count = gear != null ? gear.SetCount(order) : 0;
            if (text.Length > 0) text.AppendLine();
            text.AppendLine(Collection(order) + "    " + count + " / 6");
            foreach (var slot in armor)
            {
                bool worn = gear != null && RelicRules.Order(gear.GetItem(slot)) == order;
                text.Append(worn ? "<color=#96DEB0>◆ " : "<color=#ADA89F>◇ ")
                    .Append(L.Tr(slot.ToString())).Append("</color>  ");
            }
            text.AppendLine();
            for (int step = 2; step <= 6; step += 2)
            {
                if (count >= step) text.Append("<color=#96DEB0>");
                text.Append(count >= step ? "◆  " : "◇  ").Append(step).Append("    ");
                if (step < 6)
                {
                    var bonus = RelicRules.Bonus(order, step);
                    text.AppendLine(Stat(bonus.Stat) + " +" + bonus.Value);
                }
                else text.AppendLine(order switch
                {
                    ArmorOrder.Vigil => L.Tr("A successful block restores 4 HP."),
                    ArmorOrder.Rime => L.Tr("Direct hits restore 5 stamina. Once per weapon art."),
                    _ => L.Tr("Direct hits heal for 6% of damage.")
                });
                if (count >= step) text.Append("</color>");
            }
        }

        internal static string Compare(Equipment gear, ItemDefinition candidate)
        {
            if (!candidate || !gear || candidate.EquipmentSlot == EquipmentSlot.None) return "";
            var slot = gear.PreferredSlot(candidate);
            var old = gear.GetItem(slot);
            var text = new StringBuilder();
            text.Append(L.Tr("Replacing")).Append("   ").AppendLine(old ? Name(old) : L.Tr("Empty slot"));
            var oldOrder = RelicRules.Order(old);
            var nextOrder = RelicRules.Order(candidate);
            if (oldOrder != nextOrder)
            {
                if (oldOrder != ArmorOrder.None) ShowCount(oldOrder, -1);
                if (nextOrder != ArmorOrder.None) ShowCount(nextOrder, 1);
            }
            float current = gear.EquippedWeapon?.BaseDamage ?? 0;
            float next = slot == EquipmentSlot.MainHand ? candidate.Weapon?.BaseDamage ?? 0 : current;
            foreach (var stat in compared)
            {
                float before = gear.GetModifiedStat(stat, stat == ItemStat.AttackDamage ? current : 0);
                float after = gear.PreviewStat(stat, stat == ItemStat.AttackDamage ? next : 0, slot, candidate);
                Delta(Stat(stat), after - before);
            }
            if (candidate.Weapon && old && old.Weapon)
            {
                Delta(L.Tr("Attack speed"), candidate.Weapon.AttackSpeed - old.Weapon.AttackSpeed);
                Delta(L.Tr("Reach"), candidate.Weapon.Range - old.Weapon.Range);
                Delta(L.Tr("Stamina cost"), candidate.Weapon.StaminaCost - old.Weapon.StaminaCost, true);
            }
            Delta(L.Tr("Weight"), candidate.Weight - (old?.Weight ?? 0), true);
            return text.ToString().TrimEnd();

            void ShowCount(ArmorOrder order, int change)
            {
                int n = gear.SetCount(order);
                text.Append(change > 0 ? "<color=#96DEB0>" : "<color=#F39780>");
                text.Append(Collection(order)).Append("   ").Append(n).Append(" → ").Append(n + change).AppendLine(" / 6</color>");
            }
            void Delta(string label, float delta, bool lowerIsBetter = false)
            {
                if (Mathf.Abs(delta) < .005f) return;
                text.Append((delta > 0) != lowerIsBetter ? "<color=#96DEB0>" : "<color=#F39780>");
                text.Append(label).Append("   ").Append(delta.ToString("+0.##;-0.##")).AppendLine("</color>");
            }
        }
    }
}
