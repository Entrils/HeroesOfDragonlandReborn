#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HeroesOfDragonland.Abilities;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Progression;
using HeroesOfDragonland.Stats;
using UnityEditor;
using UnityEngine;

namespace HeroesOfDragonland.Combat
{
    public static class CombatBalanceValidation
    {
        private static void Check(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException("M119 " + message);
        }

        [MenuItem("Heroes of Dragonland/Battlefield/Validate M119 Combat (Play Mode)")]
        public static void Run() => Debug.Log(Report());

        public static string Report()
        {
            Check(Application.isPlaying, "Play Mode required");
            const string data = "Assets/Game/Data/";
            var balance = AssetDatabase.LoadAssetAtPath<MatchBalanceConfig>(data + "Battlefield/MatchBalance.asset");
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(data + "Items/TestItemCatalog.asset");
            var stats = AssetDatabase.LoadAssetAtPath<CharacterStatsConfig>(data + "DefaultCharacterStats.asset");
            var combat = balance.Combat;
            Check(balance.TryValidate(out var failure), failure);
            CheckLevels(balance, stats);
            Check(combat.Gate(0) > 0 && combat.Gate(0) < combat.Gate(510) && combat.Gate(510) < combat.Gate(660)
                && combat.King(0) > 0 && combat.King(600) < combat.King(900) && combat.King(900) < combat.King(1080), "siege curves");
            var report = new StringBuilder();
            var samples = new List<float>();
            foreach (var family in Enum.GetValues(typeof(WeaponArchetype)).Cast<WeaponArchetype>())
            {
                var times = new List<float>();
                foreach (string order in new[] { "Vigil", "Rime", "Briar" })
                {
                    float previous = 0;
                    foreach (ItemRarity tier in Enum.GetValues(typeof(ItemRarity)))
                    {
                        ItemDefinition Find(string name) => catalog.Items.Single(x => x.name == order + name + tier);
                        var item = Find(family.ToString());
                        var sample = Trial(item, Find("Cuirass"), family == WeaponArchetype.Bow ? Find("Quiver") : null);
                        Check(sample.power > previous, "rarity " + item.name);
                        previous = sample.power;
                        times.Add(sample.time);
                    }
                }
                report.AppendLine($"{family} n={times.Count} TTK {times.Min():F2}..{times.Max():F2}s mean {times.Average():F2}s");
                samples.AddRange(times);
            }
            int legacy = 0;
            foreach (var item in catalog.Items.Where(x => x && x.Weapon && !x.IsArsenal))
            {
                var result = Trial(item, null, null);
                report.AppendLine($"{item.name} {result.time:F2}s");
                legacy++;
            }
            foreach (string name in new[] { "FireProjectile", "HealingSpell", "MagicShield" })
            {
                var spell = AssetDatabase.LoadAssetAtPath<AbilityDefinition>(data + "Abilities/" + name + ".asset");
                float effect = spell.Magnitude * (spell.Effect == AbilityEffect.FireProjectile ? combat.Duel(ImpactWeapon.Magic) : 1);
                Check(effect > 0 && effect < stats.MaxHealth && spell.Cooldown > spell.CastTime && spell.ManaCost > 0, name);
                report.AppendLine($"{name} {effect:F1} per cast, {spell.ManaCost} mana, {spell.Cooldown}s cooldown");
            }
            samples.Sort();
            Check(samples.Count == 108 && samples.All(InBand), "arsenal TTK outside 8..15s");
            report.Append($"M119 n={samples.Count} + {legacy} legacy, median {samples[samples.Count / 2]:F2}s, in band {samples.Count(x => x >= 8 && x <= 15)}");
            return report.ToString();

            (float power, float time) Trial(ItemDefinition item, ItemDefinition cuirass, ItemDefinition quiver)
            {
                var actor = new GameObject("M119 duel fixture");
                actor.SetActive(false);
                try
                {
                    var progression = actor.AddComponent<SessionProgression>();
                    progression.ConfigureCurve(balance.Progression);
                    var inventory = actor.AddComponent<Inventory>();
                    var config = new SerializedObject(inventory);
                    config.FindProperty("catalog").objectReferenceValue = catalog;
                    config.ApplyModifiedPropertiesWithoutUndo();
                    actor.AddComponent<CharacterAttributes>();
                    var gear = actor.AddComponent<Equipment>();
                    actor.SetActive(true);
                    Check(progression.TryBeginSession("trial", out var reason), reason);
                    foreach (var requirement in item.EquipmentRequirements)
                    {
                        var stat = requirement.Stat;
                        Check(gear.TryGetRequirementValue(stat, out float value), item.name + " missing base");
                        while (value < requirement.MinimumValue)
                        {
                            if (progression.ProgressionPoints == 0 || stat == ItemStat.Level)
                                Check(progression.XPRequiredForNextLevel > 0 && progression.TryAddExperience(
                                    progression.XPRequiredForNextLevel, "trial", "level" + progression.Level, out reason), item.name + " unreachable " + reason);
                            if (stat != ItemStat.Level)
                                Check(progression.TryIncreaseAttribute(stat == ItemStat.Intelligence ? ItemStat.Mind : stat, "trial", out reason), reason);
                            Check(gear.TryGetRequirementValue(stat, out float next) && next > value, "allocation " + item.name);
                            value = next;
                        }
                    }
                    foreach (var piece in new[] { item, cuirass, quiver })
                    {
                        if (!piece) continue;
                        Check(inventory.TryAdd(piece) && gear.TryEquip(0, piece.EquipmentSlot, out reason), piece.name + " " + reason);
                    }
                    var weapon = gear.EquippedWeapon;
                    Check(weapon && gear.CanUseEquippedWeapon(out reason), reason);
                    float power = gear.GetModifiedStat(ItemStat.AttackDamage, weapon.BaseDamage);
                    if (weapon.Bow) power += gear.GetModifiedStat(ItemStat.ArrowDamage, 0);
                    float hp = gear.GetModifiedStat(ItemStat.MaxHealth, stats.MaxHealth);
                    var art = WeaponArts.Describe(item);
                    bool magic = art.Art == WeaponArt.Abyss;
                    var kind = weapon.Archetype switch
                    {
                        WeaponArchetype.Bow => ImpactWeapon.Bow,
                        WeaponArchetype.Spear => ImpactWeapon.Spear,
                        WeaponArchetype.Greatsword or WeaponArchetype.Greataxe => ImpactWeapon.Greatsword,
                        WeaponArchetype.Staff => ImpactWeapon.Staff,
                        _ => ImpactWeapon.Sword
                    };
                    float burst = power * art.Damage * (art.Art == WeaponArt.Earthsplitter ? 1 : art.Pulses);
                    burst = magic ? burst * combat.Duel(ImpactWeapon.Magic) * 100 / (100 + gear.MagicalDefense)
                        : gear.ReducePhysicalDamage(burst * combat.Duel(kind, power));
                    Check(burst > 0 && burst < hp, "art burst " + item.name);
                    float hit = gear.ReducePhysicalDamage(power * combat.Duel(kind, power));
                    var stamina = new ResourcePool(gear.GetModifiedStat(ItemStat.MaxStamina, stats.MaxStamina),
                        stats.StaminaRegenPerSecond, stats.StaminaRegenDelay);
                    return (power, TimeToKill(weapon, stamina, hp, hit));
                }
                finally { UnityEngine.Object.DestroyImmediate(actor); }
            }
        }

        private static bool InBand(float seconds) => seconds >= 8 && seconds <= 15;

        private static void CheckLevels(MatchBalanceConfig balance, CharacterStatsConfig stats)
        {
            var actor = new GameObject("M119 level fixture");
            try
            {
                var session = actor.AddComponent<SessionProgression>();
                session.ConfigureCurve(balance.Progression);
                var attributes = actor.AddComponent<CharacterAttributes>();
                Check(session.TryBeginSession("levels", out var reason), reason);
                float Health() => attributes.CalculateResourceMaximum(ItemStat.MaxHealth, stats.MaxHealth);
                Check(Health() == 100, "base HP");
                while (!session.IsMaximumLevel)
                {
                    Check(session.TryAddExperience(session.XPRequiredForNextLevel, "levels", "xp" + session.Level, out reason), reason);
                    Check(Health() == 100, "unspent points changed HP");
                }
                Check(session.Level == 6 && session.ProgressionPoints == 11, "level curve");
                for (int i = 0; i < 3; i++) Check(session.TryIncreaseAttribute(ItemStat.Vitality, "levels", out reason), reason);
                Check(Health() == 130, "Vitality");
                Check(session.TryBeginSession("reset", out reason) && Health() == 100, "session reset");
            }
            finally { UnityEngine.Object.DestroyImmediate(actor); }
        }

        // Full recovery, no animation cancels. Bow at 8m. No misses, skills, procs or active defense.
        private static float TimeToKill(WeaponDefinition weapon, ResourcePool stamina, float hp, float hit)
        {
            int index = 0;
            float ready = 0;
            for (float time = 0; time < 90; time += 1f / 64)
            {
                if (time > 0) stamina.Tick(1f / 64);
                if (time < ready) continue;
                var moves = weapon.Moveset;
                if (moves && time > ready + moves.ComboResetDelay) index = 0;
                var move = moves ? moves.GetMove(false, index) : null;
                if (!stamina.TrySpend(move?.StaminaCost ?? weapon.StaminaCost)) continue;
                float impact;
                if (weapon.Bow)
                {
                    var bow = weapon.Bow;
                    impact = bow.DrawSeconds / weapon.AttackSpeed + 8 / (bow.ProjectileSpeed * bow.BasicArrow.SpeedMultiplier);
                    ready = time + Mathf.Max(impact, (bow.DrawSeconds + bow.ReleaseSeconds) / weapon.AttackSpeed);
                    hp -= hit * bow.BasicArrow.DamageMultiplier;
                }
                else
                {
                    Check(move != null, weapon.name + " missing moveset");
                    impact = move.Profile.ActiveStartTime / move.AttackSpeed;
                    ready = time + (move.Profile.AttackDuration + move.Profile.RecoveryDuration) / move.AttackSpeed;
                    hp -= hit * move.DamageMultiplier;
                    index = (index + 1) % moves.LightAttackCount;
                }
                if (hp <= 0) return time + impact;
            }
            throw new InvalidOperationException("M119 cannot finish " + weapon.name);
        }
    }
}
#endif
