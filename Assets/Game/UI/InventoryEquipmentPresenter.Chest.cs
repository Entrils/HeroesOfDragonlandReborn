using System;
using HeroesOfDragonland.Interaction;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.World;
using UnityEngine;

namespace HeroesOfDragonland.UI
{
    public sealed partial class InventoryEquipmentPresenter
    {
        private NetworkChestInteractor interactor;
        private NetworkLootChest openChest;
        private LootChest chestBody;
        private InventorySlot[] chestSlots = Array.Empty<InventorySlot>();
        private int selectedChest = -1, chestRequest, chestRevision;
        private int chestSeconds;
        private bool chestWaiting;
        private float chestSentAt, checkReachAt;

        private readonly System.Collections.Generic.Dictionary<LootChest, PersonalLoot> localRolls = new();
        private PersonalLoot localLoot;

        private bool InReach(LootChest chest) => chest && chest.isActiveAndEnabled && chest.HasAuthority &&
            !chest.IsOpen && offline.CanInteract && !stats.IsDead &&
            InteractionReach.CanReach(inventory.transform, chest.transform, chest.InteractionPoint, chest.InteractionRange);

        internal bool BrowseOffline(LootChest chest)
        {
            if (offline == null || view.IsOpen || inputGate.IsBlocked || !InReach(chest)) return false;
            if (!localRolls.TryGetValue(chest, out var loot))
            {
                if (!chest.TryPersonalRoll(inventory, out var roll)) return false;
                loot = new PersonalLoot(roll);
                localRolls.Add(chest, loot);
            }
            if (loot.Slots.Length == 0) { chest.PersonalTransfer(true); return true; }
            ClearSelection();
            feedback = "";
            view.ResetBrowser();
            chestBody = chest;
            localLoot = loot;
            chestSlots = loot.Slots;
            chestRevision = loot.Revision;
            Open();
            return view.IsOpen;
        }

        private void TakeOffline(int index)
        {
            if (!InReach(chestBody)) { Close(); return; }
            InventorySlot[] offered = null;
            bool granted = localLoot.TryTake(index, chestRevision, (items, commit) =>
            {
                offered = items;
                return inventory.TryDeposit(items, _ =>
                {
                    commit();
                    chestBody.PersonalTransfer(localLoot.Slots.Length == 0);
                }, requireAll: true);
            });
            dirty = true;
            if (!granted) { feedback = L.Tr("Bag full."); return; }
            chestBody.Announce(inventory, offered, Array.Empty<InventorySlot>());
            chestSlots = localLoot.Slots;
            chestRevision = localLoot.Revision;
            ClearSelection();
            view.HideTooltip();
            feedback = "";
            if (chestSlots.Length == 0) Close();
        }

        private void Browse(NetworkLootChest source)
        {
            if (view.IsOpen || RequestPending || inputGate == null || inputGate.IsBlocked
                || actor == null || !source.AvailableTo(actor)) return;
            ClearSelection();
            feedback = "";
            view.ResetBrowser();
            openChest = source;
            chestBody = source.GetComponent<LootChest>();
            source.PersonalResolved += ReceiveChest;
            Open();
            if (!view.IsOpen) { EndBrowse(); return; }
            RequestChest(PersonalLoot.Browse);
        }

        private void EndBrowse()
        {
            if (ReferenceEquals(openChest, null) && localLoot == null) return;
            localLoot = null;
            if (openChest != null) openChest.PersonalResolved -= ReceiveChest;
            openChest = null;
            chestBody = null;
            chestSlots = Array.Empty<InventorySlot>();
            chestWaiting = false;
            chestRevision = 0;
            chestSeconds = 0;
            checkReachAt = 0;
            ClearSelection();
            feedback = "";
            view.SetChest(false, 0, false, false);
        }

        private void CheckChest()
        {
            if (localLoot != null)
            {
                if (!InReach(chestBody)) Close();
                return;
            }
            if (ReferenceEquals(openChest, null)) return;
            if (openChest == null || openChest.Object == null || !openChest.Object.IsValid
                || actor == null || !actor.IsValid || !actor.HasInputAuthority || !NetworkMatch.AllowsGameplay(actor.Runner)
                || stats == null || stats.IsDead || !view.IsOpen || chestBody == null
                || (!chestWaiting && !openChest.AvailableTo(actor)))
            { Close(); return; }
            float now = Time.unscaledTime;
            if (chestWaiting && now - chestSentAt > 4f)
            {
                EndBrowse();
                feedback = L.Tr("No chest response. Try again.");
                dirty = true;
                return;
            }
            if (now < checkReachAt) return;
            checkReachAt = now + .15f;
            int seconds = openChest.RemainingSeconds;
            if (seconds != chestSeconds)
            {
                chestSeconds = seconds;
                view.SetChest(true, chestSlots.Length, selectedChest >= 0, BlockReason().Length == 0, seconds);
            }
            if (!InteractionReach.CanReach(actor.transform, chestBody.transform, chestBody.InteractionPoint, chestBody.InteractionRange))
                Close();
        }

        internal void SelectChest(int index)
        {
            if (!Browsing || chestWaiting || index < 0 || index >= chestSlots.Length) return;
            ClearSelection();
            selectedChest = index;
            selectedId = chestSlots[index].ItemId;
            feedback = "";
            Refresh();
        }

        internal void TakeSelected()
        {
            if (selectedChest >= 0 && SelectedItem(out _) != null) RequestChest(selectedChest);
        }

        internal void TakeAll() => RequestChest(PersonalLoot.All);

        private void RequestChest(int index)
        {
            if (!view.IsOpen || !Browsing || RequestPending) return;
            if (index != PersonalLoot.Browse && (chestSlots.Length == 0 || BlockReason().Length > 0)) return;
            confirmDiscardUntil = 0;
            if (localLoot != null) { TakeOffline(index); return; }
            chestWaiting = dirty = true;
            chestSentAt = Time.unscaledTime;
            nextRequestAt = chestSentAt + .2f;
            if (!openChest.RequestPersonal(index, chestRevision, ++chestRequest))
            {
                EndBrowse();
                feedback = L.Tr("Chest is unavailable.");
            }
        }

        private void ReceiveChest(int request, InventorySlot[] slots, int revision, string message, int missing)
        {
            if (!chestWaiting || request != chestRequest || !view.IsOpen) return;
            chestWaiting = false;
            dirty = true;
            if (slots.Length == 0)
            {
                if (revision >= 0) { Close(); return; }
                EndBrowse();
            }
            else
            {
                if (revision != chestRevision) { ClearSelection(); view.HideTooltip(); }
                chestSlots = slots;
                chestRevision = revision;
            }
            feedback = ChestText.Result(message, missing);
        }

        private void RefreshChest(bool enabled)
        {
            view.SetChest(Browsing, chestSlots.Length, selectedChest >= 0, enabled, chestSeconds);
            for (int i = 0; i < chestSlots.Length; i++)
            {
                var slot = chestSlots[i];
                inventory.TryResolveItem(slot.ItemId, out var item);
                view.SetChestSlot(i, item, slot.Amount, selectedChest == i,
                    InventoryItemText.Describe(item, slot.Amount, equipment, out _, localized: true));
            }
        }
    }
}
