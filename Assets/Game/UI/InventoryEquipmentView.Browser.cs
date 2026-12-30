using System;
using System.Collections.Generic;
using HeroesOfDragonland.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    public sealed partial class InventoryEquipmentView
    {
        private VisualElement gear, chestColumn, chestGrid;
        private TextField search;
        private DropdownField category, sorting;
        private Label chestStatus, noMatches, windowTitle;
        private Button favorite, take, takeAll;
        private int quickNumber;
        private readonly List<ItemButton> chestButtons = new();
        internal event Action BrowserChanged, FavoriteRequested, TakeRequested, TakeAllRequested;
        internal event Action<int> ChestSelected, QuickAssignSlot;
        internal string Query => search.value.Trim();
        internal int Category => category.index;
        internal int Sorting => sorting.index;
        internal bool Typing => search?.panel?.focusController?.focusedElement is VisualElement focused
            && (focused == search || search.Contains(focused) || focused == shopSearch || shopSearch.Contains(focused));

        private static Button ActionButton(VisualElement parent, Action action)
        {
            var button = new Button(action);
            HudGlass.Gloss(button);
            button.AddToClassList("dl-action");
            parent.Add(button);
            return button;
        }

        private void BuildBrowser()
        {
            var tools = new VisualElement { name = "BagTools" };
            tools.style.flexDirection = FlexDirection.Row;
            tools.style.alignItems = Align.Center;
            tools.style.marginBottom = 8;
            tools.style.flexShrink = 0;
            window.Add(tools);
            var label = L.Label("Search bag");
            label.style.color = HudMetalwork.Brass;
            tools.Add(label);
            search = new TextField { name = "BagSearch", maxLength = 60, value = "" };
            search.style.flexGrow = 1;
            search.style.minWidth = 72;
            search.style.flexBasis = 0;
            search.RegisterValueChangedCallback(_ => BrowserChanged?.Invoke());
            tools.Add(search);
            category = Choices(tools, "BagCategory", () => BrowserChanged?.Invoke(), L.Source("All items"), L.Source("Weapons & off-hand"), L.Source("Armor"),
                L.Source("Ring"), L.Source("Consumable"), L.Source("Tactical items"), L.Source("Misc"),
                L.Source("Favorites"), L.Source("NEW"));
            sorting = Choices(tools, "BagSort", () => BrowserChanged?.Invoke(), L.Source("Slot order"), L.Source("Rarity"), L.Source("Item type"),
                L.Source("Weight"), L.Source("Attack damage"), L.Source("Physical defense"),
                L.Source("MagicalDefense"), L.Source("MaxHealth"), L.Source("Name"));
            var reset = ActionButton(tools, ResetBrowser);
            L.Bind(reset, L.Source("Reset filters"));
        }

        private static DropdownField Choices(VisualElement tools, string id, Action changed, params string[] labels)
        {
            var field = new DropdownField { name = id };
            field.style.width = Length.Percent(21);
            field.style.minWidth = 0;
            field.style.marginRight = 6;
            tools.Add(field);
            L.Watch(field, () =>
            {
                int current = Math.Max(0, field.index);
                var translated = new List<string>();
                foreach (string key in labels) translated.Add(L.Tr(key));
                field.choices = translated;
                field.SetValueWithoutNotify(translated[current]);
            });
            field.RegisterValueChangedCallback(_ => changed());
            return field;
        }

        internal void ResetBrowser()
        {
            search.SetValueWithoutNotify("");
            category.SetValueWithoutNotify(category.choices[0]);
            sorting.SetValueWithoutNotify(sorting.choices[0]);
            BrowserChanged?.Invoke();
        }

        internal void ShowBagOrder(List<int> order)
        {
            // Reorder only visual children. Every button keeps its real network index.
            for (int i = 0; i < inventorySlots.Count; i++)
                inventorySlots[i].style.display = order.Contains(i) ? DisplayStyle.Flex : DisplayStyle.None;
            for (int i = 0; i < order.Count; i++)
            {
                var button = inventorySlots[order[i]];
                if (grid[i] != button) grid.Insert(i, button);
            }
            noMatches.style.display = order.Count == 0 && inventorySlots.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        internal void MarkSlot(int index, bool saved, bool fresh) => inventorySlots[index].Mark(saved, fresh);

        internal void SetItemActions(bool inBag, bool worn, bool equippable, bool saved, int quickSlot)
        {
            quickNumber = quickSlot;
            favorite.style.display = inBag ? DisplayStyle.Flex : DisplayStyle.None;
            favorite.text = saved ? L.Tr("★ Remove favorite") : L.Tr("☆ Add favorite");
            equip.style.display = inBag && equippable ? DisplayStyle.Flex : DisplayStyle.None;
            unequip.style.display = worn ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void BuildChest(VisualElement columns)
        {
            chestButtons.Clear();
            noMatches = L.Label("No matching items");
            noMatches.style.display = DisplayStyle.None;
            grid.parent.Add(noMatches);
            chestColumn = Column(columns, L.Source("PERSONAL LOOT"), 40);
            chestStatus = new Label();
            chestStatus.style.color = HudMetalwork.Brass;
            chestStatus.style.whiteSpace = WhiteSpace.Normal;
            chestStatus.style.marginBottom = 8;
            chestColumn.Add(chestStatus);
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            chestColumn.Add(scroll);
            chestGrid = new VisualElement { name = "ChestSlots" };
            chestGrid.style.flexDirection = FlexDirection.Row;
            chestGrid.style.flexWrap = Wrap.Wrap;
            scroll.Add(chestGrid);
            var hint = L.Label("Select a stack to compare it. Double-click to take it.");
            hint.style.whiteSpace = WhiteSpace.Normal;
            hint.style.marginBottom = 6;
            chestColumn.Add(hint);
            take = ActionButton(chestColumn, () => TakeRequested?.Invoke());
            take.name = "TakeStack";
            L.Bind(take, L.Source("Take selected"));
            takeAll = ActionButton(chestColumn, () => TakeAllRequested?.Invoke());
            takeAll.name = "TakeAll";
            L.Bind(takeAll, L.Source("Take all"));
            SetChest(false, 0, false, false);
        }

        internal void SetChest(bool open, int count, bool selected, bool enabled, int seconds = 0)
        {
            if (windowTitle != null) windowTitle.text = open ? L.Tr("Inventory & chest") : L.Tr("Inventory & equipment");
            gear.style.display = open ? DisplayStyle.None : DisplayStyle.Flex;
            chestColumn.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (!open) return;
            chestStatus.text = count == 0 ? L.Tr("Opening chest…") : L.Format("Stacks remaining: {0}", count);
            if (seconds > 0) chestStatus.text += "   ·   " + L.Format("Disappears in {0}s", seconds);
            take.SetEnabled(enabled && selected);
            takeAll.SetEnabled(enabled && count > 0);
            if (chestButtons.Count == count) return;
            HideTooltip();
            chestGrid.Clear();
            chestButtons.Clear();
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var button = new ItemButton(() => ChestSelected?.Invoke(index), EquipmentSlot.None);
                button.name = "ChestSlot" + i;
                button.style.width = Length.Percent(31);
                button.style.height = 86;
                button.style.marginRight = Length.Percent(1);
                button.style.marginBottom = 6;
                button.RegisterCallback<ClickEvent>(e =>
                {
                    if (e.clickCount != 2 || e.button != 0) return;
                    ChestSelected?.Invoke(index);
                    TakeRequested?.Invoke();
                });
                AttachTooltip(button);
                chestGrid.Add(button);
                chestButtons.Add(button);
            }
        }

        internal void SetChestSlot(int index, ItemDefinition item, int amount, bool selected, string description)
            => chestButtons[index].Set(item, amount, "", selected, description);
    }
}
