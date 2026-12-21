using Fusion;
using HeroesOfDragonland.Platform;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Profiles;
using HeroesOfDragonland.Presentation;
using HeroesOfDragonland.Cosmetics;
using UnityEngine;

namespace HeroesOfDragonland.UI
{
    internal sealed class MenuProfilePage
    {
        private readonly NetworkObject playerPrefab;
        private string profileName;
        private bool challengesOpen;
        private CharacterCustomizationMenu customization;
        private CosmeticCollectionMenu collection;
        internal bool IsOpen { get; private set; }
        internal bool EditingAppearance => customization != null;

        internal MenuProfilePage(NetworkObject playerPrefab) => this.playerPrefab = playerPrefab;
        internal void Close() { CloseCustomization(); IsOpen = false; }
        internal void Draw()
        {
            if (customization != null) { if (customization.Draw()) CloseCustomization(); }
            else if (collection != null) { if (collection.Draw()) CloseCustomization(); }
            else DrawProfile();
        }
        internal void Open()
        {
            profileName = LocalPlayerProfile.Current.Data.DisplayName;
            IsOpen = true;
            challengesOpen = false;
        }

        private void CloseCustomization()
        {
            customization?.Dispose();
            customization = null;
            collection?.Dispose();
            collection = null;
        }
        private static void DrawRankedRating(RankedPlayerData ranked)
        {
            GUILayout.Label($"Ranked rating {ranked.Rating}" + (ranked.Provisional ? " (provisional)" : ""));
            GUILayout.Label($"{ranked.MatchesPlayed} matches | {ranked.Wins} wins | {ranked.Losses} losses");
        }

        private void DrawProfile()
        {
            var profile = LocalPlayerProfile.Current;
            if (challengesOpen)
            {
                DrawChallenges(profile.Challenges);
                return;
            }
            var totals = profile.Data.Totals;
            DragonlandMenuSkin.Banner(L.Tr("Player profile"));
            GUILayout.Label($"Account level {profile.Account.Level}  |  {profile.Account.Experience:N0} account XP");
            if (profile.CosmeticItems.Equipped(CosmeticCategory.Title) is { } title)
                GUILayout.Label(title.Name);
            if (profile.Account.NextLevelExperience is { } next)
            {
                GUILayout.Label($"{next - profile.Account.Experience:N0} XP to level {profile.Account.Level + 1}");
                foreach (var cosmetic in profile.Account.NextUnlocks)
                    GUILayout.Label("Next unlock: " + cosmetic.Name);
            }
            DrawRankedRating(profile.Data.Ranked);
            if (GUILayout.Button(L.Tr("Challenges"))) { challengesOpen = true; }
            GUILayout.Label(L.Tr("Achievements"), DragonlandMenuSkin.Section);
            foreach (var achievement in AchievementRules.Catalog)
                GUILayout.Label((profile.HasAchievement(achievement.Id) ? "Unlocked | " : "Locked | ") + achievement.Title);
            var icon = profile.CosmeticItems.Equipped(CosmeticCategory.ProfileIcon);
            if (icon != null) CosmeticCollectionMenu.DrawBadge(icon);
            GUILayout.Label(L.Tr("Display name"));
            profileName = GUILayout.TextField(profileName, 28);
            if (GUILayout.Button(L.Tr("Save name")))
            {
                profile.Rename(profileName);
                profileName = profile.Data.DisplayName;
            }
            if (GUILayout.Button(L.Tr("Customize character")))
            {
                var prefab = playerPrefab;
                var model = prefab != null ? prefab.GetComponentInChildren<CharacterAppearanceVisual>(true) : null;
                customization = new CharacterCustomizationMenu(profile, model);
            }
            if (GUILayout.Button(L.Tr("Cosmetic collection")))
            {
                var prefab = playerPrefab;
                collection = new CosmeticCollectionMenu(profile,
                    prefab != null ? prefab.GetComponentInChildren<CharacterAppearanceVisual>(true) : null,
                    prefab != null ? prefab.GetComponent<CharacterEquipmentVisual>()?.Catalog : null,
                    prefab != null ? prefab.GetComponent<HeroesOfDragonland.InventorySystem.Inventory>()?.Catalog : null);
            }
            GUILayout.Label(profile.Data.TutorialCompleted ? "Training completed" : "Training available");
            GUILayout.Label(totals.Matches + " matches · " + totals.Wins + " wins · " + totals.Losses + " losses");
            GUILayout.Label(totals.Kills + " kills · " + totals.Deaths + " deaths");
            GUILayout.Label(totals.CampsCleared + " camps cleared · " + totals.BossesKilled + " bosses killed");
            GUILayout.Label(totals.KingsKilled + " Kings killed");
            GUILayout.Label($"{totals.Assists} assists / {totals.GuardsKilled} guards killed");
            GUILayout.Label($"{totals.BossParticipation} boss encounters / {totals.ChestsOpened} chests");
            GUILayout.Label(MatchResultsScreen.FormatDuration(totals.MatchSeconds) + " played");
            if (GUILayout.Button(L.Tr("Back"))) Close();
        }

        private void DrawChallenges(ChallengeProgression challenges)
        {
            DragonlandMenuSkin.Banner(L.Tr("Challenges"));
            GUILayout.Label($"Cosmetic currency (placeholder)  {challenges.CosmeticCurrency:N0}");
            foreach (ChallengeCadence cadence in System.Enum.GetValues(typeof(ChallengeCadence)))
            {
                GUILayout.Space(8);
                GUILayout.Label(cadence == ChallengeCadence.LongTerm ? "Long-term goals" : $"{cadence}-style");
                if (cadence != ChallengeCadence.LongTerm)
                {
                    int remaining = challenges.RoundsRemaining(cadence);
                    GUILayout.Label(remaining == 0 ? "Next completed round starts a new window" : $"{remaining} completed rounds left in this window");
                }
                foreach (var definition in challenges.Definitions)
                {
                    if (definition.Cadence != cadence) continue;
                    var state = challenges.Status(definition.Id);
                    GUILayout.Label($"{definition.Description}  {state.Progress}/{definition.Target}" + (state.Rewarded ? "  ·  Rewarded" : ""));
                    string cosmetic = CosmeticCatalog.Find(definition.CosmeticId)?.Name;
                    GUILayout.Label($"+{definition.AccountXp} account XP  ·  +{definition.CosmeticCurrency} cosmetic currency"
                        + (cosmetic == null ? "" : "  ·  " + cosmetic));
                }
            }
            if (GUILayout.Button(L.Tr("Back"))) { challengesOpen = false; }
        }
    }
}
