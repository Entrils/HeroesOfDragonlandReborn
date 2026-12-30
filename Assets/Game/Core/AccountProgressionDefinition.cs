using System;
using System.Collections.Generic;
using HeroesOfDragonland.Cosmetics;
using UnityEngine;

namespace HeroesOfDragonland.Profiles
{
    [CreateAssetMenu(menuName = "Heroes of Dragonland/Account Progression")]
    public sealed class AccountProgressionDefinition : ScriptableObject
    {
        [Serializable]
        private struct Milestone
        {
            [SerializeField, Min(0)] internal long TotalExperience;
            [SerializeField] internal string[] CosmeticIds;
        }

        [SerializeField, Min(0)] private int completionExperience;
        [SerializeField, Min(0)] private int victoryExperience;
        [SerializeField, Min(0)] private int campExperience, bossExperience, kingExperience;
        [SerializeField, Min(0)] private int campRewardCap, bossRewardCap, kingRewardCap;
        [SerializeField] private Milestone[] levels = Array.Empty<Milestone>();

        internal static AccountProgressionDefinition Load()
        {
            var definition = Resources.Load<AccountProgressionDefinition>("Dragonland/AccountProgression");
            if (definition != null && definition.TryValidate(out _)) return definition;
            Debug.LogError("[AccountProgression] Missing or invalid Dragonland/AccountProgression asset.");
            return null;
        }

        public bool TryValidate(out string reason)
        {
            reason = "Account XP rewards and per-round caps must be nonnegative.";
            if (completionExperience < 0 || victoryExperience < 0 || campExperience < 0 || bossExperience < 0
                || kingExperience < 0 || campRewardCap < 0 || bossRewardCap < 0 || kingRewardCap < 0) return false;
            reason = "Account levels must start at zero XP and increase strictly.";
            if (levels == null || levels.Length == 0 || levels[0].TotalExperience != 0) return false;
            long previous = -1;
            var cosmetics = new HashSet<string>(StringComparer.Ordinal);
            foreach (var level in levels)
            {
                if (level.TotalExperience <= previous) return false;
                previous = level.TotalExperience;
            }
            reason = "Each account unlock must reference a unique locked cosmetic.";
            foreach (var level in levels)
                foreach (var id in level.CosmeticIds ?? Array.Empty<string>())
                    if (CosmeticCatalog.Find(id) is not { StartsUnlocked: false } || !cosmetics.Add(id)) return false;
            reason = null;
            return true;
        }

        public long ExperienceFor(bool victory, int campsCleared, int bossesKilled, int kingsKilled)
        {
            long experience = completionExperience + (victory ? (long)victoryExperience : 0);
            experience = AddExperience(experience, Reward(campsCleared, campRewardCap, campExperience));
            experience = AddExperience(experience, Reward(bossesKilled, bossRewardCap, bossExperience));
            return AddExperience(experience, Reward(kingsKilled, kingRewardCap, kingExperience));
        }

        private static long Reward(int count, int cap, int experience) => (long)Math.Clamp(count, 0, cap) * experience;
        internal static long AddExperience(long current, long amount) => Math.Min(current, long.MaxValue - amount) + amount;

        public int LevelFor(long experience)
        {
            for (int i = levels.Length - 1; i > 0; i--)
                if (experience >= levels[i].TotalExperience) return i + 1;
            return 1;
        }

        public long? NextLevelExperience(long experience)
        {
            int currentLevel = LevelFor(experience);
            return currentLevel < levels.Length ? levels[currentLevel].TotalExperience : null;
        }

        internal float LevelFraction(long experience)
        {
            int current = LevelFor(experience);
            if (current >= levels.Length) return 1f;
            long start = levels[current - 1].TotalExperience;
            return Mathf.Clamp01((float)(experience - start) / (levels[current].TotalExperience - start));
        }

        public int UnlockLevel(string cosmeticId)
        {
            for (int i = 0; i < levels.Length; i++)
                if (levels[i].CosmeticIds != null && Array.IndexOf(levels[i].CosmeticIds, cosmeticId) >= 0) return i + 1;
            return 0;
        }

        public IEnumerable<CosmeticDefinition> UnlocksAt(int level)
        {
            if (level < 1 || level > levels.Length || levels[level - 1].CosmeticIds == null) yield break;
            foreach (var id in levels[level - 1].CosmeticIds) yield return CosmeticCatalog.Find(id);
        }
    }

    [Serializable]
    public sealed class AccountProgressionData
    {
        [SerializeField] internal long experience;
    }

    public sealed class AccountProgression
    {
        private readonly AccountProgressionData data;
        private readonly AccountProgressionDefinition definition;

        internal AccountProgression(AccountProgressionData data, AccountProgressionDefinition definition)
        {
            this.data = data;
            this.definition = definition;
            data.experience = Math.Max(0, data.experience);
        }

        public long Experience => data.experience;
        public int Level => definition != null ? definition.LevelFor(Experience) : 1;
        public long? NextLevelExperience => definition?.NextLevelExperience(Experience);
        internal float LevelFraction => definition != null ? definition.LevelFraction(Experience) : 0f;
        public int UnlockLevel(string id) => definition != null ? definition.UnlockLevel(id) : 0;
        public IEnumerable<CosmeticDefinition> NextUnlocks => definition != null
            ? definition.UnlocksAt(Level + 1) : Array.Empty<CosmeticDefinition>();

        internal void Award(bool victory, int campsCleared, int bossesKilled, int kingsKilled, CosmeticCollection cosmetics, long challengeXp)
        {
            if (definition == null) return;
            long amount = definition.ExperienceFor(victory, campsCleared, bossesKilled, kingsKilled);
            data.experience = AccountProgressionDefinition.AddExperience(data.experience, amount);
            data.experience = AccountProgressionDefinition.AddExperience(data.experience, challengeXp);
            ApplyUnlocks(cosmetics);
        }

        internal bool ApplyUnlocks(CosmeticCollection cosmetics)
        {
            if (definition == null) return false;
            bool changed = false;
            int reached = Level;
            for (int level = 1; level <= reached; level++)
                foreach (var cosmetic in definition.UnlocksAt(level))
                    changed |= cosmetics.GrantWithoutSaving(cosmetic.Id);
            return changed;
        }
    }
}
