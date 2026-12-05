#if UNITY_EDITOR || DEBUG
using System;
using HeroesOfDragonland.World;
using HeroesOfDragonland.Cosmetics;
using HeroesOfDragonland.Platform;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Presentation;
using UnityEngine;

namespace HeroesOfDragonland.Profiles
{
    public static class ProfileAcceptanceProbe
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Run()
        {
            if (!LocalPlayerProfile.IsTestProfile) return;
            var args = Environment.GetCommandLineArgs();
            var profile = LocalPlayerProfile.Current;
            if (Array.IndexOf(args, "-hodrAchievementSeed") >= 0)
            {
                string id = Guid.NewGuid().ToString("N");
                var stats = new MatchStatistics { HighestLevel = 1, Kills = 1, CampsCleared = 10, KingsKilled = 1, BossesKilled = 1 };
                bool accepted = profile.RecordRound(id, true, 15f, stats) && !profile.RecordRound(id, true, 15f, stats);
                if (accepted) Debug.Log("[AchievementCheck] PASS seed and duplicate rejection");
                Application.Quit(accepted ? 0 : 1);
                return;
            }
            if (Array.IndexOf(args, "-hodrAchievementVerify") >= 0)
            {
                bool validAchievements = profile.Data.Totals.Matches == 1 && profile.Data.Totals.CampsCleared == 10
                    && profile.AchievementIds.Count == AchievementRules.Catalog.Count;
                foreach (var definition in AchievementRules.Catalog) validAchievements &= profile.HasAchievement(definition.Id);
                if (validAchievements) Debug.Log("[AchievementCheck] PASS all six achievements after restart");
                Application.Quit(validAchievements ? 0 : 1);
                return;
            }
            if (Array.IndexOf(args, "-hodrProfileSeed") >= 0)
            {
                profile.Rename("QA Knight");
                profile.Data.Settings.MouseSensitivity = 1.5f;
                profile.Data.Settings.MusicVolume = .25f;
                profile.Data.Cosmetics.BannerId = "qa-banner";
                profile.SetAppearance(FixtureAppearance());
                var collection = profile.CosmeticItems;
                if (collection.Owns("icon.crown") || collection.Equip("icon.crown") || !collection.Grant("icon.crown")
                    || !collection.Equip("icon.crown") || !collection.Equip("weapon.ember") || !collection.Equip("weapon.frost"))
                    throw new InvalidOperationException("[ProfileCheck] FAIL cosmetic ownership or equipping");
                collection.Equip("banner.dawn");
                collection.Unequip(CosmeticCategory.Banner);
                TutorialProgress.Complete();
            }
            if (Array.IndexOf(args, "-hodrProfileVerify") < 0) return;
            var data = profile.Data;
            bool valid = data.DisplayName == "QA Knight" && TutorialProgress.TutorialCompleted
                && data.Settings.MouseSensitivity == 1.5f && data.Settings.MusicVolume == .25f
                && profile.Appearance.Code == FixtureAppearance().Code && data.Cosmetics.BannerId == "qa-banner" && data.Totals.Matches == 2
                && profile.CosmeticItems.Owns("icon.crown") && profile.CosmeticItems.Equipped(CosmeticCategory.ProfileIcon)?.Id == "icon.crown"
                && profile.CosmeticItems.Owns("weapon.ember") && profile.CosmeticItems.Equipped(CosmeticCategory.WeaponSkin)?.Id == "weapon.frost"
                && profile.CosmeticItems.Equipped(CosmeticCategory.Banner) == null
                && profile.Account.Experience >= 195 && profile.Account.Level >= 2 && data.Totals.MatchSeconds >= 6
                && profile.HasAchievement(AchievementRules.FirstVictory) && profile.HasAchievement(AchievementRules.DeathlessVictory)
                && profile.HasAchievement(AchievementRules.EnemyKing) == (data.Totals.KingsKilled > 0)
                && !profile.HasAchievement(AchievementRules.EnemyPlayerKill) && !profile.HasAchievement(AchievementRules.TenCamps)
                && data.Totals.Wins == 1 && data.Totals.Losses == 1 && data.RecordedRounds.Count == 2
                && !profile.RecordRound(data.RecordedRounds[0], true, 8, new MatchStatistics { Kills = 8, HighestLevel = 1 });
            if (!valid) { Debug.LogError("[ProfileCheck] FAIL persisted cosmetics, settings, results or round deduplication"); Application.Quit(1); }
            else { Debug.Log("[ProfileCheck] PASS settings, tutorial, cosmetic selections, achievements, wins/losses and deduplication after restart"); Application.Quit(); }
        }

        private static CharacterAppearance FixtureAppearance() => default(CharacterAppearance)
            .With(AppearanceSlot.Body, 2).With(AppearanceSlot.Face, 1).With(AppearanceSlot.Hairstyle, 1)
            .With(AppearanceSlot.HairColor, 3).With(AppearanceSlot.SkinTone, 2).With(AppearanceSlot.EyeColor, 1)
            .With(AppearanceSlot.Voice, 2).With(AppearanceSlot.Emblem, 3);

        private sealed class MemoryProfileStore : IProfileStore
        {
            internal string Json = "{\"DisplayName\":\"Legacy\",\"Totals\":{\"Matches\":4,\"ExperienceEarned\":900,\"HighestLevel\":7,\"PlayerDamage\":400}}";
            internal int Writes;
            public ProfileData Load() => JsonUtility.FromJson<ProfileData>(Json);
            public void Save(ProfileData profile) { Json = JsonUtility.ToJson(profile); Writes++; }
        }

        public static void ValidateAccountProgression()
        {
            static void Check(bool success, string check)
            {
                if (!success) throw new InvalidOperationException("[AccountProgression] " + check);
            }

            var store = new MemoryProfileStore();
            var profile = new PlayerProfile(store);
            Check(profile.Account.Experience == 0 && profile.Account.Level == 1 && profile.Data.Totals.Matches == 4, "legacy profile initialization");
            Check(!profile.CosmeticItems.Equip("banner.borderwood"), "milestone starts locked");
            string first = Guid.NewGuid().ToString("N");
            var round = new MatchStatistics { HighestLevel = 9, ExperienceEarned = 900, PlayerDamage = 400, DamageTaken = 55,
                Healing = 30, KingDamage = 100, ItemsAcquired = 10, CampsCleared = 50, BossesKilled = 8, KingsKilled = 2 };
            Check(profile.RecordRound(first, true, 600, round) && profile.Account.Experience == 430
                && profile.Account.Level == 3 && profile.CosmeticItems.Owns("banner.borderwood") && store.Writes == 1,
                "completion, victory, capped objectives and unlock save together");
            Check(!profile.RecordRound(first.ToUpperInvariant(), true, 600, round) && store.Writes == 1, "duplicate receipt");
            Check(profile.RecordRound(Guid.NewGuid().ToString("N"), false, 600, new MatchStatistics { HighestLevel = 1 })
                && profile.Account.Experience == 510, "loss still grants completion XP");
            Check(profile.CosmeticItems.Equip("banner.borderwood")
                && CosmeticVisualLoadout.TryDecode(profile.CosmeticItems.VisualLoadout.Packed, out var visuals)
                && visuals.Get(CosmeticCategory.Banner)?.Id == "banner.borderwood", "visual banner round trip");
            for (int i = 0; i < 130; i++) profile.RecordRound(Guid.NewGuid().ToString("N"), true, 600, round);
            Check(profile.Account.Level == 8 && profile.Account.NextLevelExperience == null
                && profile.CosmeticItems.Equip("emblem.flame") && profile.CosmeticItems.Equip("title.vanguard"), "higher milestones and titles");
            var restored = new PlayerProfile(store);
            Check(restored.Account.Experience == profile.Account.Experience
                && restored.CosmeticItems.Equipped(CosmeticCategory.Title)?.Id == "title.vanguard"
                && !restored.RecordRound(first, true, 600, round), "persisted progression, title and old receipt deduplication");
            foreach (string field in new[] { "HighestLevel", "ExperienceEarned", "PlayerDamage", "DamageTaken", "Healing", "KingDamage", "ItemsAcquired" })
                Check(!store.Json.Contains("\"" + field + "\""), "transient field omitted: " + field);
            Debug.Log("[AccountProgression] PASS legacy profile, rewards, caps, receipt deduplication, visual unlocks and persistence.");
        }

        public static void ValidateChallenges()
        {
            static void Check(bool success, string check)
            {
                if (!success) throw new InvalidOperationException("[Challenges] " + check);
            }

            var store = new MemoryProfileStore();
            var profile = new PlayerProfile(store);
            const string weaponGoal = "weekly.weapons";
            int sword = WeaponChallengeMask.For(Combat.ImpactWeapon.Sword);
            int bow = WeaponChallengeMask.For(Combat.ImpactWeapon.Bow);
            int spear = WeaponChallengeMask.For(Combat.ImpactWeapon.Spear);
            Check(WeaponChallengeMask.For(Combat.ImpactWeapon.Unarmed) == 0
                && WeaponChallengeMask.For(Combat.ImpactWeapon.Magic) == 0, "non-weapon impacts excluded");
            string first = Guid.NewGuid().ToString("N");
            var swordRound = new MatchStatistics { HighestLevel = 1, CampsCleared = 5, Kills = 6, Assists = 2, DamagedWithWeapons = sword };
            Check(profile.RecordRound(first, true, 300, swordRound) && store.Writes == 1
                && profile.Account.Experience == 175 && profile.Challenges.CosmeticCurrency == 10, "daily progress and reward saved together");
            Check(!profile.RecordRound(first, true, 300, swordRound) && store.Writes == 1, "duplicate cannot advance challenge");
            Check(!profile.RecordRound(Guid.NewGuid().ToString("N"), true, 300,
                new MatchStatistics { HighestLevel = 1, DamagedWithWeapons = int.MinValue }), "invalid weapon receipt denied");
            Check(profile.RecordRound(Guid.NewGuid().ToString("N"), true, 300,
                new MatchStatistics { HighestLevel = 1, Kills = 4, Assists = 2, DamagedWithWeapons = sword | bow })
                && profile.Challenges.Status(weaponGoal) == (2, false)
                && profile.Challenges.Status("weekly.kills") == (10, true)
                && profile.Challenges.Status("weekly.wins") == (2, true), "unique weapon, win, kill and assist tracking");
            Check(profile.RecordRound(Guid.NewGuid().ToString("N"), false, 300,
                new MatchStatistics { HighestLevel = 1, BossesKilled = 1, KingsKilled = 1, DamagedWithWeapons = spear })
                && profile.Challenges.Status(weaponGoal) == (3, true)
                && profile.Challenges.CosmeticCurrency == 140 && profile.Account.Experience == 860
                && profile.CosmeticItems.Owns("emblem.trail"), "XP, cosmetic currency and cosmetic entitlement");
            profile = new PlayerProfile(store);
            Check(profile.Challenges.Status(weaponGoal) == (3, true) && profile.Challenges.RoundsRemaining(ChallengeCadence.Daily) == 0,
                "challenge state survives reload");
            Check(profile.RecordRound(Guid.NewGuid().ToString("N"), false, 300,
                new MatchStatistics { HighestLevel = 1, CampsCleared = 5, BossesKilled = 1 })
                && profile.Account.Experience == 1030 && profile.Challenges.Status("daily.assists") == (0, false)
                && profile.Challenges.Status("career.boss") == (1, true), "daily rollover, one-time career reward");
            for (int i = 0; i < 7; i++)
                profile.RecordRound(Guid.NewGuid().ToString("N"), false, 300, new MatchStatistics { HighestLevel = 1, DamagedWithWeapons = sword });
            Check(profile.Challenges.Status(weaponGoal) == (1, false)
                && profile.Challenges.Status("career.king") == (1, true), "weekly rollover preserves career completion");
            Debug.Log("[Challenges] PASS receipt validation, rewards, daily/weekly rollover, distinct weapons and persistence.");
        }
    }
}
#endif
