#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Teams;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace HeroesOfDragonland.Multiplayer
{
    // Opt-in test. Run at the start of a fresh local solo round while still in the spawn area.
    internal static class WatchtowerValidation
    {
        private static bool running;
        private static void Check(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException("[Watchtower] FAIL " + detail);
        }

        [MenuItem("Heroes of Dragonland/Map/Test watchtowers in local Play Mode")]
        private static async void Run()
        {
            if (running || !Application.isPlaying) return;
            running = true;
            try
            {
                var bootstrap = UnityEngine.Object.FindAnyObjectByType<MultiplayerBootstrap>();
                Check(bootstrap && bootstrap.Running && bootstrap.Runner.GameMode == GameMode.Single, "start a local solo match");
                var runner = bootstrap.Runner;
                var match = NetworkMatchPacing.MatchFor(runner);
                Check(match && match.IsServerOwner && match.CanPlay, "wait for Playing");
                var actor = runner.GetPlayerObject(runner.LocalPlayer);
                var player = actor.GetComponent<NetworkTestPlayer>();
                var bag = actor.GetComponent<Inventory>();
                var network = actor.GetComponent<NetworkInventory>();
                var scroll = bag.Catalog.Items.Single(item => item.Consumable?.Effect == ConsumableEffect.TowerScroll);
                int before = player.MatchGold;
                Check(player.AtBaseShop && before >= 40 && bag.CanAdd(scroll.Id), "stand at your shop with room and gold");
                Check(!Enumerable.Range(0, bag.SlotCount).Any(i => bag.GetSlot(i).ItemId == scroll.Id), "start with no scrolls");

                foreach (var team in new[] { TeamId.TeamA, TeamId.TeamB })
                {
                    var tower = match.TowerFor(team);
                    Check(tower && tower.Team == team && tower.IsAlive && tower.GetComponent<CapsuleCollider>().enabled
                        && tower.GetComponent<NavMeshObstacle>().carving && tower.GetComponentInChildren<MeshFilter>().sharedMesh,
                        "solid and visible " + team);
                    Check(tower.TakeDamage(999, actor.gameObject) == 0, "reject damage outside combat");
                    var positions = new List<Vector3>();
                    while (positions.Count <= WatchtowerRules.LandingSlots && tower.TryLanding(out var point))
                    {
                        Check(positions.TrueForAll(p => (point-p).sqrMagnitude > 1.1f*1.1f), "simultaneous arrival collision");
                        positions.Add(point);
                    }
                    Check(positions.Count == WatchtowerRules.LandingSlots, team + " clear arrival points " + positions.Count);
                }
                await Task.Delay(300);
                Check(Application.isPlaying && actor && actor.IsValid && player.AtBaseShop, "stay at spawn");
                player.RequestTrade(1, BaseShop.Buy, scroll.Id, network.SnapshotRevision);
                await Task.Delay(500);
                Check(Application.isPlaying && actor && actor.IsValid && player.MatchGold == before - 40, "one scroll purchase");
                int slot = Enumerable.Range(0, bag.SlotCount).Single(i => bag.GetSlot(i).ItemId == scroll.Id);
                Check(network.QuickSlots.Assign(network.QuickSlots.Selected.Index, slot) &&
                    network.RequestUseSelectedQuickItem(), "assign and use");
                await Task.Delay(500);
                Check(Application.isPlaying && actor && actor.IsValid && bag.GetSlot(slot).Amount == 0
                    && network.RemainingFor(scroll) > 0, "one scroll consumed and cooldown");
                var offset = player.transform.position - match.TowerFor(player.Team).transform.position;
                offset.y = 0;
                Check(Mathf.Abs(offset.magnitude - WatchtowerRules.LandingDistance) < .1f, "arrive at own tower");
                Debug.Log("[Watchtower] PASS both towers, 24 landing points, purchase, quick slot and teleport");
            }
            catch (Exception error) { Debug.LogException(error); }
            finally { running = false; }
        }
    }
}
#endif
