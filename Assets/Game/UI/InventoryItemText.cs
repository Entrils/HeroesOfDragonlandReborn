using HeroesOfDragonland.Player;
using HeroesOfDragonland.Combat;
using System.Text;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.Items;

namespace HeroesOfDragonland.UI
{
    public static class InventoryItemText
    {
        internal static string Category(ItemDefinition item)
            => item.IsQuiver ? L.Tr("Secondary weapon") : L.Tr(item.Category.ToString());

        internal static string Heading(ItemDefinition item, bool localized = true)
            => !localized ? item.DisplayName + System.Environment.NewLine + item.Rarity + " | " + item.Category + System.Environment.NewLine
                : RelicText.Name(item) + System.Environment.NewLine + L.Tr(item.Rarity.ToString()) + " | " + Category(item) + System.Environment.NewLine;

        public static string Describe(ItemDefinition item, int quantity, Equipment equipment, out bool requirementsMet, bool includeHeading = true, bool localized = false)
        {
            string Translate(string value) => localized ? L.Tr(value) : value;
            string Format(string value, params object[] args) => localized ? L.Format(value, args) : string.Format(value, args);
            requirementsMet = true;
            if (item == null) return Translate("Empty slot");
            var text = new StringBuilder();
            if (includeHeading) text.Append(Heading(item, localized));
            bool showRelic = localized && !includeHeading && item.IsArsenal;
            if (showRelic)
            {
                RelicText.Append(text, item, equipment);
                if (text.Length != 0) text.AppendLine();
            }
            text.AppendLine(Translate("Quantity") + ": " + quantity).AppendLine(Translate(item.Description));
            if (item.Deployable && item.Deployable.Kind == TacticalKind.ScoutTotem)
                text.AppendLine(Translate(L.Source("Reveals enemies in brush. Walls and smoke block sight.")));
            var art = WeaponArts.Describe(item);
            if (localized && art.Art != WeaponArt.None)
                text.AppendLine(WeaponArtText.Description(art));
            if (item.EquipmentSlot != EquipmentSlot.None)
            {
                string slot = item.IsBow ? "Left hand" : item.IsQuiver ? "Right hand" :
                    item.EquipmentSlot == EquipmentSlot.Ring1 ? "Ring" : item.EquipmentSlot.ToString();
                text.AppendLine(Translate("Slot") + ": " + Translate(slot));
            }
            text.AppendLine(Translate("Weight") + ": " + item.Weight.ToString("0.##"));
            if (equipment != null) text.AppendLine(Translate("Equipped weight") + ": " + equipment.TotalWeight.ToString("0.##") + " (" + Translate(equipment.WeightClass.ToString()) + ")");
            if (item.Weapon != null)
            {
                var weapon = item.Weapon;
                text.AppendLine().AppendLine(Translate(weapon.Archetype.ToString()))
                    .AppendLine(Translate("Base damage") + ": " + weapon.BaseDamage.ToString("0.##"))
                    .AppendLine(Translate("Stamina") + ": " + weapon.StaminaCost.ToString("0.##"))
                    .AppendLine(Translate("Attack speed") + ": " + weapon.AttackSpeed.ToString("0.##") + "x")
                    .AppendLine(Translate("Reach") + ": " + weapon.Range.ToString("0.##") + " m");
            }
            text.AppendLine().AppendLine(Translate("Requirements (base + allocated):"));
            if (item.EquipmentRequirements.Count == 0) text.AppendLine(Translate("None"));
            foreach (var requirement in item.EquipmentRequirements)
            {
                float current = 0;
                bool known = equipment != null && equipment.TryGetRequirementValue(requirement.Stat, out current);
                bool met = known && current >= requirement.MinimumValue;
                requirementsMet &= met;
                text.Append(met ? "OK  " : Translate("MISSING") + "  ").Append(Translate(requirement.Stat.ToString())).Append(": ")
                    .Append(known ? current.ToString("0.##") : "unknown").Append(" / ").Append(requirement.MinimumValue.ToString("0.##"));
                if (!met && known) text.Append(" (").Append(Format("need +{0}", (requirement.MinimumValue - current).ToString("0.##"))).Append(')');
                text.AppendLine();
            }
            int modifiers = item.StatModifiers.Count - (showRelic && item.Enchantment != 0 ? 1 : 0);
            if (modifiers > 0)
            {
                text.AppendLine().AppendLine(Translate("Effects when equipped:"));
                for (int i = 0; i < modifiers; ++i)
                {
                    var modifier = item.StatModifiers[i];
                    float value = modifier.Operation == StatModifierOperation.AdditivePercent ? modifier.Value * 100 : modifier.Value;
                    text.Append(Translate(modifier.Stat == ItemStat.Armor ? "Physical defense" : modifier.Stat.ToString())).Append(' ').Append(value >= 0 ? "+" : "").Append(value.ToString("0.##"))
                        .AppendLine(modifier.Operation == StatModifierOperation.AdditivePercent ? "%" : "");
                }
            }
            if (item.Consumable?.Effect == ConsumableEffect.TowerScroll)
                text.AppendLine().AppendLine(Format(L.Source("Assign with {0}. Close the bag and press {1} to teleport."),
                    PlayerBindings.Hint(PlayerControl.AssignSlot), PlayerBindings.Hint(PlayerControl.UseSlot)));
            else if (item.Category == ItemCategory.Consumable) text.AppendLine().AppendLine(Format("Select a slot with {0} or {1} and assign with {2}.",
                PlayerBindings.Hint(PlayerControl.PreviousSlot), PlayerBindings.Hint(PlayerControl.NextSlot), PlayerBindings.Hint(PlayerControl.AssignSlot)));
            if (item.Category == ItemCategory.Deployable)
                text.AppendLine().AppendLine(Format("Assign with {0}. Close the bag, aim at nearby ground and press {1}.", PlayerBindings.Hint(PlayerControl.AssignSlot), PlayerBindings.Hint(PlayerControl.UseSlot)));
            return text.ToString();
        }
    }
}
