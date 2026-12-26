using System;
using HeroesOfDragonland.AI;
using HeroesOfDragonland.Stats;
using HeroesOfDragonland.Teams;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace HeroesOfDragonland.Combat.Editor
{
    public static class FinishingBlowValidation
    {
        private static void Check(bool success, string name)
        {
            if (!success) throw new InvalidOperationException("M104 failed: " + name);
        }

        [MenuItem("Heroes of Dragonland/Combat/Run Impact and Finisher Validation (M104)")]
        public static void Run()
        {
            Check(Application.isPlaying, "Play Mode required");
            var shader = Resources.Load<Shader>("Dragonland/Impact");
            Check(shader && !ShaderUtil.ShaderHasError(shader), "impact shader");
            Trial("Enemies/Wolf", .20f, true, false, false, true);
            Trial("Enemies/Wolf", .21f, true, false, false, false);
            Trial("Enemies/Wolf", .19f, false, false, false, false);
            // Wolves have no stamina. Use a guard-capable enemy to exercise the block.
            Trial("MultiplayerPve/Knight", .19f, true, true, false, false);
            Trial("Enemies/Wolf", .19f, true, false, true, false);
            Trial("MultiplayerPve/Knight", .15f, true, false, false, true);
            Trial("Battlefield/BossKnight", .1f, true, false, false, false);
            Trial(null, .1f, true, false, false, false);
            Debug.Log("[M104] PASS threshold, heavy and light attacks, armor, block, team, boss, player and death count.");
        }

        private static void Trial(string path, float fraction, bool heavy, bool block, bool ally, bool execute)
        {
            var profile = ScriptableObject.CreateInstance<MeleeAttackDefinition>();
            var attacker = new GameObject("M104 test attacker");
            var target = new GameObject("M104 test victim");
            try
            {
                attacker.SetActive(false);
                target.SetActive(false);
                attacker.transform.position = new Vector3(700, 300, 700);
                target.transform.position = attacker.transform.position + Vector3.forward * 1.4f;
                var values = new SerializedObject(profile);
                values.FindProperty("damage").floatValue = 1;
                values.ApplyModifiedPropertiesWithoutUndo();
                var melee = attacker.AddComponent<MeleeAttack>();
                var data = new SerializedObject(melee);
                data.FindProperty("definition").objectReferenceValue = profile;
                data.ApplyModifiedPropertiesWithoutUndo();
                attacker.AddComponent<TeamIdentity>().TryConfigure(TeamId.TeamA, CombatantKind.Player);
                target.AddComponent<TeamIdentity>().TryConfigure(ally ? TeamId.TeamA : TeamId.TeamB,
                    path == null ? CombatantKind.Player : CombatantKind.NPC);
                var receiver = target.AddComponent<DamageReceiver>();
                if (path == null) target.AddComponent<MeleeAttack>();
                else
                {
                    var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/Game/Data/" + path + ".asset");
                    target.AddComponent<NavMeshAgent>().enabled = false;
                    Check(target.AddComponent<EnemyBrain>().TryConfigureSpawn(definition, true), "configure " + path);
                }
                var collider = target.AddComponent<BoxCollider>();
                collider.center = Vector3.up;
                collider.size = new Vector3(.65f, 1.8f, .65f);
                attacker.SetActive(true);
                target.SetActive(true);
                var hp = target.GetComponent<CharacterStats>();
                hp.ApplyDamage(hp.MaxHealth * (1 - fraction));
                float before = hp.CurrentHealth;
                if (block)
                {
                    var defense = target.GetComponent<CombatDefense>();
                    defense.SetBlockIntent(true, false);
                    Check(defense.IsBlocking, "guard active before contact");
                }
                bool vulnerable = FinishingBlow.Vulnerable(hp);
                int hits = 0, deaths = 0;
                DamageImpact last = default;
                DamageImpactCue cue = default;
                receiver.ContactResolved += (result, source, hit) => { hits++; cue = result; last = hit; };
                hp.Died += () => deaths++;
                Physics.SyncTransforms();
                Check(heavy ? melee.TryHeavyAttack() : melee.TryAttack(), "start attack");
                melee.TickAttack(melee.SwingDuration * .5f);
                melee.TickAttack(.01f);
                Check(hits == (ally ? 0 : 1), "one accepted contact");
                Check(deaths == (execute ? 1 : 0) && hp.IsDead == execute && last.Execution == execute,
                    $"execute {path} at {fraction}, HP {before}/{hp.MaxHealth} -> {hp.CurrentHealth}, vulnerable={vulnerable}, heavy={last.Heavy}, cue={cue}, flags={last.Flags}, deaths={deaths}");
                if (ally) Check(hp.CurrentHealth == before, "friendly fire");
                else if (block) Check(cue == DamageImpactCue.Blocked && last.Flags == ContactFlags.None, "blocked");
                else
                {
                    Check(hp.CurrentHealth < before && (last.Flags & ContactFlags.Flesh) != 0, "physical hit");
                    Check(((last.Flags & ContactFlags.Fatal) != 0) == execute, "lethal impact");
                    if (path == "MultiplayerPve/Knight") Check((last.Flags & ContactFlags.Metal) != 0, "armor");
                }
            }
            finally
            {
                target.SetActive(false);
                attacker.SetActive(false);
                UnityEngine.Object.Destroy(target);
                UnityEngine.Object.Destroy(attacker);
                UnityEngine.Object.Destroy(profile);
            }
        }
    }
}
