using System;
using System.Collections.Generic;
using Fusion;
using HeroesOfDragonland.Interaction;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Teams;
using HeroesOfDragonland.World;

namespace HeroesOfDragonland.Multiplayer
{
    public sealed partial class NetworkLootChest
    {
        [Networked] public TeamId LootTeam { get; private set; }
        [Networked, Capacity(NetworkTeamRoster.PlayerCapacity)]
        private NetworkArray<NetworkId> Claimants => default;
        private readonly Dictionary<NetworkId, PersonalLoot> personalRolls = new();
        internal bool Personal => CampId != default;
        internal NetworkCamp SourceCamp => Personal && Runner.TryFindObject(CampId, out var source)
            && source != null ? source.GetComponent<NetworkCamp>() : null;
        internal int RemainingSeconds
        {
            get
            {
                var camp = SourceCamp;
                return camp != null && camp.ChestId == Object.Id && camp.State == NetworkCampState.Cleared
                    ? UnityEngine.Mathf.CeilToInt(camp.NextSpawnTimer.RemainingTime(Runner) ?? 0) : 0;
            }
        }
        internal bool AvailableTo(NetworkObject actor)
            => !IsOpen && (!Personal || (actor != null && actor.IsValid && actor.Runner == Runner
                && ClaimantIndex(actor.Id) >= 0));
        internal bool AvailableLocally => !IsOpen && (!Personal || (Runner.LocalPlayer != PlayerRef.None
            && Runner.TryGetPlayerObject(Runner.LocalPlayer, out var actor) && AvailableTo(actor)));

        private int ClaimantIndex(NetworkId id)
        {
            if (id != default)
                for (int i = 0; i < Claimants.Length; i++)
                    if (Claimants[i] == id) return i;
            return -1;
        }

        private void InitializePersonal(TeamId team, IEnumerable<NetworkId> participants)
        {
            LootTeam = team;
            int index = 0;
            foreach (var id in participants)
                if (Runner.TryFindObject(id, out var player) && player != null
                    && player.TryGetComponent<NetworkTestPlayer>(out var avatar) && avatar.Team == team)
                    Claimants.Set(index++, id);
            IsOpen = index == 0;
        }

        private bool TakeForServerActor(NetworkObject actor, out string message)
            => ResolvePersonal(actor, PersonalLoot.All, 0, out _, out message, out _);

        internal bool ResolvePersonal(NetworkObject actor, int index, int revision, out PersonalLoot roll,
            out string message, out int missing)
        {
            roll = null;
            missing = 0;
            message = "Chest is unavailable.";
            if (!CanMutateChest || !Personal || !NetworkParticipant.IsAdmitted(actor) || actor.Runner != Runner
                || !actor.TryGetComponent<NetworkInventory>(out var owner) || !owner.CanMutateInventory
                || !actor.TryGetComponent<Inventory>(out var bag) || !bag.isActiveAndEnabled
                || !chest.isActiveAndEnabled || index < PersonalLoot.Browse) return false;
            int claimant = ClaimantIndex(actor.Id);
            if (claimant < 0 || !actor.TryGetComponent<NetworkTestPlayer>(out var player) || player.Team != LootTeam || IsOpen)
            { message = "No personal loot here."; return false; }
            if (!InteractionReach.CanReach(actor.transform, chest.transform, chest.InteractionPoint, chest.InteractionRange))
            { message = "Chest is out of reach or obstructed."; return false; }

            if (!personalRolls.TryGetValue(actor.Id, out var personal))
            {
                if (!chest.TryPersonalRoll(bag, out var slots)) return false;
                personal = new PersonalLoot(slots);
                personalRolls.Add(actor.Id, personal);
#if UNITY_EDITOR || DEBUG
                foreach (var slot in slots) personal.Generated += slot.Amount;
                MatchSimulationLootAudit.Roll(personal.AuditId, personal.Generated);
#endif
            }
            if (personal.Slots.Length == 0)
            {
                FinishShare(claimant);
                message = "Chest opened. No loot.";
                return false;
            }
            roll = personal;
            if (index == PersonalLoot.Browse) { message = ""; return true; }
            if (!personal.CanTake(index, revision)) { message = "Loot changed. Select again."; return false; }

            InventorySlot[] offered = null;
            bool granted = personal.TryTake(index, revision, (items, commit) =>
            {
                offered = items;
                return bag.TryDeposit(items, _ =>
                {
                    commit();
                    if (personal.Slots.Length == 0)
                    {
#if UNITY_EDITOR || DEBUG
                        MatchSimulationLootAudit.Claim(personal.AuditId, personal.Generated, actor.name);
#endif
                        FinishShare(claimant);
                    }
                    else chest.PersonalTransfer(false);
                    if (personal.Revision == 1)
                    {
                        if (actor.InputAuthority == PlayerRef.None) OpenedByBot = actor.Id;
                        else OpenedBy = actor.InputAuthority;
                        NetworkMatch.TrackChest(this, actor);
                        MatchSessionData.Credit(actor, new MatchStatistics { ChestsOpened = 1 });
                    }
                }, requireAll: true);
            });
            if (!granted)
            {
                missing = ChestRewards.MissingSlots(bag, offered);
                message = LootChest.FullMessage;
                return false;
            }
            chest.Announce(bag, offered, Array.Empty<InventorySlot>());
            message = "Loot added to inventory.";
            return true;
        }

        private void FinishShare(int index)
        {
            Claimants.Set(index, default);
            bool drained = true;
            for (int i = 0; i < Claimants.Length; i++)
                if (Claimants[i] != default) { drained = false; break; }
            chest.PersonalTransfer(drained);
        }

        // All contents stay off replicated state. Reliable, ordered rows share one
        // request number; the end marker publishes a complete view to its owner.
        private readonly List<InventorySlot> incoming = new();
        private int incomingRequest;
        internal event Action<int, InventorySlot[], int, string, int> PersonalResolved;

        internal bool RequestPersonal(int index, int revision, int request)
        {
            if (!isActiveAndEnabled || Object == null || !Object.IsValid || !Personal || Runner.LocalPlayer == PlayerRef.None)
                return false;
            RPC_Personal(index, revision, request);
            return true;
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        private void RPC_Personal(int index, int revision, int request, RpcInfo info = default)
        {
            if (!CanMutateChest || !Personal) return;
            if (!NetworkParticipant.TryResolveSender(Runner, info.Source, out var actor))
            {
                ServerActionAudit.Record(Runner, info.Source, ServerRejection.Sender);
                return;
            }
            if (!actor.TryGetComponent<NetworkInventory>(out var inventory) || !inventory.AdmitRequest(info.Source)) return;
            bool ok = ResolvePersonal(actor, index, revision, out var roll, out var message, out int missing);
            if (!ok && (chest.InteractionPoint - actor.transform.position).sqrMagnitude >
                (chest.InteractionRange + 1.5f) * (chest.InteractionRange + 1.5f))
                ServerActionAudit.Record(Runner, info.Source, ServerRejection.ChestReach);
            if (roll != null)
                foreach (var row in roll.Slots) RPC_PersonalRow(info.Source, request, row.ItemId, row.Amount);
            RPC_PersonalEnd(info.Source, request, roll?.Revision ?? -1, message, missing, ok && index != PersonalLoot.Browse);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_PersonalRow([RpcTarget] PlayerRef target, int request, string id, int quantity)
        {
            if (incomingRequest != request) incoming.Clear();
            incomingRequest = request;
            incoming.Add(new InventorySlot(id, quantity));
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_PersonalEnd([RpcTarget] PlayerRef target, int request, int revision, string message,
            int missing, bool pickedUp)
        {
            var slots = incomingRequest == request ? incoming.ToArray() : Array.Empty<InventorySlot>();
            incoming.Clear();
            if (pickedUp) OpenResolved?.Invoke(true, message);
            PersonalResolved?.Invoke(request, slots, revision, message, missing);
        }
    }
}
