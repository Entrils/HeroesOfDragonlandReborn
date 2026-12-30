using System;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Progression;
using HeroesOfDragonland.Skills;
using HeroesOfDragonland.Stats;
using UnityEditor;
using UnityEngine;

internal class CommandScript : IRunCommand
{
    private static void Check(bool condition, string label)
    { if (!condition) throw new Exception("Skill validation failed: " + label); }
    public void Execute(ExecutionResult result)
    {
        Check(Application.isPlaying, "Run in Play Mode");
        var actor = new GameObject("Temporary session skill rules validation");
        actor.SetActive(false); actor.transform.position = new Vector3(5000, 1, 5000);
        var curve = ScriptableObject.CreateInstance<LevelProgressionDefinition>();
        var attack = ScriptableObject.CreateInstance<MeleeAttackDefinition>();
        result.RegisterObjectCreation(actor);
        try
        {
            var curveData = new SerializedObject(curve); var levels = curveData.FindProperty("levels"); levels.arraySize = 5;
            for (int i = 0; i < levels.arraySize; i++)
            { levels.GetArrayElementAtIndex(i).FindPropertyRelative("requiredXP").intValue = 1; levels.GetArrayElementAtIndex(i).FindPropertyRelative("progressionPoints").intValue = 3; }
            curveData.ApplyModifiedPropertiesWithoutUndo();
            var skills = actor.AddComponent<SessionSkills>(); var progression = actor.GetComponent<SessionProgression>();
            var progressionData = new SerializedObject(progression); progressionData.FindProperty("definition").objectReferenceValue = curve; progressionData.ApplyModifiedPropertiesWithoutUndo();
            var skillsData = new SerializedObject(skills);
            var tree = AssetDatabase.LoadAssetAtPath<SkillTreeDefinition>("Assets/Game/Data/Skills/SessionSkillTree.asset");
            Check(tree != null && tree.Count == 21 && tree.IsValid(), "battlefield tree");
            skillsData.FindProperty("tree").objectReferenceValue = tree;
            skillsData.ApplyModifiedPropertiesWithoutUndo();
            var melee = actor.AddComponent<MeleeAttack>(); var meleeData = new SerializedObject(melee);
            meleeData.FindProperty("definition").objectReferenceValue = attack; meleeData.ApplyModifiedPropertiesWithoutUndo();
            actor.SetActive(true); var stats = actor.GetComponent<CharacterStats>();
            Check(progression.TryBeginSession("skill-rules-a", out _), "start session");
            Check(skills.SkillPoints == 1 && skills.LearnedMask == 0, "one initial point");
            Check(!skills.TryLearn(-1, skills.SessionId, out _) && !skills.TryLearn(tree.Count, skills.SessionId, out _), "invalid indices rejected");
            Check(!skills.TryLearn(1, skills.SessionId, out _) && skills.MissingRequirements(1).Contains("Level"), "level gate");
            Check(!skills.TryActivate(0, skills.SessionId, out _) && stats.CurrentMana == stats.MaxMana, "unlearned cast has no cost");
            Check(skills.TryLearn(0, skills.SessionId, out _) && skills.SkillPoints == 0, "learn costs point");
            Check(!skills.TryLearn(0, skills.SessionId, out _), "duplicate learn rejected");
            float stamina = stats.CurrentStamina, mana = stats.CurrentMana;
            Check(skills.TryActivate(0, skills.SessionId, out _) && stats.CurrentMana == mana - 20
                && stats.CurrentStamina == stamina && melee.IsBusy, "strike pays Mana only and starts melee");
            Check(!skills.TryActivate(0, skills.SessionId, out _) && stats.CurrentMana == mana - 20, "cooldown rejects without cost");
            melee.TickAttack(2); skills.Tick(5);
            Check(stats.TrySpendMana(stats.CurrentMana) && !skills.TryActivate(0, skills.SessionId, out _)
                && !melee.IsBusy && skills.CooldownRemaining(0) == 0, "insufficient Mana has no effects");
            stats.ResetToFull();
            Check(progression.TryAddExperience(2, progression.SessionId, "rules-levels", out _)
                && skills.SkillPoints == 2, "one point per crossed level");
            Check(!skills.TryLearn(2, skills.SessionId, out _) && skills.MissingRequirements(2).Contains("Vitality"), "stat gate");
            Check(progression.TryIncreaseAttribute(ItemStat.Vitality, progression.SessionId, out _)
                && progression.TryIncreaseAttribute(ItemStat.Vitality, progression.SessionId, out _), "allocate prerequisites");
            Check(skills.TryLearn(1, skills.SessionId, out _) && skills.TryLearn(2, skills.SessionId, out _)
                && skills.SkillPoints == 0, "separate skill and attribute points");
            Check(!skills.TryActivate(2, skills.SessionId, out _) && skills.ModifyMeleeDamage(25) == 30
                && skills.ModifyMeleeDamage(25) == 30, "passive applies exactly once and cannot cast");
            mana = stats.CurrentMana;
            Check(skills.TryActivate(1, skills.SessionId, out _) && stats.CurrentMana == mana - 25 && skills.IsInvulnerable
                && stats.ApplyDamage(10) == 0, "defense spends Mana and blocks damage");
            skills.Tick(1.6f);
            Check(!skills.IsInvulnerable && stats.ApplyDamage(10) == 10, "defense expires");
            float cooldown = skills.CooldownRemaining(1); skills.Tick(float.NaN); skills.Tick(-1);
            Check(skills.CooldownRemaining(1) == cooldown, "invalid time ignored");
            skills.Tick(10); stats.ResetToFull();
            Check(skills.TryActivate(1, skills.SessionId, out _), "defense reusable after cooldown");
            Check(progression.TryBeginSession("skill-rules-b", out _) && skills.SkillPoints == 1 && skills.LearnedMask == 0
                && skills.GuardRemaining == 0 && skills.CooldownRemaining(0) == 0 && skills.CooldownRemaining(1) == 0
                && skills.ModifyMeleeDamage(25) == 25, "new session removes all skills, passive effects and timers");
            Check(!skills.TryLearn(0, "skill-rules-a", out _) && !skills.TryActivate(0, "skill-rules-a", out _), "stale session rejected");
            Check(skills.TryLearn(0, skills.SessionId, out _) && progression.TryBeginSession(skills.SessionId, out _)
                && skills.IsLearned(0) && skills.SkillPoints == 0, "same-session reset idempotent");
            int[] roots = { 6, 8, 11, 14 };
            for (int b = 0; b < roots.Length; b++)
            {
                string session = "specialization-" + b;
                int id = 17 + b, other = (b + 1) % roots.Length;
                Check(progression.TryBeginSession(session, out _) && skills.Specialization == null, "clear specialization");
                Check(progression.TryAddExperience(2, session, "early", out _)
                    && skills.TryLearn(roots[b], session, out _) && skills.TryLearn(roots[b], session, out _)
                    && !skills.TryLearn(id, session, out _) && skills.SkillPoints == 1, "level gate with two branch points");
                Check(progression.TryAddExperience(3, session, "late", out _) && !skills.TryLearn(17 + other, session, out _),
                    "wrong branch at max level");
                Check(skills.TryLearn(roots[other], session, out _) && skills.TryLearn(roots[other], session, out _)
                    && skills.CanLearn(17 + other, out _), "two eligible branches");
                var node = tree.GetNode(id);
                float first = skills.GetBonus(node.Effect), second = skills.GetBonus(node.SecondaryEffect);
                Check(skills.TryLearn(id, session, out _) && skills.Specialization == node
                    && Mathf.Approximately(skills.GetBonus(node.Effect), first + node.Magnitude)
                    && Mathf.Approximately(skills.GetBonus(node.SecondaryEffect), second + node.SecondaryMagnitude),
                    "both specialization effects apply once");
                Check(!skills.TryLearn(17 + other, session, out _) && !skills.TryLearn(id, session, out _)
                    && skills.SkillPoints == 1, "exclusive choice with unspent point");
            }
            result.Log("PASS: skill points, prerequisites, invalid requests, Mana, cooldowns, defense, four specializations and session reset.");
        }
        finally { result.DestroyObject(actor); result.DestroyObject(curve); result.DestroyObject(attack); }
    }
}
