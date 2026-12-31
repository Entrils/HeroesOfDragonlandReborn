using System;
using HeroesOfDragonland.UI;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Teams;
using HeroesOfDragonland.World.Camps;
using UnityEngine;

namespace HeroesOfDragonland.World
{
    // One offline wallet per run. It never writes to the account or the network.
    internal sealed class TutorialSupplies : IDisposable, IOfflineInventorySession
    {
        private readonly TutorialFlow flow;
        public Inventory Bag => flow.Bag;
        public QuickItemSlots Slots { get; }
        public bool CanInteract => flow.CanInteract;
        public bool Busy => flow.Busy;
        public bool HasWatchtower => flow.HasTower;
        private readonly MatchGoldRules rewards;
        private readonly TeamSpawnArea home;
        private bool paid;
        private readonly LocalConsumables potions;
        internal float Remaining => Assigned ? Mathf.Max(0, ScrollReadyAt - Time.time)
            : Slots.Selected.Item?.Deployable is { } tactic ? potions.Tactics.Remaining(tactic.Kind)
            : potions.Remaining(Slots.Selected.Item?.Consumable);
        internal void ReadPotions(Action<string> show) => potions.Read(Slots, show);

        internal ItemDefinition Scroll { get; }
        internal int Price => BaseShop.Price(Scroll);
        public int Gold { get; private set; }
        public bool AtBase => home.Team == TeamId.TeamA && home.Contains(Bag.transform.position);
        internal bool Assigned => Slots.Selected.Item == Scroll && Slots.Selected.Quantity > 0;
        internal int CampGold => rewards.Camp(CampDifficulty.Tier1);

        internal TutorialSupplies(TutorialFlow flow, TeamSpawnArea home, MatchBalanceConfig balance, ItemDefinition scroll)
        {
            this.flow = flow;
            this.home = home;
            Scroll = scroll;
            rewards = balance.Gold;
            Gold = rewards.Starting;
            Slots = new QuickItemSlots(Bag, 4);
            potions = Bag.gameObject.AddComponent<LocalConsumables>();
            Bag.GetComponent<HeroesOfDragonland.Player.PlayerController>().Potions = potions;
        }

        public TradeResult Trade(int slot, string id)
        {
            if (!CanInteract || !AtBase || Busy || (slot == BaseShop.Buy && id == Scroll.Id && !HasWatchtower))
                return TradeResult.Unavailable;
            return BaseShop.Trade(Bag, slot, id, Gold, amount => Gold = amount);
        }

        // Keep the travel exercise possible if the trainee spent their starting money elsewhere.
        internal void FundScroll()
        {
            if (Gold < Price && Bag.GetAmount(Scroll.Id) == 0) Gold = Price;
        }

        internal float ScrollReadyAt { get; private set; }
        internal bool Travel(Vector3 destination, bool busy)
        {
            var motor = Bag.GetComponent<CharacterController>();
            if (Time.time < ScrollReadyAt || !Assigned || !Slots.TryFindSelectedInventoryIndex(out int slot) ||
                !WatchtowerRules.CanTravel(home.Team, TeamId.TeamA, 0, motor.isGrounded, busy)) return false;
            return Bag.TryConsumeAt(slot, () =>
            {
                ScrollReadyAt = Time.time + Scroll.Consumable.Cooldown;
                motor.enabled = false;
                Bag.transform.position = destination;
                motor.enabled = true;
                Physics.SyncTransforms();
            });
        }

        internal void ClearCamp()
        {
            if (paid) return;
            paid = true;
            Gold += CampGold;
        }

        public void Dispose() => Slots.Dispose();
    }
}
