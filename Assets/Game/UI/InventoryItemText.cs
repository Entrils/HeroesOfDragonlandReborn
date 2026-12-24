using HeroesOfDragonland.Player;
using System.Text;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.Items;

namespace HeroesOfDragonland.UI
{
    public static class InventoryItemText
    {
        internal static string Heading(ItemDefinition item)
            => item.DisplayName + System.Environment.NewLine + item.Rarity + " | " + item.Category + System.Environment.NewLine;

        public static string Describe(ItemDefinition item, int quantity, Equipment equipment, out bool requirementsMet, bool includeHeading = true)
        {
            requirementsMet = true;
            if (item == null) return "Empty slot";
            var text = new StringBuilder();
            if (includeHeading) text.Append(Heading(item));
            text.AppendLine("Quantity: " + quantity).AppendLine(item.Description);
            if (item.EquipmentSlot != EquipmentSlot.None) text.AppendLine("Slot: " + item.EquipmentSlot);
            text.AppendLine("Weight: " + item.Weight.ToString("0.##"));
            if (equipment != null) text.AppendLine("Equipped weight: " + equipment.TotalWeight.ToString("0.##") + " (" + equipment.WeightClass + ")");
            if (item.Weapon != null)
            {
                var weapon = item.Weapon;
                text.AppendLine().AppendLine(weapon.Archetype.ToString())
                    .AppendLine("Base damage: " + weapon.BaseDamage.ToString("0.##"))
                    .AppendLine("Stamina: " + weapon.StaminaCost.ToString("0.##"))
                    .AppendLine("Attack speed: " + weapon.AttackSpeed.ToString("0.##") + "x")
                    .AppendLine("Reach: " + weapon.Range.ToString("0.##") + " m");
            }
            text.AppendLine().AppendLine("Requirements (base + allocated):");
            if (item.EquipmentRequirements.Count == 0) text.AppendLine("None");
            foreach (var requirement in item.EquipmentRequirements)
            {
                float current = 0;
                bool known = equipment != null && equipment.TryGetRequirementValue(requirement.Stat, out current);
                bool met = known && current >= requirement.MinimumValue;
                requirementsMet &= met;
                text.Append(met ? "OK  " : "MISSING  ").Append(requirement.Stat).Append(": ")
                    .Append(known ? current.ToString("0.##") : "unknown").Append(" / ").Append(requirement.MinimumValue.ToString("0.##"));
                if (!met && known) text.Append(" (need +").Append((requirement.MinimumValue - current).ToString("0.##")).Append(')');
                text.AppendLine();
            }
            if (item.StatModifiers.Count > 0)
            {
                text.AppendLine().AppendLine("Effects when equipped:");
                foreach (var modifier in item.StatModifiers)
                {
                    float value = modifier.Operation == StatModifierOperation.AdditivePercent ? modifier.Value * 100 : modifier.Value;
                    text.Append(modifier.Stat == ItemStat.Armor ? "Physical defense" : modifier.Stat.ToString()).Append(' ').Append(value >= 0 ? "+" : "").Append(value.ToString("0.##"))
                        .AppendLine(modifier.Operation == StatModifierOperation.AdditivePercent ? "%" : "");
                }
            }
            if (item.Category == ItemCategory.Consumable) text.AppendLine().AppendLine("Choose a quick slot with [ or ], then assign this item with F6.");
            if (item.Category == ItemCategory.Deployable)
                text.AppendLine().AppendLine($"Assign with {PlayerBindings.Hint(PlayerControl.AssignSlot)}. Close the bag, aim at nearby ground and press {PlayerBindings.Hint(PlayerControl.UseSlot)}.");
            return text.ToString();
        }
    }
}
