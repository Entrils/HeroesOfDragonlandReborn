using System;
using System.Collections.Generic;
using HeroesOfDragonland.Items;
using UnityEngine;

namespace HeroesOfDragonland.UI
{
    public sealed partial class InventoryEquipmentPresenter
    {
        private readonly HashSet<string> favorites = new();
        private readonly HashSet<string> fresh = new();
        private readonly List<int> visible = new();
        private readonly ItemDefinition[] items = new ItemDefinition[InventorySystem.InventoryState.MaximumSlots];
        private int lastLanguage = -1;

        private void OnLoot(ItemDefinition item, int amount, bool first)
        {
            fresh.Add(item.Id);
            dirty = true;
        }

        private void OnBrowserChanged()
        {
            confirmSaleUntil = 0;
            confirmDiscardUntil = 0;
            if (view.Category == 8 && !fresh.Contains(selectedId)) ClearSelection();
            feedback = "";
            Invalidate();
        }

        internal void ToggleFavorite()
        {
            if (!view.IsOpen || selectedIndex < 0 || SelectedItem(out _) == null) return;
            if (!favorites.Add(selectedId)) favorites.Remove(selectedId);
            confirmSaleUntil = 0;
            confirmDiscardUntil = 0;
            feedback = "";
            Refresh();
        }

        private void QuickAssign(int index)
        {
            SelectInventory(index);
            AssignSelectedToQuickSlot();
        }

        private static int Group(ItemDefinition item)
        {
            if (item.EquipmentSlot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2) return 3;
            if (item.EquipmentSlot is EquipmentSlot.MainHand or EquipmentSlot.OffHand) return 1;
            return item.Category switch
            {
                ItemCategory.Weapon => 1,
                ItemCategory.Armor => 2,
                ItemCategory.Consumable => 4,
                ItemCategory.Deployable => 5,
                _ => 6
            };
        }

        private void RefreshBrowser()
        {
            string query = view.Query;
            int category = view.Category;
            int sorting = view.Sorting;
            visible.Clear();
            for (int i = 0; i < inventory.SlotCount; i++)
            {
                var slot = inventory.GetSlot(i);
                inventory.TryResolveItem(slot.ItemId, out var item);
                items[i] = item;
                bool saved = item != null && favorites.Contains(item.Id);
                bool unread = item != null && fresh.Contains(item.Id);
                view.MarkSlot(i, saved, unread);
                if (item == null)
                {
                    if (category <= 0 && query.Length == 0) visible.Add(i);
                    continue;
                }
                if (category == 7 ? !saved : category == 8 ? !unread && selectedIndex != i : category > 0 && category != Group(item)) continue;
                if (query.Length > 0 && RelicText.Name(item).IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                visible.Add(i);
            }
            if (sorting > 0) visible.Sort((i, j) =>
            {
                var a = items[i];
                var b = items[j];
                if (a == null || b == null) return a == b ? i.CompareTo(j) : a == null ? 1 : -1;
                int delta = sorting switch
                {
                    1 => b.Rarity.CompareTo(a.Rarity),
                    2 => Group(a).CompareTo(Group(b)),
                    3 => b.Weight.CompareTo(a.Weight),
                    4 => Value(b, ItemStat.AttackDamage).CompareTo(Value(a, ItemStat.AttackDamage)),
                    5 => Value(b, ItemStat.Armor).CompareTo(Value(a, ItemStat.Armor)),
                    6 => Value(b, ItemStat.MagicalDefense).CompareTo(Value(a, ItemStat.MagicalDefense)),
                    7 => Value(b, ItemStat.MaxHealth).CompareTo(Value(a, ItemStat.MaxHealth)),
                    _ => string.Compare(RelicText.Name(a), RelicText.Name(b), StringComparison.CurrentCultureIgnoreCase)
                };
                return delta != 0 ? delta : i.CompareTo(j);
            });
            if (selectedIndex >= 0 && !visible.Contains(selectedIndex)) ClearSelection();
            view.ShowBagOrder(visible);
        }

        private static float Value(ItemDefinition item, ItemStat stat)
        {
            float flat = stat == ItemStat.AttackDamage ? item.Weapon?.BaseDamage ?? 0 : 0;
            float percent = 0;
            foreach (var bonus in item.StatModifiers)
                if (bonus.Stat == stat)
                {
                    if (bonus.Operation == StatModifierOperation.Flat) flat += bonus.Value;
                    else percent += bonus.Value;
                }
            return flat * (1 + percent);
        }
    }
}
