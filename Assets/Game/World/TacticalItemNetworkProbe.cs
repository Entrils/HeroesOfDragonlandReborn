#if UNITY_EDITOR || DEBUG
using System;
using System.Linq;
using Fusion;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Teams;
using UnityEngine;
using UnityEngine.AI;

namespace HeroesOfDragonland.Multiplayer
{
    // RunPlaytestFeature.ps1 -Feature Tactics uses a real owner, server inventory and two peers.
    public sealed class TacticalItemNetworkProbe : MonoBehaviour
    {
        private MultiplayerBootstrap bootstrap;
        private bool started, done, rejected, haste, fire, smoke, cooldown;
        private int sent;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!Environment.GetCommandLineArgs().Contains("-hodrTacticsCheck")) return;
            MenuSessionRoute.WhenSessionSceneLoaded(() =>
            {
                var manager = FindAnyObjectByType<MultiplayerBootstrap>();
                if (manager) manager.gameObject.AddComponent<TacticalItemNetworkProbe>().bootstrap = manager;
            });
        }

        private static void Check(bool success, string message)
        {
            if (!success) throw new InvalidOperationException("[TacticsNetwork] FAIL " + message);
        }

        private void LateUpdate()
        {
            var runner = bootstrap.Runner;
            if (done || !runner || !runner.IsRunning) return;
            var match = NetworkMatchPacing.MatchFor(runner);
            if (!match || !match.CanPlay) return;
            var players = FindObjectsByType<NetworkTestPlayer>().Where(p => p.Object && p.Object.IsValid
                && p.Runner == runner && !p.IsBot).ToArray();
            if (players.Length != 2) return;
            var owner = players.Single(p => p.Team == TeamId.TeamB);
            var victim = players.Single(p => p.Team == TeamId.TeamA);
            var bag = owner.GetComponent<Inventory>();
            var net = owner.GetComponent<NetworkInventory>();
            ItemDefinition Find(string key) => bag.Catalog.Items.Single(item => item.name == key);
            if (!started)
            {
                Check(bag.Catalog.TryValidate(out var error), error);
                if (runner.IsServer)
                {
                    foreach (var enemy in FindObjectsByType<NetworkEnemy>())
                        enemy.GetComponent<AI.EnemyBrain>().enabled = false;
                    foreach (string key in new[] { "Haste", "FireBomb", "SmokeBomb" })
                        Check(net.TryAddItem(Find(key).Id), "grant " + key);
                    Arrange(owner, Find("FireBomb").Deployable);
                }
                if (owner.HasInputAuthority) net.DeployableResolved += OnResult;
                started = true;
            }
            float age = match.PlayingSeconds;
            if (owner.HasInputAuthority)
            {
                void Use(string key)
                {
                    string id = Find(key).Id;
                    int slot = Enumerable.Range(0, bag.SlotCount).First(i => bag.GetSlot(i).ItemId == id);
                    var point = owner.transform.position - Vector3.up + owner.transform.forward * 2.8f;
                    Check(key == "Haste" ? net.RequestUseConsumable(slot) : net.RequestPlaceDeployable(slot, point), key);
                    sent++;
                }
                if (sent == 0 && age > 1.5f) Use("Haste");
                else if (sent == 1 && age > 3) Use("FireBomb");
                else if (sent == 2 && age > 5) Use("SmokeBomb");
                else if (sent == 3 && age > 12.5f) Use("SmokeBomb");
                cooldown |= net.RemainingFor(Find("SmokeBomb")) > 0;
            }
            if (runner.IsServer) haste |= net.RunMultiplier > 1.19f;
            foreach (var item in FindObjectsByType<NetworkDeployable>())
            {
                if (!item.Object || !item.Object.IsValid || item.Runner != runner || item.OwnerId != owner.Object.Id) continue;
                if (item.Definition.Kind == TacticalKind.FireBomb && !fire)
                {
                    fire = true;
                    if (runner.IsServer) victim.GetComponent<NetworkTransform>().Teleport(item.WorldPosition + Vector3.up, Quaternion.identity);
                }
                if (item.Definition.Kind == TacticalKind.SmokeBomb)
                    smoke |= NetworkDeployable.BlocksSight(owner.transform, item.WorldPosition + Vector3.up);
            }
            if (age < 22) return;
            done = true;
            if (owner.HasInputAuthority)
            {
                net.DeployableResolved -= OnResult;
                Check(sent == 4 && rejected && cooldown && bag.GetAmount(Find("SmokeBomb").Id) == 0 &&
                    bag.GetAmount(Find("Haste").Id) == 0 && bag.GetAmount(Find("FireBomb").Id) == 0, "consumption and cooldown");
            }
            if (runner.IsServer) Check(haste && Mathf.Approximately(net.RunMultiplier, 1), "haste expires");
            var hp = victim.GetComponent<NetworkCharacterStats>();
            var own = owner.GetComponent<NetworkCharacterStats>();
            Check(fire && smoke && !NetworkDeployable.BlocksSight(owner.transform, victim.transform.position), "visibility and expiry");
            Check(hp.Health < hp.MaxHealth && Mathf.Approximately(own.Health, own.MaxHealth), "hostile damage only");
            Debug.Log("[TacticsNetwork] PASS haste, damage, smoke, expiry and cooldown server=" + runner.IsServer);
        }

        private void OnResult(bool placed, string reason) => rejected |= !placed && reason == "Item is on cooldown.";

        private static void Arrange(NetworkTestPlayer player, DeployableDefinition bomb)
        {
            foreach (var anchor in new[] { new Vector3(0,0,-18), new Vector3(0,0,18), new Vector3(-8,0,-18) })
            foreach (var direction in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                if (!NavMesh.SamplePosition(anchor, out var ground, .5f, NavMesh.AllAreas)) continue;
                player.GetComponent<NetworkTransform>().Teleport(ground.position + Vector3.up, Quaternion.LookRotation(direction));
                Physics.SyncTransforms();
                if (DeployablePlacement.TryFind(player.Runner, player.Object, bomb, ground.position + direction * 2.8f,
                    out _, out _)) return;
            }
            Check(false, "clear test area");
        }
    }
}
#endif
