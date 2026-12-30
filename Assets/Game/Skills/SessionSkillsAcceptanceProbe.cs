using UnityEngine;
#if UNITY_EDITOR || DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Cosmetics;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Progression;
using HeroesOfDragonland.Presentation;
using HeroesOfDragonland.Profiles;
using HeroesOfDragonland.Stats;
#endif

namespace HeroesOfDragonland.Skills
{
    // Explicit test mode only. Gameplay and UI never grant XP or allocate attributes here.
    public sealed class SessionSkillsAcceptanceProbe : MonoBehaviour
    {
#if UNITY_EDITOR || DEBUG
        private bool active, complete;
        private int localStep, serverStep;
        private const int EnduranceNode = 8, QuickStrikesNode = 10, IronWallNode = 17, WindrunnerNode = 18;
        private float nextAction, serverActionAt, initialStamina;
        private string initialSession;
        private readonly HashSet<NetworkObject> seeded = new(), guardsChecked = new();
        private readonly HashSet<NetworkSessionSkills> monitored = new();
        private NetworkObject attacker, victim;
        private bool hitObserved;
        private bool verifyAppearance, sawSkins;

        private void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            active = args.Contains("-hodrSkills");
            verifyAppearance = active && LocalPlayerProfile.IsTestProfile && args.Contains("-hodrVerifyAppearance");
            if (!verifyAppearance) return;
            bool host = args.Contains("host");
            var profile = LocalPlayerProfile.Current;
            profile.SetAppearance(FixtureAppearance(host));
            foreach (var id in FixtureCosmetics(host))
            {
                if (!profile.CosmeticItems.Owns(id)) profile.CosmeticItems.Grant(id);
                Check(profile.CosmeticItems.Equip(id), "equip test cosmetic " + id);
            }
        }

        private static CharacterAppearance FixtureAppearance(bool host)
        {
            CharacterAppearance appearance = default;
            foreach (var slot in CharacterAppearance.Slots)
                appearance = appearance.With(slot, host ? 1 : CharacterAppearance.Count(slot) - 1);
            return host ? appearance.With(AppearanceSlot.Body, 3).With(AppearanceSlot.Face, 3)
                .With(AppearanceSlot.Hairstyle, 3) : appearance.With(AppearanceSlot.Hairstyle, 0);
        }

        private static string[] FixtureCosmetics(bool host) => host
            ? new[] { "armor.ironwood", "weapon.ember", "banner.dawn", "emblem.star", "pose.salute", "icon.compass" }
            : new[] { "armor.wintersteel", "weapon.frost", "banner.pine", "emblem.flame", "pose.fist", "icon.crown", "appearance.copper" };

        private bool CheckAppearance(NetworkRunner runner, NetworkObject localActor)
        {
            if (!verifyAppearance) return true;
            var avatars = runner.ActivePlayers.Select(owner => runner.TryGetPlayerObject(owner, out var avatar) ? avatar : null)
                .Where(avatar => avatar != null && avatar.IsValid).ToArray();
            if (avatars.Length != 2 || avatars.Any(avatar => !avatar.GetComponent<NetworkTestPlayer>().HasSubmittedAppearance)) return false;
            foreach (var avatar in avatars)
            {
                bool host = runner.IsServer == (avatar == localActor);
                var expected = host ? FixtureAppearance(true) : CosmeticCatalog.Find("appearance.copper").Appearance;
                var actor = avatar.GetComponent<NetworkTestPlayer>();
                Check(actor.Appearance.Code == expected.Code, "owner and remote see the correct distinct appearance");
                foreach (var id in FixtureCosmetics(host))
                {
                    var category = CosmeticCatalog.Find(id).Category;
                    if (category == CosmeticCategory.ProfileIcon || category == CosmeticCategory.CharacterAppearance)
                        Check(actor.Cosmetics.Get(category) == null, "no redundant profile or preset ID on wire");
                    else Check(actor.Cosmetics.Get(category)?.Id == id, "replicated cosmetic " + id);
                }
                var view = avatar.GetComponentInChildren<CharacterAppearanceVisual>(true);
                Check(view != null, "gameplay player has a cosmetic visual");
                if (view.AppliedCode != expected.Code) return false;
                var hair = view.GetComponentsInChildren<SkinnedMeshRenderer>().Single(mesh => mesh.name == "Scout_Hair");
                Check(hair.forceRenderingOff == (expected.Get(AppearanceSlot.Hairstyle) == 1), "replicated hairstyle visible state matches selection");
                int quiff = hair.sharedMesh.GetBlendShapeIndex(CharacterAppearanceVisual.QuiffShape);
                Check(quiff >= 0 && hair.GetBlendShapeWeight(quiff) == (host ? 100f : 0f), "replicated hair morph");
            }
            Check(LocalPlayerProfile.Current.Appearance.Code == FixtureAppearance(runner.IsServer).Code, "profile choice survives round changes");
            return true;
        }
        private void Check(bool condition, string label)
        {
            if (!condition) { active = false; throw new InvalidOperationException("[SkillCheck] FAIL " + label); }
            Debug.Log("[SkillCheck] PASS " + label);
        }
        private void ServerFixtures(NetworkRunner runner)
        {
            var actors = runner.ActivePlayers.Select(player => runner.TryGetPlayerObject(player, out var actor) ? actor : null)
                .Where(actor => actor != null && actor.IsValid).ToArray();
            foreach (var actor in actors)
            {
                var skills = actor.GetComponent<SessionSkills>(); var stats = actor.GetComponent<CharacterStats>();
                if (skills.IsLearned(0) && seeded.Add(actor))
                {
                    var progression = actor.GetComponent<SessionProgression>();
                    Check(actor.GetComponent<NetworkSessionProgression>().TryGrantExperience(2000, "skills-fixture"), "server-grants-test-levels");
                    Check(progression.TryIncreaseAttribute(ItemStat.Vitality, progression.SessionId, out _)
                        && progression.TryIncreaseAttribute(ItemStat.Vitality, progression.SessionId, out _), "server-allocates-test-prerequisites");
                }
                if (skills.GuardRemaining > 0 && skills.GetRank(EnduranceNode) == 2 && guardsChecked.Add(actor))
                {
                    float before = stats.CurrentHealth;
                    Check(stats.ApplyDamage(10) == 0 && stats.CurrentHealth == before, "server-guard-prevents-damage");
                    Check(Mathf.Approximately(skills.ModifyMeleeDamage(25), 30), "server-passive-adds-five-once");
                }
            }
            if (actors.Length != 2 || guardsChecked.Count != 2 || serverStep > 4) return;
            if (serverStep == 0)
            {
                if (actors.Any(actor => actor.GetComponent<SessionSkills>().GuardRemaining > 0
                    || actor.GetComponent<SessionSkills>().CooldownRemaining(0) > 0)) return;
                // Isolate hit geometry from the world AI without changing authored assets.
                foreach (var enemy in FindObjectsByType<NetworkEnemy>(FindObjectsInactive.Exclude)) if (enemy.Runner == runner) enemy.enabled = false;
                attacker = actors[0]; victim = actors[1];
                attacker.GetComponent<NetworkTransform>().Teleport(new Vector3(-5, 1, -5), Quaternion.identity);
                victim.GetComponent<NetworkTransform>().Teleport(new Vector3(-5, 1, -3.5f), Quaternion.identity);
                attacker.GetComponent<CharacterStats>().ResetToFull(); victim.GetComponent<CharacterStats>().ResetToFull();
                victim.GetComponent<DamageReceiver>().DamageTaken += ObserveHit;
                serverStep = 1; serverActionAt = Time.unscaledTime + .4f;
            }
            else if (serverStep == 1 && Time.unscaledTime > serverActionAt)
            {
                var skills = attacker.GetComponent<SessionSkills>();
                Debug.Log("[SkillFixture] attacker=" + attacker.transform.position + " victim=" + victim.transform.position);
                Check(skills.TryActivate(0, skills.SessionId, out _), "server-starts-real-skill-swing");
                serverStep = 2; serverActionAt = Time.unscaledTime + 1.5f;
            }
            else if (serverStep == 2 && Time.unscaledTime > serverActionAt)
            {
                Check(hitObserved, "server-skill-hit-passes-existing-damage-policy");
                victim.GetComponent<DamageReceiver>().DamageTaken -= ObserveHit;
                hitObserved = false;
                victim.GetComponent<CharacterStats>().ResetToFull();
                victim.GetComponent<DamageReceiver>().DamageTaken += ObserveNormalHit;
                attacker.GetComponent<NetworkPlayerCombat>().TickIntent(new NetworkPlayerInput { Attack = true, LightAttackPress = 1 }, Vector3.forward, false);
                serverStep = 3; serverActionAt = Time.unscaledTime + 1.5f;
            }
            else if (serverStep == 3 && Time.unscaledTime > serverActionAt)
            {
                Check(hitObserved, "passive-applies-to-normal-melee");
                victim.GetComponent<DamageReceiver>().DamageTaken -= ObserveNormalHit;
                if (verifyAppearance)
                    foreach (var actor in actors)
                    {
                        EquipSample(actor, "7c3f6239de33cab4d94641a03e925f76", EquipmentSlot.Chest);
                        EquipSample(actor, "b4d4a0612c1acd74d98f66ef3969959f", EquipmentSlot.MainHand);
                    }
                serverStep = 4; serverActionAt = Time.unscaledTime + (verifyAppearance ? 2f : 0f);
            }
            else if (serverStep == 4 && Time.unscaledTime > serverActionAt)
            {
                GetComponent<MultiplayerBootstrap>().ResetRoundPlayers();
                serverStep = 5;
            }
        }
        private void EquipSample(NetworkObject actor, string id, EquipmentSlot slot)
        {
            Check(actor.GetComponent<NetworkInventory>().TryAddItem(id), "grant sample equipment");
            var inventory = actor.GetComponent<Inventory>();
            int index = Enumerable.Range(0, inventory.SlotCount).First(i => inventory.GetSlot(i).ItemId == id);
            Check(actor.GetComponent<Equipment>().TryEquip(index, slot, out _), "equip sample " + slot);
        }

        private void CheckSkinMaterials(NetworkRunner runner)
        {
            if (!verifyAppearance || sawSkins) return;
            var avatars = runner.ActivePlayers.Select(owner => runner.TryGetPlayerObject(owner, out var avatar) ? avatar : null)
                .Where(avatar => avatar != null && avatar.IsValid).ToArray();
            if (avatars.Length != 2) return;
            var block = new MaterialPropertyBlock();
            foreach (var actor in avatars)
            {
                var view = actor.GetComponent<CharacterEquipmentVisual>();
                foreach (var slot in new[] { EquipmentSlot.Chest, EquipmentSlot.MainHand })
                {
                    var part = view.GetVisual(slot);
                    if (part == null) return;
                    var category = slot == EquipmentSlot.Chest ? CosmeticCategory.ArmorSkin : CosmeticCategory.WeaponSkin;
                    var skin = actor.GetComponent<NetworkTestPlayer>().Cosmetics.Get(category);
                    if (skin == null) return;
                    foreach (var renderer in part.GetComponentsInChildren<Renderer>())
                        for (int i = 0; i < renderer.sharedMaterials.Length; i++)
                        {
                            var material = renderer.sharedMaterials[i];
                            if (!material.HasProperty("_BaseColor")) continue;
                            renderer.GetPropertyBlock(block, i);
                            if (block.isEmpty) return;
                            Check(Vector4.Distance(block.GetColor("_BaseColor"), material.GetColor("_BaseColor") * skin.Color) < .001f,
                                "equipped " + slot + " material uses replicated cosmetic");
                        }
                }
            }
            sawSkins = true;
        }

        private void ObserveHit(float amount, GameObject source) =>
            CheckMeleeHit(amount, source, 2, "strike-damage-is-two-times-base-plus-passive");
        private void ObserveNormalHit(float amount, GameObject source) =>
            CheckMeleeHit(amount, source, 1, "normal-melee-includes-passive-once");

        private void CheckMeleeHit(float amount, GameObject source, int multiplier, string label)
        {
            if (source != attacker.gameObject) return;
            // Both actors are unarmed for these swings. DamageTaken reports post-PvP damage.
            var match = NetworkMatchPacing.MatchFor(attacker.Runner);
            float expected = (25 + 5) * multiplier * match.Balance.Combat.Duel(ImpactWeapon.Unarmed);
            Check(Mathf.Approximately(amount, expected), $"{label} expected={expected} actual={amount}");
            hitObserved = true;
        }
        private void LateUpdate()
        {
            if (!active || complete) return;
            var bootstrap = GetComponent<MultiplayerBootstrap>(); var runner = bootstrap.Runner;
            if (runner == null || !runner.IsRunning || !NetworkMatch.AllowsGameplay(runner)) return;
            if (runner.IsServer) ServerFixtures(runner);
            CheckSkinMaterials(runner);
            if (!runner.TryGetPlayerObject(runner.LocalPlayer, out var actor) || actor == null || !actor.IsValid) return;
            var skills = actor.GetComponent<SessionSkills>(); var network = actor.GetComponent<NetworkSessionSkills>();
            CheckComponents(skills, network);
            if (monitored.Add(network)) network.RequestResolved += (accepted, reason) => Check(accepted, "owner-rpc-result: " + reason);
            if (string.IsNullOrEmpty(skills.SessionId) || Time.unscaledTime < nextAction) return;
            nextAction = Time.unscaledTime + .4f;
            switch (localStep)
            {
                case 0:
                    if (!CheckAppearance(runner, actor)) return;
                    initialSession = skills.SessionId;
                    Check(skills.NodeCount == 21 && skills.GetDefinition(QuickStrikesNode).Branch == SkillBranch.Agility,
                        "installed-tree-with-multiple-branches");
                    Check(!skills.CanLearn(IronWallNode, out _) && skills.Specialization == null, "specialization-level-gate");
                    Check(!skills.CanLearn(QuickStrikesNode, out string prerequisite) && prerequisite.Contains("Endurance rank 2"),
                        "rank-prerequisite-blocks-purchase");
                    Check(actor.HasInputAuthority && skills.LearnedMask == 0 && skills.SkillPoints == 1, "fresh-session-owned-skill-state");
                    Check(!skills.CanLearn(1, out _) && skills.MissingRequirements(1).Contains("Level"), "level-prerequisite");
                    Check(skills.MissingRequirements(2).Contains("Vitality"), "stat-prerequisite");
                    if (!runner.IsServer)
                        Check(!skills.TryLearn(0, skills.SessionId, out _) && skills.SkillPoints == 1, "client-cannot-directly-learn");
                    Check(network.RequestLearn(0), "owner-requests-first-skill"); localStep++; break;
                case 1:
                    if (!skills.IsLearned(0) || skills.SkillPoints < 2) return;
                    Check(!skills.CanLearn(IronWallNode, out _) && skills.InvestedPoints(SkillBranch.Warrior) == 1,
                        "one-warrior-point-is-insufficient");
                    Check(!skills.TryLearn(0, "old-session", out _), "stale-session-rejected");
                    Check(network.RequestLearn(1), "owner-requests-defense"); localStep++; break;
                case 2:
                    if (!skills.IsLearned(1)) return;
                    Check(network.RequestLearn(2), "owner-requests-passive"); localStep++; break;
                case 3:
                    if (skills.LearnedMask != 7) return;
                    Check(!skills.CanActivate(2, out _), "passive-cannot-be-cast");
                    if (!runner.IsServer)
                        Check(!skills.TryActivate(0, skills.SessionId, out _) && Mathf.Approximately(skills.ModifyMeleeDamage(25), 25), "replica-cannot-apply-effects");
                    initialStamina = actor.GetComponent<CharacterStats>().MaxStamina;
                    Check(network.RequestLearn(EnduranceNode), "warrior-invests-in-agility"); localStep++; break;
                case 4:
                    if (skills.GetRank(EnduranceNode) != 1) return;
                    Check(!skills.CanLearn(QuickStrikesNode, out _), "rank-one-does-not-unlock-rank-two-gate");
                    Check(network.RequestLearn(EnduranceNode), "owner-requests-second-rank"); localStep++; break;
                case 5:
                    if (skills.GetRank(EnduranceNode) != 2) return;
                    if (!Mathf.Approximately(actor.GetComponent<CharacterStats>().MaxStamina, initialStamina + 24)) return;
                    Check(skills.CanLearn(QuickStrikesNode, out _), "rank-two-unlocks-node-and-stamina-replicates");
                    Check(skills.CanLearn(IronWallNode, out _) && skills.CanLearn(WindrunnerNode, out _),
                        "hybrid-can-choose-either-specialization");
                    Check(network.RequestLearn(IronWallNode), "owner-chooses-iron-wall"); localStep++; break;
                case 6:
                    if (!skills.IsLearned(IronWallNode)) return;
                    Check(skills.Specialization == skills.GetDefinition(IronWallNode) && skills.SkillPoints == 0
                        && Mathf.Approximately(skills.GetBonus(SkillEffect.Poise), 14)
                        && Mathf.Approximately(skills.CostMultiplier(SkillEffect.GuardEfficiency), .9f)
                        && !skills.CanLearn(WindrunnerNode, out var blocked) && blocked.Contains("Iron Wall"),
                        "specialization-bonuses-and-exclusion-replicate");
                    Check(network.RequestActivate(0), "owner-requests-strike"); localStep++; break;
                case 7:
                    if (skills.CooldownRemaining(0) <= 0 || actor.GetComponent<NetworkPlayerCombat>().AttackBusy
                        || actor.GetComponent<NetworkPlayerCombat>().IsBusy) return;
                    Check(actor.GetComponent<CharacterStats>().CurrentMana < actor.GetComponent<CharacterStats>().MaxMana, "mana-payment-replicated");
                    Check(!skills.CanActivate(0, out _), "cooldown-prevents-recast");
                    Check(network.RequestActivate(1), "owner-requests-guard"); localStep++; break;
                case 8:
                    if (skills.GuardRemaining <= 0) return;
                    Check(skills.CooldownRemaining(1) > 0, "defensive-effect-and-cooldown-replicated"); localStep++; break;
                case 9:
                    if (skills.SessionId == initialSession || !CheckAppearance(runner, actor)) return;
                    if (verifyAppearance) Check(sawSkins, "both avatars showed armor and weapon skin on equipped meshes");
                    Check(skills.LearnedMask == 0 && skills.SkillPoints == 1 && skills.GuardRemaining == 0
                        && skills.Specialization == null && skills.GetBonus(SkillEffect.Poise) == 0
                        && skills.GetRank(EnduranceNode) == 0 && skills.CooldownRemaining(0) == 0
                        && skills.CooldownRemaining(1) == 0, "new-session-clears-all-skills-and-cooldowns");
                    complete = true; Debug.Log("[SkillsComplete] server=" + runner.IsServer); break;
            }
        }
        private void CheckComponents(SessionSkills skills, NetworkSessionSkills network)
        { if (skills == null || network == null) Check(false, "spawn-prefab-has-skill-components"); }
#endif
    }
}
