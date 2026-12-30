using System;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Presentation;
using HeroesOfDragonland.Stats;
using HeroesOfDragonland.Audio;
using HeroesOfDragonland.Presentation.Vfx;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace HeroesOfDragonland.Art.Editor
{
    public static class CombatFeedbackNetworkValidation
    {
        public static string Status { get; private set; } = "Not run";

        [MenuItem("Heroes of Dragonland/Combat/Validate M124 Local Network Impacts")]
        public static async void Run()
        {
            var bootstrap = UnityEngine.Object.FindAnyObjectByType<MultiplayerBootstrap>();
            if (!Application.isPlaying || bootstrap == null || bootstrap.Running || bootstrap.Busy)
            {
                Debug.LogError("[M84] Start Battlefield in Play Mode without an active session.");
                return;
            }

            Status = "Running";
            var bots = bootstrap.GetComponent<DeveloperBotService>();
            int previousBotCount = bots.RequestedBots;
            try
            {
                bots.SetBotCount(5);
                await bootstrap.StartSession(GameMode.Single, "m84-impact-validation");
                var spawner = bootstrap.GetComponent<NetworkFortressSpawner>();
                await Wait(() => spawner.Match != null && spawner.Match.State == MatchPhase.Lobby
                    && spawner.Match.TeamACount + spawner.Match.TeamBCount == 6, "complete lobby roster");
                var match = spawner.Match;
                match.RPC_SetReady(true);
                await Wait(() => match.LocalReady, "local ready acknowledgement");
                await Wait(() => match.CanStartLobby, "host readiness");
                Check(match.TryStartLobby(), "normal lobby start");
                await Wait(() => match.CanPlay, "match countdown");
                var runner = bootstrap.Runner;
                Check(runner.TryGetPlayerObject(runner.LocalPlayer, out var source), "local avatar");
                var player = source.GetComponent<NetworkTestPlayer>();
                var inventory = source.GetComponent<Inventory>();
                var sword = inventory.Catalog.Items.First(item => item.name == "IronSword");
                if (inventory.GetAmount(sword.Id) == 0)
                    Check(source.GetComponent<NetworkInventory>().TryAddItem(sword.Id), "add sword to test inventory");
                int swordSlot = Enumerable.Range(0, inventory.SlotCount).First(i => inventory.GetSlot(i).ItemId == sword.Id);
                Check(source.GetComponent<Equipment>().TryEquip(swordSlot, EquipmentSlot.MainHand, out var reason),
                    "equip test sword " + reason);
                var target = bots.Avatars.First(actor => actor.GetComponent<NetworkTestPlayer>().Team != player.Team);
                foreach (var bot in bots.Avatars) bot.GetComponent<NetworkTestPlayer>().enabled = false;

                Check(NavMesh.SamplePosition(new Vector3(0, 0, -18), out var floor, 3, NavMesh.AllAreas), "open test floor");
                Vector3 position = floor.position + Vector3.up;
                source.GetComponent<NetworkTransform>().Teleport(position, Quaternion.identity);
                target.GetComponent<NetworkTransform>().Teleport(position + Vector3.forward, Quaternion.LookRotation(Vector3.back));
                target.GetComponent<CombatDefense>().SetBlockIntent(false, false);
                ServerValidationChecks.RunLive(source, target);
                Physics.SyncTransforms();

                Vector3 contactPoint = default;
                int contacts = 0;
                target.GetComponent<DamageReceiver>().ContactResolved += (cue, attacker, impact) =>
                {
                    if (cue != DamageImpactCue.MeleeHit || attacker != source.gameObject || impact.Weapon != ImpactWeapon.Sword) return;
                    contacts++;
                    contactPoint = impact.Point;
                };
                var melee = source.GetComponent<MeleeAttack>();
                var pool = bootstrap.GetComponent<VfxPool>();
                var attackerVisual = source.GetComponentInChildren<CharacterVisual>();
                var defenderVisual = target.GetComponentInChildren<CharacterVisual>();
                int firstContact = defenderVisual.RenderedContacts;
                var audio = bootstrap.GetComponent<GameAudioService>();
                var heard = new System.Collections.Generic.HashSet<AudioCue>();
                void Heard(AudioCue cue) => heard.Add(cue);
                audio.CuePlayed += Heard;
                try
                {
                    await Wait(() => melee.RestartRemaining <= 0 && melee.TryAttack(Vector3.forward), "accepted melee swing");
                    await Wait(() => contacts > 0, "authoritative melee contact");
                    await Wait(() => pool.GetComponentsInChildren<PooledVfx>()
                        .Any(effect => effect.name.StartsWith("VFX_MeleeHit", StringComparison.Ordinal)
                            && (effect.transform.position - contactPoint).sqrMagnitude < .01f), "RPC contact rendered in VFX pool");
                    Check(contacts == 1, "one outcome for this target");
                    Debug.Log("[M84] PASS Fusion single-player session delivered one authoritative melee impact to pooled VFX.");
                    Check(defenderVisual.RenderedContacts == firstContact + 1 &&
                        defenderVisual.LastContact == DamageImpactCue.MeleeHit, "one rendered hit");
                    var second = bots.Avatars.First(actor => actor.GetComponent<NetworkTestPlayer>().Team == player.Team);
                    await VerifyReactions(source, target, second, position, sword, attackerVisual, defenderVisual);
                    Check(heard.Contains(AudioCue.Hit) && heard.Contains(AudioCue.Block) && heard.Contains(AudioCue.Parry),
                        "distinct contact sounds reached the audio service: " + string.Join(", ", heard));
                    Status = "PASS";
                    Debug.Log("[M124] PASS windup, hit, block, parry, guard break, concurrent hits, audio and recoil recovery.");
                }
                finally { audio.CuePlayed -= Heard; }
            }
            catch (Exception error)
            {
                Status = "Failed";
                Debug.LogException(error);
            }
            finally
            {
                if (bootstrap != null) await bootstrap.Disconnect();
                if (bots != null) bots.SetBotCount(previousBotCount);
            }
        }

        private static async Task VerifyReactions(NetworkObject source, NetworkObject target, NetworkObject second,
            Vector3 position, ItemDefinition sword, CharacterVisual striker, CharacterVisual defender)
        {
            var melee = source.GetComponent<MeleeAttack>();
            var defense = target.GetComponent<CombatDefense>();
            var stats = target.GetComponent<CharacterStats>();
            var parry = target.GetComponent<ParryDefense>();
            var receiver = target.GetComponent<DamageReceiver>();
            Vector3 center = position + Vector3.forward;
            void Place()
            {
                source.GetComponent<NetworkTransform>().Teleport(position, Quaternion.identity);
                target.GetComponent<NetworkTransform>().Teleport(center, Quaternion.LookRotation(Vector3.back));
                Physics.SyncTransforms();
            }
            async Task Ready()
            {
                await Wait(() => !melee.IsBusy && melee.RestartRemaining <= 0 &&
                    !source.GetComponent<CombatDefense>().ActionsBlocked && !defense.ActionsBlocked, "actors ready");
                stats.ResetToFull();
                source.GetComponent<CharacterStats>().ResetToFull();
                Place();
            }

            await Ready();
            int before = defender.RenderedContacts;
            defense.SetBlockIntent(true, false);
            Check(melee.TryHeavyAttack(Vector3.forward), "heavy swing");
            await Wait(() => striker.WindupWeight > .1f && defender.RenderedContacts == before, "visible windup before contact");
            await Wait(() => defender.RenderedContacts > before, "block response");
            Check(defender.LastContact == DamageImpactCue.Blocked && striker.LastContact == DamageImpactCue.Blocked, "block recoil");
            defense.SetBlockIntent(false, false);

            await Ready();
            before = defender.RenderedContacts;
            Check(melee.TryAttack(Vector3.forward), "parry swing");
            float start = melee.Definition.ActiveStartTime / melee.Definition.AttackDuration * melee.SwingDuration;
            await Wait(() => melee.AttackElapsed >= start - parry.Definition.Startup - parry.Definition.Window * .6f,
                "parry timing");
            Check(parry.TryStart(Vector3.back), "defender starts parry");
            await Wait(() => defender.RenderedContacts > before, "parry response");
            Check(defender.LastContact == DamageImpactCue.Parried && striker.LastContact == DamageImpactCue.Parried &&
                stats.CurrentHealth == stats.MaxHealth, "both sides of a successful parry");

            await Ready();
            before = defender.RenderedContacts;
            Check(melee.TryAttack(Vector3.forward), "guard break swing");
            stats.TrySpendStamina(stats.CurrentStamina - 4);
            defense.SetBlockIntent(true, false);
            await Wait(() => defender.RenderedContacts > before, "guard break response");
            Check(defender.LastContact == DamageImpactCue.GuardBreak, "guard break is distinct");
            defense.SetBlockIntent(false, false);

            await Ready();
            var gear = second.GetComponent<Equipment>();
            var bag = second.GetComponent<Inventory>();
            if (gear.GetItem(EquipmentSlot.OffHand)?.IsQuiver == true)
                Check(gear.TryUnequip(EquipmentSlot.OffHand, out _), "free offhand");
            if (gear.GetItem(EquipmentSlot.MainHand) != sword)
            {
                Check(second.GetComponent<NetworkInventory>().TryAddItem(sword.Id), "second sword");
                int index = Enumerable.Range(0, bag.SlotCount).First(i => bag.GetSlot(i).ItemId == sword.Id);
                Check(gear.TryEquip(index, EquipmentSlot.MainHand, out _), "second attacker equip");
            }
            second.GetComponent<NetworkTransform>().Teleport(center - Vector3.right * 1.2f, Quaternion.LookRotation(Vector3.right));
            Physics.SyncTransforms();
            int tickA = -1, tickB = -1;
            var neutral = defender.transform.localPosition;
            void Stamp(DamageImpactCue cue, GameObject actor, DamageImpact hit)
            {
                if (cue != DamageImpactCue.MeleeHit) return;
                if (actor == source.gameObject) tickA = source.Runner.Tick.Raw;
                if (actor == second.gameObject) tickB = source.Runner.Tick.Raw;
            }
            before = defender.RenderedContacts;
            receiver.ContactResolved += Stamp;
            try
            {
                Check(melee.TryAttack(Vector3.forward) && second.GetComponent<MeleeAttack>().TryAttack(Vector3.right),
                    "two simultaneous swings");
                await Wait(() => defender.RenderedContacts >= before + 2, "two contacts on one avatar");
                Check(tickA >= 0 && tickA == tickB, $"contacts share a simulation tick ({tickA}, {tickB})");
                Check(defender.RenderedContacts == before + 2, "exactly two rendered reactions");
                await Awaitable.EndOfFrameAsync();
                float travel = (defender.transform.localPosition - neutral).magnitude;
                Check(travel > .001f && travel <= .081f, "visible bounded recoil " + travel);
                Debug.Log($"[M124] Two contacts at tick {tickA}, visual displacement {travel:F4} m.");
                await Task.Delay(420);
                Check((defender.transform.localPosition - neutral).sqrMagnitude < .000001f &&
                    Vector3.Distance(target.transform.position, center) < .02f, "recoil clears without moving the actor");
            }
            finally { receiver.ContactResolved -= Stamp; }
        }

        private static async Task Wait(Func<bool> ready, string step)
        {
            double timeout = Time.realtimeSinceStartupAsDouble + 15;
            while (Application.isPlaying && Time.realtimeSinceStartupAsDouble < timeout)
            {
                if (ready()) return;
                await Task.Delay(20);
            }
            Check(false, step);
        }

        private static void Check(bool value, string step)
        {
            if (!value) throw new InvalidOperationException("[M84] " + step);
        }
    }
}
