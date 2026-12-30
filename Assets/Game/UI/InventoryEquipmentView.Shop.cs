using System;
using System.Collections.Generic;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    public sealed partial class InventoryEquipmentView
    {
        private VisualElement shopColumn;
        private TextField shopSearch;
        private DropdownField shopGroup;
        private Label shopWallet;
        private ScrollView offers;
        private Button shopToggle, trade;
        private readonly List<(ItemDefinition item, Button row, Label cost)> prices = new();
        internal event Action ShopRequested, StockChanged, TradeRequested;
        internal event Action<ItemDefinition> OfferSelected;
        internal string StockQuery => shopSearch.value.Trim();
        internal int ShopGroup => shopGroup.index;

        private void BuildShopToggle(VisualElement header)
        {
            shopToggle = ActionButton(header, () => ShopRequested?.Invoke());
            shopToggle.name = "ShopToggle";
            shopToggle.style.display = DisplayStyle.None;
        }

        private void BuildShop(VisualElement columns)
        {
            shopColumn = Column(columns, L.Source("Base shop"), 40);
            shopColumn.style.display = DisplayStyle.None;
            shopWallet = new Label { name = "ShopGold" };
            shopWallet.style.color = HudMetalwork.Brass;
            shopWallet.style.unityFontStyleAndWeight = FontStyle.Bold;
            shopWallet.style.position = Position.Absolute;
            shopWallet.style.right = 14;
            shopWallet.style.top = 0;
            shopColumn.Add(shopWallet);
            var filters = new VisualElement();
            filters.style.flexDirection = FlexDirection.Row;
            filters.style.marginBottom = 6;
            shopColumn.Add(filters);
            shopGroup = Choices(filters, "ShopGroup", () => StockChanged?.Invoke(), L.Source("All items"),
                L.Source("Weapons & off-hand"), L.Source("Armor"), L.Source("Ring"), L.Source("Consumable"), L.Source("Tactical items"));
            shopGroup.style.width = Length.Percent(48);
            shopSearch = new TextField { name = "ShopSearch", maxLength = 60, value = "" };
            shopSearch.style.flexGrow = 1;
            shopSearch.style.flexBasis = 0;
            shopSearch.style.minWidth = 0;
            var hint = L.Label("Search shop");
            hint.pickingMode = PickingMode.Ignore;
            hint.style.position = Position.Absolute;
            hint.style.right = 8;
            hint.style.alignSelf = Align.Center;
            hint.style.opacity = .66f;
            shopSearch.Add(hint);
            shopSearch.RegisterValueChangedCallback(evt =>
                hint.style.display = string.IsNullOrEmpty(evt.newValue) ? DisplayStyle.Flex : DisplayStyle.None);
            shopSearch.RegisterValueChangedCallback(_ => StockChanged?.Invoke());
            filters.Add(shopSearch);
            offers = new ScrollView(ScrollViewMode.Vertical) { name = "ShopOffers" };
            offers.style.flexGrow = 1;
            offers.style.minHeight = 0;
            shopColumn.Add(offers);
        }

        internal void ResetStock()
        {
            shopSearch.value = "";
            shopGroup.SetValueWithoutNotify(shopGroup.choices[0]);
        }

        internal void SetShop(bool available, bool open)
        {
            shopToggle.style.display = available ? DisplayStyle.Flex : DisplayStyle.None;
            shopToggle.text = open ? L.Tr("EQUIPMENT") : L.Tr("Base shop") + "  [" + PlayerBindings.Hint(PlayerControl.Shop) + "]";
            shopColumn.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            trade.style.display = DisplayStyle.None;
            if (!open) return;
            gear.style.display = DisplayStyle.None;
            windowTitle.text = L.Tr("Inventory & shop");
        }

        internal void BuildStock(List<ItemDefinition> stock)
        {
            offers.Clear();
            offers.scrollOffset = Vector2.zero;
            prices.Clear();
            if (stock.Count == 0) offers.Add(L.Label("No matching items"));
            foreach (var item in stock)
            {
                var row = new Button(() => OfferSelected?.Invoke(item)) { name = "Offer" + item.Id };
                row.AddToClassList("forge-slot");
                HudGlass.Gloss(row);
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.flexShrink = 0;
                row.style.minHeight = 52;
                row.style.marginBottom = 4;
                row.style.borderLeftWidth = 3;
                row.style.borderLeftColor = RarityColor(item.Rarity);
                var icon = ForgeIcons.Create(42);
                ForgeIcons.Item(icon, item);
                HudGlass.Round(icon, 9);
                row.Add(icon);
                var title = new Label(RelicText.Name(item)) { pickingMode = PickingMode.Ignore };
                title.style.color = RarityColor(item.Rarity);
                title.style.flexGrow = title.style.flexShrink = 1;
                title.style.minWidth = 0;
                title.style.marginLeft = 8;
                title.style.whiteSpace = WhiteSpace.Normal;
                row.Add(title);
                var cost = new Label(BaseShop.Price(item).ToString()) { pickingMode = PickingMode.Ignore };
                cost.style.unityFontStyleAndWeight = FontStyle.Bold;
                cost.style.marginRight = 6;
                cost.style.flexShrink = 0;
                row.Add(cost);
                offers.Add(row);
                prices.Add((item, row, cost));
            }
        }

        internal void SetShopBalance(int balance, ItemDefinition selected)
        {
            shopWallet.text = L.Tr("Gold") + "   " + balance;
            foreach (var (item, row, cost) in prices)
            {
                row.EnableInClassList("forge-picked", selected == item);
                cost.style.color = balance >= BaseShop.Price(item) ? HudMetalwork.Brass : new Color(1, .52f, .4f);
            }
        }

        internal void SetTrade(bool buying, int price, bool enabled, bool confirming)
        {
            trade.style.display = DisplayStyle.Flex;
            trade.text = buying ? L.Format("Buy  ·  {0}", price)
                : confirming ? L.Format("Confirm sale  ·  +{0}", price) : L.Format("Sell one  ·  +{0}", price);
            trade.SetEnabled(enabled);
        }
    }
}
