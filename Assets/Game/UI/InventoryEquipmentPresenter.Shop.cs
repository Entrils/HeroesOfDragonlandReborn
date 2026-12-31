using System;
using System.Collections.Generic;
using Fusion;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using UnityEngine;

namespace HeroesOfDragonland.UI
{
    public sealed partial class InventoryEquipmentPresenter
    {
        private readonly List<ItemDefinition> stock = new();
        private NetworkTestPlayer shopper;
        private ItemDefinition offer;
        private bool shopping, stockDirty, tradeWaiting, shopAvailable, towerAvailable;
        private int shopBalance, tradeRequest;
        private float confirmSaleUntil, tradeSentAt;

        private bool AtShop => offline != null ? offline.CanInteract && offline.AtBase : shopper != null && shopper.AtBaseShop;
        private int Balance => offline?.Gold ?? shopper.MatchGold;
        private bool HasWatchtower => offline?.HasWatchtower ?? shopper.HasWatchtower;

        private void BindShop(NetworkObject value)
        {
            if (shopper != null) shopper.TradeResolved -= OnTrade;
            shopper = value != null ? value.GetComponent<NetworkTestPlayer>() : null;
            if (shopper != null) shopper.TradeResolved += OnTrade;
            tradeWaiting = shopAvailable = false;
        }

        private void CheckShop()
        {
            if (tradeWaiting && Time.unscaledTime - tradeSentAt > 4)
            {
                tradeWaiting = false;
                feedback = L.Tr("No response yet. Check the current slots before retrying.");
                dirty = true;
            }
            if (!view.IsOpen) return;
            bool available = !Browsing && AtShop;
            if (available != shopAvailable) { shopAvailable = available; dirty = true; }
            if (!shopping) return;
            if (!available) { Close(); return; }
            if (shopBalance != Balance) dirty = true;
            if (towerAvailable != HasWatchtower)
            {
                if (offer?.Consumable?.Effect == ConsumableEffect.TowerScroll)
                {
                    ClearSelection();
                    feedback = L.Tr("Your watchtower is down.");
                }
                stockDirty = dirty = true;
            }
            if (confirmSaleUntil > 0 && Time.unscaledTime >= confirmSaleUntil)
            { confirmSaleUntil = 0; dirty = true; }
        }

        internal void ToggleShop()
        {
            if (Browsing || inputGate == null) return;
            if (!view.IsOpen && inputGate.IsBlocked &&
                (!skillsPanel || !skillsPanel.IsOpen || inputGate.HasBlockOtherThan<SessionSkillsPanel>())) return;
            if (shopping)
            {
                EndShop();
                Refresh();
                return;
            }
            if (!AtShop || RequestPending) return;
            ClearSelection();
            feedback = "";
            shopping = shopAvailable = stockDirty = true;
            view.ResetStock();
            view.ResetBrowser();
            Open();
        }

        private void EndShop()
        {
            if (!shopping) return;
            shopping = false;
            ClearSelection();
            feedback = "";
            view.HideTooltip();
        }

        private void FilterStock()
        {
            stockDirty = dirty = true;
            if (offer != null) ClearSelection();
            feedback = "";
        }

        internal void SelectOffer(ItemDefinition item)
        {
            if (!shopping || !stock.Contains(item)) return;
            ClearSelection();
            offer = item;
            feedback = "";
            Refresh();
        }

        private void RefreshShop(ItemDefinition item, bool saved, bool room, string block, ref string message)
        {
            bool available = !Browsing && AtShop;
            view.SetShop(available, shopping);
            if (!shopping || !available) return;
            shopBalance = Balance;
            if (stockDirty)
            {
                stockDirty = false;
                towerAvailable = HasWatchtower;
                stock.Clear();
                int group = view.ShopGroup;
                string query = view.StockQuery;
                foreach (var entry in inventory.Catalog.Items)
                    if (BaseShop.Stocks(entry) && (towerAvailable || entry.Consumable?.Effect != ConsumableEffect.TowerScroll)
                        && (group == 0 || Group(entry) == group)
                        && (query.Length == 0 || RelicText.Name(entry).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                        stock.Add(entry);
                stock.Sort((a, b) =>
                {
                    int price = BaseShop.Price(a).CompareTo(BaseShop.Price(b));
                    return price != 0 ? price : string.Compare(RelicText.Name(a), RelicText.Name(b), StringComparison.CurrentCulture);
                });
                if (offer != null && !stock.Contains(offer)) { ClearSelection(); dirty = true; }
                view.BuildStock(stock);
            }
            view.SetShopBalance(shopBalance, offer);
            bool buy = offer != null;
            bool confirm = confirmSaleUntil > Time.unscaledTime;
            message = block.Length == 0 ? feedback : block;
            if (item == null)
            {
                if (message.Length == 0) message = L.Tr("Select an offer to buy or a bag item to sell.");
                return;
            }
            int price = buy ? BaseShop.Price(item) : BaseShop.Resale(item);
            string reason = buy && price > shopBalance ? L.Tr("Not enough gold.")
                : buy && !room ? L.Tr("Bag full.")
                : !buy && saved ? L.Tr("Remove from favorites to sell.")
                : price <= 0 ? L.Tr("Trade unavailable.") : "";
            if (message.Length == 0) message = reason;
            view.SetTrade(buy, price, block.Length == 0 && reason.Length == 0, confirm);
        }

        internal void RequestTrade()
        {
            if (!shopping || !view.IsOpen || !AtShop || BlockReason().Length > 0) return;
            var item = SelectedItem(out _);
            if (item == null) return;
            bool buy = offer != null;
            if (buy && (Balance < BaseShop.Price(item) || !inventory.CanAdd(item.Id))) return;
            if (!buy)
            {
                if (selectedIndex < 0 || favorites.Contains(item.Id)) return;
                if (confirmSaleUntil <= Time.unscaledTime)
                {
                    confirmSaleUntil = Time.unscaledTime + 5;
                    feedback = "";
                    Refresh();
                    return;
                }
            }
            confirmSaleUntil = 0;
            tradeWaiting = dirty = true;
            feedback = "";
            tradeSentAt = Time.unscaledTime;
            nextRequestAt = tradeSentAt + .2f;
            if (offline != null)
            {
                OnTrade(++tradeRequest, offline.Trade(buy ? BaseShop.Buy : selectedIndex, item.Id));
                return;
            }
            long revision = networkInventory.HasStateAuthority ? networkInventory.SnapshotRevision : inventory.Revision;
            shopper.RequestTrade(++tradeRequest, buy ? BaseShop.Buy : selectedIndex, item.Id, revision);
        }

        private void OnTrade(int request, TradeResult result)
        {
            if (!tradeWaiting || request != tradeRequest) return;
            tradeWaiting = false;
            dirty = true;
            if (!shopping) return;
            feedback = result switch
            {
                TradeResult.Bought => L.Tr("Item purchased."),
                TradeResult.Sold => L.Tr("Item sold."),
                TradeResult.Full => L.Tr("Bag full."),
                TradeResult.InsufficientGold => L.Tr("Not enough gold."),
                TradeResult.Stale => L.Tr("Bag changed. Check the item and try again."),
                _ => L.Tr("Trade unavailable.")
            };
        }
    }
}
