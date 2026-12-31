using Fusion;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.Stats;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HeroesOfDragonland.UI
{
    internal interface IOfflineInventorySession
    {
        Inventory Bag { get; }
        QuickItemSlots Slots { get; }
        bool AtBase { get; }
        bool HasWatchtower { get; }
        int Gold { get; }
        bool CanInteract { get; }
        bool Busy { get; }
        TradeResult Trade(int slot, string id);
    }

    [DefaultExecutionOrder(100), DisallowMultipleComponent, RequireComponent(typeof(InventoryEquipmentView))]
    public sealed partial class InventoryEquipmentPresenter : MonoBehaviour
    {
        [SerializeField] private MultiplayerBootstrap bootstrap;
        private InventoryEquipmentView view;
        private LocalGameplayInputGate inputGate;
        private SessionSkillsPanel skillsPanel;
        private NetworkObject actor;
        private IOfflineInventorySession offline;
        private QuickItemSlots Slots => offline?.Slots ?? networkInventory?.QuickSlots;
        internal bool Shopping => shopping;
        internal bool Browsing => chestBody != null;
        internal void BindOffline(IOfflineInventorySession session, LocalGameplayInputGate gate)
        {
            if (bootstrap || session.Bag.GetComponent<NetworkObject>() || !session.Bag.HasAuthority)
                throw new System.InvalidOperationException("Offline inventory requires a local avatar.");
            inputGate = gate;
            Bind(null, session);
        }
        private Inventory inventory;
        private Equipment equipment;
        private NetworkInventory networkInventory;
        private NetworkEquipment networkEquipment;
        private CharacterAttributes attributes;
        private CharacterStats stats;
        private int selectedIndex = -1;
        private EquipmentSlot selectedEquipment;
        private string selectedId, feedback = "", lastBlock;
        private bool dirty, pending;
        private float confirmDiscardUntil;
        private float requestAt, nextRequestAt;
        public InventoryEquipmentView View => view;
        public NetworkObject LocalActor => actor;
        public bool RequestPending => pending || chestWaiting || tradeWaiting;
        public int SelectedInventoryIndex => selectedIndex;
        private void Awake()
        {
            view = GetComponent<InventoryEquipmentView>();
            inputGate = bootstrap != null ? bootstrap.GetComponent<LocalGameplayInputGate>() : null;
            var scope = bootstrap != null ? bootstrap.transform : transform.parent;
            if (scope) skillsPanel = scope.GetComponentInChildren<SessionSkillsPanel>(true);
        }
        private void OnEnable()
        {
            view.ToggleRequested += Toggle;
            view.CloseRequested += Close;
            view.InventorySelected += SelectInventory;
            view.EquipmentSelected += SelectEquipment;
            view.EquipRequested += RequestEquip;
            view.UnequipRequested += RequestUnequip;
            view.DiscardRequested += RequestDiscard;
            view.AssignQuickItemRequested += OnAssignQuickItem;
            view.BrowserChanged += OnBrowserChanged;
            view.FavoriteRequested += ToggleFavorite;
            view.QuickAssignSlot += QuickAssign;
            view.ChestSelected += SelectChest;
            view.TakeRequested += TakeSelected;
            view.TakeAllRequested += TakeAll;
            view.ShopRequested += ToggleShop;
            view.OfferSelected += SelectOffer;
            view.TradeRequested += RequestTrade;
            view.StockChanged += FilterStock;
        }
        private void OnDisable()
        {
            view.ToggleRequested -= Toggle; view.CloseRequested -= Close;
            view.InventorySelected -= SelectInventory; view.EquipmentSelected -= SelectEquipment;
            view.EquipRequested -= RequestEquip; view.UnequipRequested -= RequestUnequip;
            view.DiscardRequested -= RequestDiscard;
            view.AssignQuickItemRequested -= OnAssignQuickItem;
            view.BrowserChanged -= OnBrowserChanged;
            view.FavoriteRequested -= ToggleFavorite;
            view.QuickAssignSlot -= QuickAssign;
            view.ChestSelected -= SelectChest;
            view.TakeRequested -= TakeSelected;
            view.TakeAllRequested -= TakeAll;
            view.ShopRequested -= ToggleShop;
            view.OfferSelected -= SelectOffer;
            view.TradeRequested -= RequestTrade;
            view.StockChanged -= FilterStock;
            Bind(null);
        }
        private void Update()
        {
#if UNITY_EDITOR || DEBUG
            if (ClosedAlphaFeedbackMenu.CapturesInput) return;
#endif
            if (!Application.isFocused || offline is { CanInteract: false }) return;
            if (view.IsOpen && view.Typing)
            {
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) Close();
                return;
            }
            if (PlayerBindings.Pressed(PlayerControl.Shop)) { if (shopping) Close(); else ToggleShop(); }
            else if (PlayerBindings.Pressed(PlayerControl.Inventory)) Toggle();
            else if (view.IsOpen && PlayerBindings.Pressed(PlayerControl.Menu)) Close();
            else if (view.IsOpen && Slots is { } slots)
            {
                if (PlayerBindings.Pressed(PlayerControl.PreviousSlot)) { slots.SelectPrevious(); dirty = true; }
                else if (PlayerBindings.Pressed(PlayerControl.NextSlot)) { slots.SelectNext(); dirty = true; }
                else if (PlayerBindings.Pressed(PlayerControl.AssignSlot)) AssignSelectedToQuickSlot();
            }
        }
        private void LateUpdate()
        {
            NetworkObject local = null;
            var runner = bootstrap != null ? bootstrap.Runner : null;
            if (runner != null && runner.IsRunning && NetworkMatch.AllowsGameplay(runner) && runner.LocalPlayer != PlayerRef.None
                && runner.TryGetPlayerObject(runner.LocalPlayer, out var candidate) && candidate != null
                && candidate.IsValid && candidate.HasInputAuthority) local = candidate;
            if (!ReferenceEquals(local, actor)) Bind(local);
            CheckChest();
            CheckShop();
            if (lastLanguage != L.Current) { lastLanguage = L.Current; stockDirty = dirty = true; }
            if (pending && Time.unscaledTime - requestAt > 4)
            { pending = false; feedback = "No response yet. Check the current slots before retrying."; dirty = true; }
            string block = BlockReason();
            if (lastBlock != block) { lastBlock = block; dirty = true; }
            if (confirmDiscardUntil > 0 && Time.unscaledTime >= confirmDiscardUntil) { confirmDiscardUntil = 0; dirty = true; }
            if (dirty) Refresh();
        }
        private void Bind(NetworkObject value, IOfflineInventorySession localSession = null)
        {
            Close();
            BindShop(value);
            if (interactor != null) interactor.BrowseRequested -= Browse;
            if (inventory != null) inventory.LootReceived -= OnLoot;
            favorites.Clear();
            fresh.Clear();
            interactor = null;
            if (inventory != null) inventory.Changed -= OnInventory;
            if (equipment != null) equipment.Changed -= OnEquipment;
            if (attributes != null) attributes.Changed -= Invalidate;
            if (networkEquipment != null) networkEquipment.RequestResolved -= OnResolved;
            if (networkInventory != null) networkInventory.RemoveResolved -= OnDiscardResolved;
            localRolls.Clear();
            offline = localSession;
            actor = value; inventory = null; equipment = null; attributes = null; networkInventory = null; networkEquipment = null; stats = null;
            ClearSelection(); pending = false; feedback = ""; nextRequestAt = 0;
            var avatar = actor != null ? actor.gameObject : offline?.Bag.gameObject;
            if (avatar != null)
            {
                inventory = avatar.GetComponent<Inventory>(); equipment = avatar.GetComponent<Equipment>();
                attributes = avatar.GetComponent<CharacterAttributes>(); stats = avatar.GetComponent<CharacterStats>();
                networkInventory = avatar.GetComponent<NetworkInventory>(); networkEquipment = avatar.GetComponent<NetworkEquipment>();
                if (inventory != null) inventory.Changed += OnInventory;
                if (inventory != null) inventory.LootReceived += OnLoot;
                interactor = avatar.GetComponent<NetworkChestInteractor>();
                if (interactor != null) interactor.BrowseRequested += Browse;
                if (equipment != null) equipment.Changed += OnEquipment;
                if (attributes != null) attributes.Changed += Invalidate;
                if (networkEquipment != null) networkEquipment.RequestResolved += OnResolved;
                if (networkInventory != null) networkInventory.RemoveResolved += OnDiscardResolved;
            }
            view.SetAvailable(inventory != null && equipment != null && (offline != null || networkEquipment != null));
            dirty = true;
        }
        public void Toggle() { if (view.IsOpen) Close(); else Open(); }
        public void Open()
        {
            if (inventory == null || equipment == null || inputGate == null) return;
            if (offline != null ? !offline.CanInteract : actor == null || !actor.IsValid ||
                !actor.HasInputAuthority || !NetworkMatch.AllowsGameplay(actor.Runner)) return;
            if (skillsPanel && skillsPanel.IsOpen) skillsPanel.SetOpen(false);
            view.SetOpen(true); inputGate.SetBlocked(this, true); dirty = true;
            Refresh();
        }
        public void Close()
        {
            EndBrowse();
            EndShop();
            confirmDiscardUntil = 0;
            view.SetOpen(false);
            if (inputGate != null) inputGate.SetBlocked(this, false);
        }
        private void ClearSelection()
        {
            offer = null;
            confirmSaleUntil = confirmDiscardUntil = 0;
            selectedChest = selectedIndex = -1;
            selectedEquipment = EquipmentSlot.None;
            selectedId = null;
        }
        public void SelectInventory(int index)
        {
            if (!view.IsOpen || inventory == null || index < 0 || index >= inventory.SlotCount) return;
            ClearSelection();
            selectedIndex = index; selectedId = inventory.GetSlot(index).ItemId;
            fresh.Remove(selectedId);
            feedback = ""; Refresh();
        }
        public void SelectEquipment(EquipmentSlot slot)
        {
            if (shopping || !view.IsOpen || equipment == null || !EquipmentSlots.IsValid(slot)) return;
            selectedEquipment = slot; selectedIndex = -1; selectedId = equipment.GetItemId(slot);
            selectedChest = -1;
            confirmDiscardUntil = 0; feedback = ""; Refresh();
        }

        private void OnAssignQuickItem() => AssignSelectedToQuickSlot();

        public bool AssignSelectedToQuickSlot()
        {
            if (!view.IsOpen || selectedIndex < 0 || SelectedItem(out _) == null
                || Slots is not { } slots
                || !slots.Assign(slots.Selected.Index, selectedIndex)) return false;
            feedback = L.Format("Assigned to slot {0}", slots.Selected.Index + 1);
            dirty = true;
            return true;
        }
        private void Invalidate() { dirty = true; view.HideTooltip(); }
        private void OnInventory(InventorySnapshot _) { confirmSaleUntil = confirmDiscardUntil = 0; Invalidate(); }
        private void OnEquipment(EquipmentSlot slot, string before, string after) => Invalidate();
        private ItemDefinition SelectedItem(out int amount)
        {
            amount = 0;
            if (inventory == null || equipment == null) return null;
            if (shopping && offer != null) { amount = 1; return offer; }
            string id = null;
            if (selectedChest >= 0 && selectedChest < chestSlots.Length)
            { var slot = chestSlots[selectedChest]; id = slot.ItemId; amount = slot.Amount; }
            else if (selectedIndex >= 0 && selectedIndex < inventory.SlotCount)
            { var slot = inventory.GetSlot(selectedIndex); id = slot.ItemId; amount = slot.Amount; }
            else if (selectedEquipment != EquipmentSlot.None) { id = equipment.GetItemId(selectedEquipment); amount = id != null ? 1 : 0; }
            // An inventory snapshot can replace the selected index. Never act on a different item silently.
            if (id != selectedId) { ClearSelection(); return null; }
            return inventory.TryResolveItem(id, out var item) ? item : null;
        }
        private string BlockReason()
        {
            if (offline != null)
            {
                if (!offline.CanInteract || stats == null || stats.IsDead) return "Cannot change equipment while dead.";
                if (offline.Busy) return "Finish your current action before changing equipment.";
                return Time.unscaledTime < nextRequestAt ? L.Tr("Please wait...") : "";
            }
            if (actor == null || !actor.IsValid || !actor.HasInputAuthority || networkInventory == null || networkEquipment == null) return "No local player.";
            if (!networkInventory.CanRequest || !networkEquipment.isActiveAndEnabled) return "Equipment requests are unavailable.";
            if (networkInventory.SnapshotRevision == 0 || networkEquipment.SnapshotRevision == 0) return "Synchronizing inventory...";
            if (!NetworkMatch.AllowsGameplay(actor.Runner)) return "Equipment can change only while the match is playing.";
            if (stats == null || stats.IsDead) return "Cannot change equipment while dead.";
            var combat = actor.GetComponent<NetworkPlayerCombat>(); var dodge = actor.GetComponent<NetworkPlayerDodge>();
            if ((combat != null && (combat.IsBusy || combat.ActionsBlocked)) || (dodge != null && dodge.Busy)) return "Finish your current action before changing equipment.";
            if (RequestPending) return L.Tr("Waiting for server...");
            if (Time.unscaledTime < nextRequestAt) return L.Tr("Please wait...");
            return "";
        }
        private void Refresh()
        {
            dirty = false;
            if (inventory == null)
            { view.SetSlotCount(0); view.SetCapacity(0, 0); view.SetDiscard(false, false, false); view.SetDetails("Select an item.", false, false, false); view.SetStatus(""); return; }
            view.SetSlotCount(inventory.SlotCount);
            RefreshBrowser();
            var selected = SelectedItem(out int quantity);
            int used = 0;
            for (int i = 0; i < inventory.SlotCount; i++)
            {
                var slot = inventory.GetSlot(i); inventory.TryResolveItem(slot.ItemId, out var item);
                if (slot.Amount > 0) used++;
                view.SetInventorySlot(i, item, slot.Amount, selectedIndex == i, InventoryItemText.Describe(item, slot.Amount, equipment, out _, localized: true));
            }
            view.SetCapacity(used, inventory.SlotCount);
            bool archery = equipment.GetItem(EquipmentSlot.MainHand)?.IsBow == true;
            for (int i = 1; i <= EquipmentSlots.Count; i++)
            {
                var slot = (EquipmentSlot)i; var item = equipment.GetItem(slot);
                view.SetEquipmentSlot(slot, item, selectedEquipment == slot, InventoryItemText.Describe(item, 1, equipment, out _, localized: true), archery);
            }
            bool met;
            string description = InventoryItemText.Describe(selected, quantity, equipment, out met, includeHeading: false, localized: true);
            string block = BlockReason();
            RefreshChest(block.Length == 0);
            bool valid = selected != null && selected.TryValidate(out _);
            bool room = selected != null && inventory.CanAdd(selected.Id);
            bool canEquip = selectedIndex >= 0 && valid && selected.EquipmentSlot != EquipmentSlot.None && met && block.Length == 0;
            bool canUnequip = selectedEquipment != EquipmentSlot.None && valid && room && block.Length == 0;
            string reason = canEquip ? equipment.HandConflict(equipment.PreferredSlot(selected), selected)
                : canUnequip ? equipment.HandConflict(selectedEquipment, null) : null;
            string conflict = reason == null ? "" : L.Tr(reason);
            canEquip &= reason == null;
            canUnequip &= reason == null;
            view.SetDetails(description, canEquip, canUnequip,
                selectedIndex >= 0 && selected != null && (selected.Category == ItemCategory.Consumable || selected.Category == ItemCategory.Deployable), selected,
                selectedIndex >= 0 || selectedChest >= 0 || offer != null ? RelicText.Compare(equipment, selected) : null);
            bool saved = selected != null && favorites.Contains(selected.Id);
            view.SetItemActions(selectedIndex >= 0 && selected != null, selectedEquipment != EquipmentSlot.None && selected != null,
                selected != null && selected.EquipmentSlot != EquipmentSlot.None, saved, (Slots?.Selected.Index ?? 0) + 1);
            bool confirming = selected != null && block.Length == 0 && confirmDiscardUntil > Time.unscaledTime;
            view.SetDiscard(!shopping && selectedIndex >= 0 && selected != null && !saved, block.Length == 0 && quantity > 0, confirming);
            string message = block.Length > 0 ? block : conflict.Length > 0 ? conflict : feedback;
            RefreshShop(selected, saved, room, block, ref message);
            if (confirming) message = L.Format("Discard {0} × {1}?", quantity, RelicText.Name(selected));
            else if (message.Length == 0 && selected != null && !met) message = L.Tr("Cannot equip · Increase the attributes marked MISSING.");
            else if (message.Length == 0 && selectedEquipment != EquipmentSlot.None && selected != null && !room) message = L.Tr("Bag full · Free a slot before unequipping.");
            view.SetStatus(message);
        }
        public void RequestEquip()
        {
            Refresh();
            var item = SelectedItem(out _);
            if (!view.IsOpen || !view.EquipEnabled || item == null) return;
            BeginRequest();
            if (offline != null) OnResolved(equipment.TryEquip(selectedIndex, equipment.PreferredSlot(item), out var reason), reason);
            else if (!networkEquipment.RequestEquip(selectedIndex, equipment.PreferredSlot(item))) OnResolved(false, "Equipment request could not be sent.");
            dirty = true;
        }
        public void RequestUnequip()
        {
            Refresh();
            if (!view.IsOpen || !view.UnequipEnabled) return;
            BeginRequest();
            if (offline != null) OnResolved(equipment.TryUnequip(selectedEquipment, out var reason), reason);
            else if (!networkEquipment.RequestUnequip(selectedEquipment)) OnResolved(false, "Unequip request could not be sent.");
            dirty = true;
        }
        internal void RequestDiscard()
        {
            var item = SelectedItem(out int quantity);
            if (shopping || !view.IsOpen || selectedIndex < 0 || item == null || favorites.Contains(item.Id) || quantity <= 0 || BlockReason().Length > 0) return;
            if (confirmDiscardUntil <= Time.unscaledTime) { confirmDiscardUntil = Time.unscaledTime + 5f; Refresh(); return; }
            BeginRequest();
            if (offline != null) OnDiscardResolved(inventory.TryRemoveAt(selectedIndex, quantity), "Discard request could not be sent.");
            else if (!networkInventory.RequestRemove(selectedIndex, quantity)) OnDiscardResolved(false, "Discard request could not be sent.");
            dirty = true;
        }
        private void BeginRequest() { confirmDiscardUntil = 0; pending = true; requestAt = Time.unscaledTime; nextRequestAt = requestAt + .2f; feedback = ""; }
        private void OnDiscardResolved(bool accepted, string reason)
        {
            pending = false;
            feedback = accepted ? L.Tr("Stack discarded.") : reason;
            dirty = true;
        }
        private void OnResolved(bool accepted, string reason)
        {
            pending = false; feedback = accepted ? L.Tr("Equipment updated.") : L.Tr(reason);
            nextRequestAt = Mathf.Max(nextRequestAt, Time.unscaledTime + .15f); dirty = true;
        }
    }
}
