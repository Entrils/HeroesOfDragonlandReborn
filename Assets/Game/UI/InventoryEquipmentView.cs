using HeroesOfDragonland.Player;
using System;
using System.Collections.Generic;
using HeroesOfDragonland.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    [DisallowMultipleComponent, RequireComponent(typeof(UIDocument))]
    public sealed partial class InventoryEquipmentView : MonoBehaviour
    {
        private VisualElement root, window, grid;
        private Button toggle, equip, unequip, consume, discard;
        private Label details, status, tooltip, capacity;
        private Image detailIcon;
        private Label detailName, detailType, comparison;
        private string detailText;
        private readonly List<ItemButton> inventorySlots = new();
        private readonly List<ItemButton> equipmentSlots = new();
        public event Action ToggleRequested;
        public event Action CloseRequested;
        public event Action<int> InventorySelected;
        public event Action<EquipmentSlot> EquipmentSelected;
        public event Action EquipRequested;
        public event Action UnequipRequested;
        public event Action DiscardRequested;
        public event Action AssignQuickItemRequested;
        public bool IsOpen => window != null && window.style.display.value != DisplayStyle.None;
        public bool EquipEnabled => equip != null && equip.enabledSelf;
        public bool UnequipEnabled => unequip != null && unequip.enabledSelf;
        public bool QuickAssignmentAvailable => consume != null && consume.style.display.value != DisplayStyle.None;
        public string DetailsText => detailText;
        public string StatusText => status?.text;
        public int DisplayedSlotCount => inventorySlots.Count;

        private UIDocument document;
        private VisualElement backdrop;
        private float originalOrder;
        private void OnEnable()
        {
            document = GetComponent<UIDocument>();
            originalOrder = document.sortingOrder;
            root = document.rootVisualElement;
            root.Clear(); inventorySlots.Clear(); equipmentSlots.Clear();
            root.pickingMode = PickingMode.Ignore;
            root.style.flexGrow = 1;
            root.style.alignItems = Align.Center; root.style.justifyContent = Justify.Center;
            root.style.fontSize = 16; root.style.color = Color.white;
            toggle = new Button(() => ToggleRequested?.Invoke()) { name = "InventoryShortcut" };
            HudMetalwork.StyleShortcut(toggle, true);
            root.Add(toggle);
            backdrop = HudMetalwork.WindowBackdrop(root);
            window = new VisualElement { name = "InventoryEquipmentWindow" };
            window.style.width = Length.Percent(94); window.style.maxWidth = 1280;
            window.style.height = Length.Percent(89); window.style.maxHeight = 820;
            HudMetalwork.StyleWindow(window, true);
            window.style.paddingLeft = window.style.paddingRight = 16;
            window.style.paddingTop = window.style.paddingBottom = 12;
            root.Add(window);
            var header = HudMetalwork.WindowHeader(L.Source("Inventory & equipment"));
            windowTitle = header.Q<Label>(className: "dl-window-title");
            BuildShopToggle(header);
            var close = new Button(() => CloseRequested?.Invoke()) { name = "Close" };
            L.Bind(close, L.Source("Close"));
            HudGlass.Gloss(close);
            close.AddToClassList("dl-action"); header.Add(close);
            window.Add(header);
            HudMetalwork.Inlay(window);
            BuildBrowser();
            var columns = new VisualElement(); columns.style.flexDirection = FlexDirection.Row; columns.style.flexGrow = 1; columns.style.minHeight = 0;
            window.Add(columns);
            var bag = Column(columns, L.Source("BAG"), 30);
            capacity = new Label(); bag.Add(capacity);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.flexGrow = 1;
            bag.Add(scroll);
            grid = new VisualElement(); grid.style.flexDirection = FlexDirection.Row; grid.style.flexWrap = Wrap.Wrap; scroll.Add(grid);
            gear = Column(columns, L.Source("EQUIPMENT"), 40);
            BuildChest(columns);
            BuildShop(columns);
            var portrait = new VisualElement { name = "EquipmentPortrait", pickingMode = PickingMode.Ignore };
            portrait.style.flexGrow = 1;
            portrait.style.minHeight = 0;
            portrait.style.backgroundColor = Color.black;
            var knight = new Image
            {
                image = Resources.Load<Texture2D>("Dragonland/ForgeKnight"),
                scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore
            };
            knight.StretchToParentSize();
            portrait.Add(knight);
            gear.Add(portrait);
            for (int i = 1; i <= EquipmentSlots.Count; i++)
            {
                var slot = (EquipmentSlot)i;
                var button = new ItemButton(() => EquipmentSelected?.Invoke(slot), slot);
                button.name = "Gear" + slot;
                button.style.position = Position.Absolute;
                bool left = slot is EquipmentSlot.Head or EquipmentSlot.MainHand or EquipmentSlot.Hands or EquipmentSlot.Legs or EquipmentSlot.Ring1;
                if (left) button.style.left = 12;
                else button.style.right = 12;
                button.style.top = Length.Percent(slot switch
                {
                    EquipmentSlot.Head or EquipmentSlot.Shoulders => 10,
                    EquipmentSlot.MainHand or EquipmentSlot.OffHand => 30,
                    EquipmentSlot.Hands or EquipmentSlot.Chest => 50,
                    EquipmentSlot.Legs or EquipmentSlot.Boots => 70,
                    _ => 90
                });
                button.style.translate = new Translate(0, Length.Percent(-50));
                button.Set(null, 0, slot.ToString(), false, "Empty " + slot);
                AttachTooltip(button); portrait.Add(button); equipmentSlots.Add(button);
            }
            portrait.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                float side = Mathf.Min(84, evt.newRect.width * .19f, evt.newRect.height * .174f);
                foreach (var slot in equipmentSlots) slot.style.width = slot.style.height = side;
            });
            var info = Column(columns, L.Source("ITEM DETAILS"), 30);
            var detailScroll = new ScrollView(ScrollViewMode.Vertical);
            detailScroll.style.flexGrow = 1;
            detailScroll.style.minHeight = 0;
            info.Add(detailScroll);
            detailIcon = ForgeIcons.Create(86);
            detailIcon.style.alignSelf = Align.Center;
            detailScroll.Add(detailIcon);
            detailName = new Label();
            detailName.style.fontSize = 21;
            detailName.style.unityFontStyleAndWeight = FontStyle.Bold;
            detailName.style.whiteSpace = WhiteSpace.Normal;
            detailName.style.unityTextAlign = TextAnchor.MiddleCenter;
            detailScroll.Add(detailName);
            detailType = new Label();
            detailType.style.unityTextAlign = TextAnchor.MiddleCenter;
            detailType.style.color = HudMetalwork.Brass;
            detailScroll.Add(detailType);
            HudMetalwork.Inlay(detailScroll);
            comparison = new Label { enableRichText = true };
            comparison.style.whiteSpace = WhiteSpace.Normal;
            comparison.style.color = HudMetalwork.Brass;
            comparison.style.marginBottom = 10;
            detailScroll.Add(comparison);
            details = new Label("Select an item.") { enableRichText = true }; details.style.whiteSpace = WhiteSpace.Normal; detailScroll.Add(details);
            trade = ActionButton(info, () => TradeRequested?.Invoke());
            trade.name = "Trade";
            trade.style.display = DisplayStyle.None;
            favorite = ActionButton(info, () => FavoriteRequested?.Invoke());
            equip = new Button(() => EquipRequested?.Invoke());
            L.Bind(equip, L.Source("Equip"));
            equip.style.height = 32; info.Add(equip);
            unequip = new Button(() => UnequipRequested?.Invoke());
            L.Bind(unequip, L.Source("Unequip"));
            unequip.style.height = 32; info.Add(unequip);
            consume = new Button { text = "Assign to quick slot [F6]" };
            consume.clicked += () => AssignQuickItemRequested?.Invoke();
            info.Add(consume);
            discard = new Button(() => DiscardRequested?.Invoke()) { text = L.Tr("Discard stack") };
            discard.style.display = DisplayStyle.None;
            info.Add(discard);
            foreach (var action in new[] { equip, unequip, consume, discard })
            {
                HudGlass.Gloss(action);
                action.AddToClassList("dl-action");
            }
            status = new Label(""); status.style.whiteSpace = WhiteSpace.Normal; status.style.minHeight = 40; status.style.marginTop = 10; window.Add(status);
            tooltip = new Label(); tooltip.pickingMode = PickingMode.Ignore;
            tooltip.style.position = Position.Absolute; tooltip.style.width = 300; tooltip.style.maxHeight = Length.Percent(85);
            tooltip.style.whiteSpace = WhiteSpace.Normal; tooltip.style.fontSize = 14;
            tooltip.style.backgroundColor = (Color)new Color32(20, 17, 15, 252);
            tooltip.style.color = (Color)new Color32(241, 225, 195, 255);
            tooltip.style.borderLeftWidth = 2;
            tooltip.style.borderLeftColor = HudMetalwork.Brass;
            tooltip.style.paddingLeft = tooltip.style.paddingRight = 12; tooltip.style.paddingTop = tooltip.style.paddingBottom = 10;
            root.Add(tooltip);
            SetAvailable(false); SetOpen(false); SetDetails("Select an item.", false, false, false);
        }
        private static VisualElement Column(VisualElement parent, string heading, float width)
        {
            var column = new VisualElement(); column.style.width = Length.Percent(width); column.style.paddingRight = 10; column.style.minHeight = 0;
            var label = L.Label(heading); label.style.unityFontStyleAndWeight = FontStyle.Bold; label.style.marginBottom = 8;
            label.AddToClassList("dl-section-title");
            column.Add(label); parent.Add(column); return column;
        }
        private void LateUpdate()
        {
            if (toggle != null) toggle.text = PlayerBindings.Hint(PlayerControl.Inventory);
            if (consume != null && consume.style.display.value != DisplayStyle.None)
                consume.text = L.Format("Slot {0} · Assign [{1}]", quickNumber, PlayerBindings.Hint(PlayerControl.AssignSlot));
        }

        private void AttachTooltip(ItemButton button)
        {
            button.RegisterCallback<PointerEnterEvent>(evt => { if (button.HasItem || equipmentSlots.Contains(button)) { tooltip.text = button.Description; tooltip.style.display = DisplayStyle.Flex; PositionTooltip(evt.position); } });
            button.RegisterCallback<PointerMoveEvent>(evt => PositionTooltip(evt.position));
            button.RegisterCallback<PointerLeaveEvent>(_ => HideTooltip());
        }
        private void PositionTooltip(Vector2 point)
        {
            point = root.WorldToLocal(point);
            tooltip.style.left = Mathf.Clamp(point.x + 18, 0, Mathf.Max(0, root.layout.width - 310));
            float height = float.IsNaN(tooltip.layout.height) ? 320 : tooltip.layout.height;
            tooltip.style.top = Mathf.Clamp(point.y + 16, 0, Mathf.Max(0, root.layout.height - height - 12));
        }
        public void HideTooltip() { if (tooltip != null) tooltip.style.display = DisplayStyle.None; }
        public void SetAvailable(bool value) { toggle.style.display = value ? DisplayStyle.Flex : DisplayStyle.None; if (!value) SetOpen(false); }
        public void SetOpen(bool value)
        {
            bool changed = IsOpen != value;
            document.sortingOrder = value ? Mathf.Max(100, originalOrder) : originalOrder;
            backdrop.style.display = window.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
            if (changed) HudGlass.RefreshUnderlay(transform.parent);
            toggle.tooltip = value ? "Close inventory" : "Inventory";
            HideTooltip();
        }
        public void SetSlotCount(int count)
        {
            if (inventorySlots.Count == count) return;
            inventorySlots.Clear(); grid.Clear();
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var button = new ItemButton(() => InventorySelected?.Invoke(index), EquipmentSlot.None) { name = "BagSlot" + i };
                button.RegisterCallback<ClickEvent>(e =>
                {
                    if (e.clickCount == 2 && e.button == 0) QuickAssignSlot?.Invoke(index);
                });
                button.style.width = Length.Percent(23); button.style.marginRight = Length.Percent(1); button.style.marginBottom = 5;
                button.style.height = 80; AttachTooltip(button); grid.Add(button); inventorySlots.Add(button);
            }
        }
        internal void SetCapacity(int used, int total)
        {
            capacity.text = total == 0 ? "" : L.Format("{0} / {1} slots used", used, total);
            capacity.style.color = total > 0 && used == total ? new Color(1, .77f, .34f) : Color.white;
        }
        internal void SetDiscard(bool visible, bool enabled, bool confirming)
        {
            discard.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            discard.SetEnabled(enabled);
            discard.text = confirming ? L.Tr("Confirm discard") : L.Tr("Discard stack");
        }
        public void SetInventorySlot(int index, ItemDefinition item, int amount, bool selected, string text)
            => inventorySlots[index].Set(item, amount, "Slot " + (index + 1), selected, text);
        public void SetEquipmentSlot(EquipmentSlot slot, ItemDefinition item, bool selected, string text, bool archery = false)
        {
            bool quiver = archery && slot == EquipmentSlot.OffHand;
            string label = quiver ? "Right hand" : archery && slot == EquipmentSlot.MainHand ? "Left hand" : slot.ToString();
            equipmentSlots[(int)slot - 1].Set(item, item != null ? 1 : 0, label, selected, text, quiver);
        }
        public void SetDetails(string text, bool canEquip, bool canUnequip, bool consumable, ItemDefinition item = null, string comparisonText = null)
        {
            ForgeIcons.Item(detailIcon, item);
            detailText = text;
            comparison.text = comparisonText ?? "";
            comparison.style.display = string.IsNullOrEmpty(comparisonText) ? DisplayStyle.None : DisplayStyle.Flex;
            detailName.style.display = detailType.style.display = item != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (item != null)
            {
                detailName.text = RelicText.Name(item);
                detailName.style.color = RarityColor(item.Rarity);
                detailType.text = L.Tr(item.Rarity.ToString()) + "   ·   " + InventoryItemText.Category(item);
                detailText = InventoryItemText.Heading(item) + text;
            }
            details.text = item == null ? L.Tr(text) : text;
            equip.SetEnabled(canEquip);
            unequip.SetEnabled(canUnequip);
            consume.style.display = consumable ? DisplayStyle.Flex : DisplayStyle.None;
        }
        public void SetStatus(string text) => status.text = L.Tr(text);

        private sealed class ItemButton : Button
        {
            private readonly Image image;
            private readonly PlaceholderIcon fallback;
            private readonly Label nameLabel, amountLabel;
            private readonly Label badge = new();
            private readonly EquipmentSlot slot;
            private bool IsGear => slot != EquipmentSlot.None;
            public string Description { get; private set; }
            public bool HasItem { get; private set; }
            public ItemButton(Action clicked, EquipmentSlot slot) : base(clicked)
            {
                this.slot = slot;
                AddToClassList("forge-slot");
                HudGlass.Gloss(this);
                style.alignItems = Align.Center;
                style.justifyContent = Justify.Center;
                style.paddingLeft = style.paddingRight = 3;
                style.flexDirection = FlexDirection.Column;
                var icon = new VisualElement();
                if (IsGear)
                {
                    icon.style.width = icon.style.height = Length.Percent(92);
                    style.marginTop = style.marginBottom = style.marginLeft = style.marginRight = 0;
                }
                else icon.style.width = icon.style.height = 62;
                icon.style.maxWidth = Length.Percent(100);
                icon.style.flexShrink = 0;
                HudGlass.Round(icon, 8);
                image = new Image { scaleMode = ScaleMode.ScaleToFit }; image.StretchToParentSize(); icon.Add(image);
                fallback = new PlaceholderIcon(); fallback.StretchToParentSize(); icon.Add(fallback); Add(icon);
                nameLabel = new Label(); nameLabel.style.fontSize = 13; nameLabel.style.whiteSpace = WhiteSpace.Normal; Add(nameLabel);
                amountLabel = new Label(); amountLabel.style.position = Position.Absolute; amountLabel.style.right = 3; amountLabel.style.bottom = 2; amountLabel.style.fontSize = 15;
                amountLabel.style.color = HudMetalwork.Brass; Add(amountLabel);
                if (!IsGear)
                {
                    badge.style.position = Position.Absolute;
                    badge.style.left = badge.style.top = 2;
                    badge.style.fontSize = 11;
                    badge.style.color = HudMetalwork.Brass;
                    badge.style.backgroundColor = HudMetalwork.Ink;
                    Add(badge);
                    Mark(false, false);
                }
                IgnoreChildren(this);
            }
            internal void Mark(bool saved, bool fresh)
            {
                badge.text = (saved ? "★ " : "") + (fresh ? L.Tr("NEW") : "");
                badge.style.display = saved || fresh ? DisplayStyle.Flex : DisplayStyle.None;
            }
            private static void IgnoreChildren(VisualElement element) { foreach (var child in element.Children()) { child.pickingMode = PickingMode.Ignore; IgnoreChildren(child); } }
            public void Set(ItemDefinition item, int amount, string emptyName, bool selected, string description, bool quiver = false)
            {
                HasItem = item != null; Description = description;
                bool illustrated = ForgeIcons.Item(image, item);
                if (IsGear && !HasItem) ForgeIcons.EmptySlot(image, slot, quiver);
                image.style.opacity = HasItem ? 1f : .52f;
                image.parent.style.display = HasItem || IsGear ? DisplayStyle.Flex : DisplayStyle.None;
                if (IsGear) Description = L.Tr(emptyName) + "\n" + (HasItem ? description : L.Tr("Empty slot"));
                fallback.style.display = item != null && !illustrated ? DisplayStyle.Flex : DisplayStyle.None;
                fallback.Item = item; fallback.MarkDirtyRepaint();
                nameLabel.text = HasItem ? RelicText.Name(item) : L.Tr(emptyName);
                nameLabel.style.display = !IsGear && HasItem && !illustrated ? DisplayStyle.Flex : DisplayStyle.None;
                amountLabel.text = HasItem && !IsGear && amount > 1 ? amount.ToString() : "";
                Color rarity = item != null ? RarityColor(item.Rarity) : new Color(.74f, .77f, .72f);
                StyleColor edge = selected ? HudGlass.Gold : item == null ? new StyleColor(StyleKeyword.Null) : rarity;
                style.borderLeftColor = style.borderRightColor = style.borderTopColor = style.borderBottomColor = edge;
                style.borderLeftWidth = style.borderRightWidth = style.borderTopWidth = style.borderBottomWidth = selected ? 2 : 1;
                EnableInClassList("forge-picked", selected);
                nameLabel.style.color = rarity;
            }
        }
        public static Color RarityColor(ItemRarity rarity) => rarity switch
        {
            ItemRarity.Uncommon => new Color(.4f, .9f, .5f), ItemRarity.Rare => new Color(.45f, .7f, 1),
            ItemRarity.Arcane => new Color(.32f, 1, .95f),
            ItemRarity.Mythic => new Color(.8f, .5f, 1), ItemRarity.Legendary => new Color(1, .7f, .25f), _ => new Color(.85f, .87f, .9f)
        };
        private sealed class PlaceholderIcon : VisualElement
        {
            public ItemDefinition Item;
            public PlaceholderIcon() => generateVisualContent += Draw;
            private void Draw(MeshGenerationContext context)
            {
                if (Item == null) return;
                var p = context.painter2D; p.strokeColor = RarityColor(Item.Rarity); p.fillColor = new Color(.2f, .3f, .42f); p.lineWidth = 2;
                p.BeginPath();
                if (Item.Category == ItemCategory.Consumable)
                { p.MoveTo(new Vector2(13, 3)); p.LineTo(new Vector2(21, 3)); p.LineTo(new Vector2(21, 11)); p.LineTo(new Vector2(28, 19)); p.LineTo(new Vector2(25, 30)); p.LineTo(new Vector2(9, 30)); p.LineTo(new Vector2(6, 19)); p.LineTo(new Vector2(13, 11)); }
                else if (Item.Category == ItemCategory.Weapon)
                { p.MoveTo(new Vector2(28, 3)); p.LineTo(new Vector2(26, 13)); p.LineTo(new Vector2(15, 24)); p.LineTo(new Vector2(10, 19)); }
                else if (Item.Category == ItemCategory.Armor)
                { p.MoveTo(new Vector2(7, 6)); p.LineTo(new Vector2(13, 3)); p.LineTo(new Vector2(21, 3)); p.LineTo(new Vector2(28, 6)); p.LineTo(new Vector2(25, 21)); p.LineTo(new Vector2(17, 31)); p.LineTo(new Vector2(9, 21)); }
                else { p.MoveTo(new Vector2(17, 3)); p.LineTo(new Vector2(30, 17)); p.LineTo(new Vector2(17, 31)); p.LineTo(new Vector2(4, 17)); }
                p.ClosePath(); p.Fill(); p.Stroke();
                if (Item.Category == ItemCategory.Weapon)
                { p.BeginPath(); p.MoveTo(new Vector2(6, 17)); p.LineTo(new Vector2(20, 29)); p.MoveTo(new Vector2(12, 23)); p.LineTo(new Vector2(5, 31)); p.Stroke(); }
            }
        }
    }
}
