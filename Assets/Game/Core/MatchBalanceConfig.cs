using System;
using HeroesOfDragonland.Progression;
using HeroesOfDragonland.World.Camps;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    [CreateAssetMenu(menuName = "Heroes of Dragonland/Match Balance")]
    public sealed class MatchBalanceConfig : ScriptableObject
    {
        public enum Phase { Early, Mid, Late }

        [SerializeField] private MatchCombatBalance combat = new();
        public MatchCombatBalance Combat => combat;

        [Serializable]
        public struct EconomyPhase
        {
            [SerializeField, Min(0)] private float playerRewardScale;
            [SerializeField, Min(0)] private float fortressRewardScale;
            [SerializeField, Min(0.01f)] private float regularCampHealthScale;
            [SerializeField, Min(0.01f)] private float upgradedLootWeight;

            public int PlayerExperience(int baseXp) => Mathf.RoundToInt(baseXp * playerRewardScale);
            public int FortressExperience(int baseXp) => Mathf.RoundToInt(baseXp * fortressRewardScale);
            public float RegularCampHealthScale => regularCampHealthScale > 0 ? regularCampHealthScale : 1;
            public float UpgradedLootWeight => upgradedLootWeight;
            internal bool IsValid => Valid(playerRewardScale) && Valid(fortressRewardScale)
                && Valid(regularCampHealthScale) && regularCampHealthScale > 0 && Valid(upgradedLootWeight) && upgradedLootWeight > 0;
        }

        [Serializable]
        public struct CampPacing
        {
            [SerializeField] private CampDifficulty difficulty;
            [SerializeField, Min(0)] private int experience;
            [SerializeField, Min(0)] private float firstSpawnSeconds;
            [SerializeField, Min(0)] private float respawnSeconds;
            [SerializeField, Min(0)] private float lateRespawnSeconds;
            [SerializeField, Min(0)] private float rewardRadius;
            [SerializeField, Min(1)] private float lateExperienceMultiplier;
            [SerializeField, Min(0)] private float midExperienceBonus;
            [Tooltip("Zero uses the loot table's normal drop range.")]
            [SerializeField, Range(0, 32)] private int lootDropCap;
            public CampDifficulty Difficulty => difficulty;
            public int Experience(bool late) => Mathf.RoundToInt(experience * (late ? lateExperienceMultiplier : 1));
            public int Experience(Phase phase) => phase == Phase.Mid
                ? Mathf.RoundToInt(experience + midExperienceBonus) : Experience(phase == Phase.Late);
            public int LootDropCap => lootDropCap;
            public float FirstSpawnSeconds => firstSpawnSeconds;
            public float RespawnSeconds(bool late) => late ? lateRespawnSeconds : respawnSeconds;
            public float RewardRadius => rewardRadius;
            internal bool IsValid => experience >= 0 && Valid(firstSpawnSeconds) && Valid(respawnSeconds)
                && Valid(lateRespawnSeconds) && Valid(rewardRadius) && rewardRadius > 0
                && Valid(lateExperienceMultiplier) && lateExperienceMultiplier >= 1
                && Valid(midExperienceBonus) && lootDropCap >= 0 && lootDropCap <= 32;
        }

        [SerializeField] private LevelProgressionDefinition progression;
        [SerializeField] private RankedRatingSettings rankedRating = RankedRatingSettings.Default;
        public RankedRatingSettings RankedRating => rankedRating;
        [SerializeField] private MatchGoldRules gold = new();
        internal MatchGoldRules Gold => gold;
        [Header("Respawn: match age and level, identical rules for both teams")]
        [SerializeField, Min(0)] private float earlyRespawnSeconds = 5;
        [SerializeField, Min(0)] private float lateRespawnSeconds = 18;
        [SerializeField, Min(0)] private float respawnRampStartSeconds = 300;
        [SerializeField, Min(1)] private float respawnRampEndSeconds = 1200;
        [SerializeField, Min(0)] private float respawnSecondsPerLevel = .5f;
        [SerializeField, Min(0)] private float maximumRespawnSeconds = 22;
        [Header("Death: only unspent progress toward the next level can be lost")]
        [SerializeField, Range(0, 1)] private float deathProgressLossFraction;
        [SerializeField, Min(0)] private int maximumDeathExperienceLoss = 50;
        [Header("Confirmed combat attribution and rewards")]
        [SerializeField, Min(0)] private int killExperience = 60;
        [SerializeField, Min(0)] private int assistExperiencePool = 30;
        [SerializeField, Min(0)] private int guardKillExperience = 20;
        [SerializeField, Min(0)] private int guardAssistExperiencePool = 10;
        [SerializeField, Min(0)] private int bossKillExperience = 100;
        [SerializeField, Min(0)] private int bossAssistExperiencePool = 50;
        [SerializeField, Min(0)] private int gateBreachExperience;
        [SerializeField, Min(0)] private int gateAssistExperiencePool;
        [SerializeField, Min(0)] private float assistWindowSeconds = 12;
        [SerializeField, Min(0)] private float minimumContributionDamage = 1;
        [SerializeField, Min(0)] private float repeatedVictimRewardCooldown = 60;
        [Header("Visible PvE catch-up; never applied to combat stats or PvP XP")]
        [SerializeField, Min(0)] private float comebackLevelGap = .75f;
        [SerializeField, Min(0)] private float comebackBonusPerLevel = .2f;
        [SerializeField, Min(1)] private float maximumComebackMultiplier = 1.5f;
        [Header("Public late-match opportunities")]
        [SerializeField, Min(0)] private float lateMatchStartsAtSeconds = 600;
        [Header("PvPvE economy by match phase")]
        [SerializeField, Min(0)] private float midMatchStartsAtSeconds = 240;
        [SerializeField] private EconomyPhase[] economyPhases = Array.Empty<EconomyPhase>();
        [SerializeField, Min(0)] private float campContributionWindowSeconds = 60;
        [SerializeField] private CampPacing[] camps = Array.Empty<CampPacing>();
        public LevelProgressionDefinition Progression => progression;
        public int KillExperience => killExperience;
        public int AssistExperiencePool => assistExperiencePool;
        public int GuardKillExperience => guardKillExperience;
        public int GuardAssistExperiencePool => guardAssistExperiencePool;
        public int BossKillExperience => bossKillExperience;
        public int BossAssistExperiencePool => bossAssistExperiencePool;
        public int GateBreachExperience => gateBreachExperience;
        public int GateAssistExperiencePool => gateAssistExperiencePool;
        public float MidMatchStartsAtSeconds => midMatchStartsAtSeconds;
        public float AssistWindowSeconds => assistWindowSeconds;
        public float MinimumContributionDamage => minimumContributionDamage;
        public float RepeatedVictimRewardCooldown => repeatedVictimRewardCooldown;
        public float LateMatchStartsAtSeconds => lateMatchStartsAtSeconds;
        public float CampContributionWindowSeconds => campContributionWindowSeconds;
        public float DeathProgressLossPercent => deathProgressLossFraction * 100;
        public int MaximumDeathExperienceLoss => maximumDeathExperienceLoss;
        public bool IsLate(float elapsed) => elapsed >= lateMatchStartsAtSeconds;
        public Phase PhaseAt(float elapsed) => IsLate(elapsed) ? Phase.Late
            : elapsed >= midMatchStartsAtSeconds ? Phase.Mid : Phase.Early;

        public int PlayerExperience(float elapsed, int baseXp) => economyPhases?.Length == 3
            ? economyPhases[(int)PhaseAt(elapsed)].PlayerExperience(baseXp) : baseXp;
        public int FortressExperience(float elapsed, int baseXp) => economyPhases?.Length == 3
            ? economyPhases[(int)PhaseAt(elapsed)].FortressExperience(baseXp) : baseXp;
        public float CampHealthScale(float elapsed, CampDifficulty tier) => tier != CampDifficulty.Contested && economyPhases?.Length == 3
            ? economyPhases[(int)PhaseAt(elapsed)].RegularCampHealthScale : 1;
        public float LootWeight(float elapsed, CampDifficulty tier) => tier != CampDifficulty.Contested && economyPhases?.Length == 3
            ? economyPhases[(int)PhaseAt(elapsed)].UpgradedLootWeight : 1;
        public float RespawnDelay(float elapsed, int level) => Mathf.Clamp(
            Mathf.Lerp(earlyRespawnSeconds, lateRespawnSeconds, Mathf.InverseLerp(respawnRampStartSeconds, respawnRampEndSeconds, elapsed))
            + Mathf.Max(0, level - 1) * respawnSecondsPerLevel, 0, maximumRespawnSeconds);
        public long DeathExperienceLoss(long current) => Math.Min(Math.Max(0, current),
            Math.Min(maximumDeathExperienceLoss, (long)Math.Floor(Math.Max(0, current) * (double)deathProgressLossFraction)));
        public float ComebackMultiplier(float ownLevel, float opposingLevel)
        {
            float gap = opposingLevel - ownLevel;
            return gap < comebackLevelGap ? 1 : Mathf.Min(maximumComebackMultiplier, 1 + gap * comebackBonusPerLevel);
        }
        public bool TryGetCamp(CampDifficulty difficulty, out CampPacing profile)
        {
            foreach (var entry in camps) if (entry.Difficulty == difficulty) { profile = entry; return true; }
            profile = default; return false;
        }
        private static bool Valid(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0;
        public bool TryValidate(out string reason)
        {
            reason = "Invalid match balance configuration.";
            if (progression == null || !progression.TryValidate(out _) || gold == null || !gold.IsValid
                || combat == null || !combat.IsValid
                || !Valid(earlyRespawnSeconds) || !Valid(lateRespawnSeconds) || !Valid(respawnRampStartSeconds)
                || !Valid(respawnRampEndSeconds) || respawnRampEndSeconds <= respawnRampStartSeconds
                || !Valid(respawnSecondsPerLevel) || !Valid(maximumRespawnSeconds) || maximumRespawnSeconds < lateRespawnSeconds
                || !Valid(deathProgressLossFraction) || deathProgressLossFraction > 1 || maximumDeathExperienceLoss < 0
                || killExperience < 0 || assistExperiencePool < 0 || guardKillExperience < 0 || guardAssistExperiencePool < 0
                || bossKillExperience < 0 || bossAssistExperiencePool < 0 || gateBreachExperience < 0
                || gateAssistExperiencePool < 0 || !Valid(assistWindowSeconds)
                || !Valid(minimumContributionDamage) || !Valid(repeatedVictimRewardCooldown)
                || !Valid(comebackLevelGap) || !Valid(comebackBonusPerLevel) || !Valid(maximumComebackMultiplier)
                || maximumComebackMultiplier < 1 || !Valid(lateMatchStartsAtSeconds) || !Valid(campContributionWindowSeconds)
                || !Valid(midMatchStartsAtSeconds) || midMatchStartsAtSeconds >= lateMatchStartsAtSeconds
                || camps == null || camps.Length != Enum.GetValues(typeof(CampDifficulty)).Length) return false;
            if (economyPhases != null && economyPhases.Length != 0)
            {
                if (economyPhases.Length != Enum.GetValues(typeof(Phase)).Length) return false;
                foreach (var phase in economyPhases) if (!phase.IsValid) return false;
            }
            var seen = new System.Collections.Generic.HashSet<CampDifficulty>();
            foreach (var camp in camps) if (!camp.IsValid || !Enum.IsDefined(typeof(CampDifficulty), camp.Difficulty) || !seen.Add(camp.Difficulty)) return false;
            reason = null; return true;
        }
    }
}
