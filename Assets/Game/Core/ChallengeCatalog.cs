using System;
using System.Collections.Generic;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Cosmetics;
using HeroesOfDragonland.Multiplayer;
using UnityEngine;

namespace HeroesOfDragonland.Profiles
{
    public enum ChallengeCadence { Daily, Weekly, LongTerm }
    public enum ChallengeMetric { CampsCleared, Wins, PlayerKills, BossKills, WeaponTypes, Assists, KingKills }

    [CreateAssetMenu(menuName = "Heroes of Dragonland/Challenge Catalog")]
    public sealed class ChallengeCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Definition
        {
            [SerializeField] private string id, description;
            [SerializeField] private ChallengeCadence cadence;
            [SerializeField] private ChallengeMetric metric;
            [SerializeField, Min(1)] private int target;
            [SerializeField, Min(0)] private int accountXp, cosmeticCurrency;
            [SerializeField] private string cosmeticId;
            public string Id => id;
            public string Description => description;
            public ChallengeCadence Cadence => cadence;
            public ChallengeMetric Metric => metric;
            public int Target => target;
            public int AccountXp => accountXp;
            public int CosmeticCurrency => cosmeticCurrency;
            public string CosmeticId => cosmeticId;
        }

        [SerializeField, Min(1)] private int dailyRounds, weeklyRounds;
        [SerializeField] private Definition[] definitions = Array.Empty<Definition>();
        public IReadOnlyList<Definition> Definitions => Array.AsReadOnly(definitions);
        public int WindowRounds(ChallengeCadence cadence) => cadence == ChallengeCadence.Daily ? dailyRounds : weeklyRounds;

        internal static ChallengeCatalog Load()
        {
            var catalog = Resources.Load<ChallengeCatalog>("Dragonland/Challenges");
            if (catalog != null && catalog.TryValidate()) return catalog;
            Debug.LogError("[Challenges] Missing or invalid Dragonland/Challenges catalog.");
            return null;
        }

        public bool TryValidate()
        {
            if (dailyRounds <= 0 || weeklyRounds <= dailyRounds || definitions == null || definitions.Length == 0) return false;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in definitions)
                if (row == null || string.IsNullOrWhiteSpace(row.Id) || !ids.Add(row.Id) || string.IsNullOrWhiteSpace(row.Description)
                    || !Enum.IsDefined(typeof(ChallengeCadence), row.Cadence) || !Enum.IsDefined(typeof(ChallengeMetric), row.Metric)
                    || row.Target <= 0 || (row.Metric == ChallengeMetric.WeaponTypes && row.Target > WeaponChallengeMask.Count(WeaponChallengeMask.All))
                    || row.AccountXp < 0 || row.CosmeticCurrency < 0
                    || (!string.IsNullOrEmpty(row.CosmeticId) && CosmeticCatalog.Find(row.CosmeticId) is not { StartsUnlocked: false })) return false;
            return true;
        }
    }

    internal static class WeaponChallengeMask
    {
        internal const int All = (1 << (int)ImpactWeapon.Sword) | (1 << (int)ImpactWeapon.Greatsword)
            | (1 << (int)ImpactWeapon.Spear) | (1 << (int)ImpactWeapon.Staff) | (1 << (int)ImpactWeapon.Bow);
        internal static int For(ImpactWeapon weapon) => weapon is >= ImpactWeapon.Sword and <= ImpactWeapon.Bow ? 1 << (int)weapon : 0;
        internal static int Count(int mask)
        {
            int count = 0;
            for (int bits = mask & All; bits != 0; bits &= bits - 1) count++;
            return count;
        }
    }

    [Serializable]
    public sealed class ChallengeData
    {
        [Serializable]
        internal sealed class Entry
        {
            public string id;
            public int progress, weaponMask;
            public bool rewarded;
        }

        [SerializeField] internal int dailyRounds, weeklyRounds;
        [SerializeField] internal long cosmeticCurrency;
        [SerializeField] internal List<Entry> entries = new();
    }

    public sealed class ChallengeProgression
    {
        private readonly ChallengeCatalog catalog;
        private readonly ChallengeData data;

        internal ChallengeProgression(ChallengeData data, ChallengeCatalog catalog)
        {
            this.data = data;
            this.catalog = catalog;
            data.entries ??= new List<ChallengeData.Entry>();
            data.dailyRounds = Math.Max(0, data.dailyRounds);
            data.weeklyRounds = Math.Max(0, data.weeklyRounds);
            data.cosmeticCurrency = Math.Max(0, data.cosmeticCurrency);
        }

        public long CosmeticCurrency => data.cosmeticCurrency;
        public IReadOnlyList<ChallengeCatalog.Definition> Definitions => catalog != null
            ? catalog.Definitions : Array.Empty<ChallengeCatalog.Definition>();
        public (int Progress, bool Rewarded) Status(string id) =>
            data.entries.Find(entry => entry != null && entry.id == id) is { } entry ? (entry.progress, entry.rewarded) : default;
        public int RoundsRemaining(ChallengeCadence cadence)
        {
            if (catalog == null || cadence == ChallengeCadence.LongTerm) return 0;
            int rounds = cadence == ChallengeCadence.Daily ? data.dailyRounds : data.weeklyRounds;
            return Math.Max(0, catalog.WindowRounds(cadence) - rounds);
        }

        internal long RecordRound(bool victory, MatchStatistics stats, CosmeticCollection cosmetics)
        {
            if (catalog == null) return 0;
            ResetIfDue(ChallengeCadence.Daily, ref data.dailyRounds);
            ResetIfDue(ChallengeCadence.Weekly, ref data.weeklyRounds);
            long experience = 0;
            foreach (var definition in catalog.Definitions)
            {
                var entry = data.entries.Find(row => row != null && row.id == definition.Id);
                if (entry == null) data.entries.Add(entry = new ChallengeData.Entry { id = definition.Id });
                if (entry.rewarded) continue;
                if (definition.Metric == ChallengeMetric.WeaponTypes)
                {
                    entry.weaponMask |= stats.DamagedWithWeapons;
                    entry.progress = Math.Min(definition.Target, WeaponChallengeMask.Count(entry.weaponMask));
                }
                else entry.progress = (int)Math.Min(definition.Target, (long)Math.Max(0, entry.progress) + Count(definition.Metric, victory, stats));
                if (entry.progress < definition.Target) continue;
                entry.rewarded = true;
                experience = AccountProgressionDefinition.AddExperience(experience, definition.AccountXp);
                data.cosmeticCurrency = AccountProgressionDefinition.AddExperience(data.cosmeticCurrency, definition.CosmeticCurrency);
                if (!string.IsNullOrEmpty(definition.CosmeticId)) cosmetics.GrantWithoutSaving(definition.CosmeticId);
            }
            data.dailyRounds++;
            data.weeklyRounds++;
            return experience;
        }

        private void ResetIfDue(ChallengeCadence cadence, ref int rounds)
        {
            if (rounds < catalog.WindowRounds(cadence)) return;
            foreach (var definition in catalog.Definitions)
                if (definition.Cadence == cadence) data.entries.RemoveAll(entry => entry != null && entry.id == definition.Id);
            rounds = 0;
        }

        private static int Count(ChallengeMetric metric, bool victory, MatchStatistics stats) => metric switch
        {
            ChallengeMetric.CampsCleared => stats.CampsCleared,
            ChallengeMetric.Wins => victory ? 1 : 0,
            ChallengeMetric.PlayerKills => stats.Kills,
            ChallengeMetric.BossKills => stats.BossesKilled,
            ChallengeMetric.Assists => stats.Assists,
            ChallengeMetric.KingKills => stats.KingsKilled,
            _ => 0
        };
    }
}
