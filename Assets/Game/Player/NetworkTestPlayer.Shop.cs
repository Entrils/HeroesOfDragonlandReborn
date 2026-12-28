using System;
using Fusion;
using HeroesOfDragonland.InventorySystem;

namespace HeroesOfDragonland.Multiplayer
{
    public sealed partial class NetworkTestPlayer
    {
        internal event Action<int, TradeResult> TradeResolved;

        internal bool AtBaseShop
        {
            get
            {
                if (Object == null || !Object.IsValid || IsSuspended || networkStats == null || networkStats.Dead) return false;
                var match = NetworkMatchPacing.MatchFor(Runner);
                if (match == null || match.Object == null || !match.Object.IsValid || !match.CanPlay || match.Balance == null) return false;
                var area = Runner.GetComponentInParent<TeamSpawnService>()?.GetArea(Team);
                return area != null && area.Contains(transform.position);
            }
        }

        internal void RequestTrade(int request, int slot, string itemId, long revision)
        {
            if (HasInputAuthority) RPC_Trade(request, slot, itemId, revision);
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        private void RPC_Trade(int request, int slot, NetworkString<_32> itemId, long revision, RpcInfo info = default)
        {
            var network = GetComponent<NetworkInventory>();
            if (!network.AdmitRequest(info.Source)) return;
            RPC_TradeResult(request, ResolveTrade(network, slot, itemId.ToString(), revision));
        }

        private TradeResult ResolveTrade(NetworkInventory network, int slot, string id, long revision)
        {
            if (!network.CanMutateInventory || !AtBaseShop || combat.IsBusy || combat.ActionsBlocked || (dodge != null && dodge.Busy))
                return TradeResult.Unavailable;
            if (revision != network.SnapshotRevision) return TradeResult.Stale;
            return BaseShop.Trade(GetComponent<Inventory>(), slot, id, MatchGold, value => MatchGold = value);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority)]
        private void RPC_TradeResult(int request, TradeResult result) => TradeResolved?.Invoke(request, result);
    }
}
