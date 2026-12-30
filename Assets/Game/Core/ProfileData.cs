using System;
using System.Collections.Generic;

namespace HeroesOfDragonland.Profiles
{
    [Serializable]
    public sealed class ProfileData
    {
        public string DisplayName = "Player";
        public ProfileSettings Settings = new();
        public bool TutorialCompleted;
        public bool TutorialSkipped;
        public ProfileTotals Totals = new();
        public AccountProgressionData Account = new();
        public ChallengeData Challenges = new();
        public HeroesOfDragonland.Multiplayer.RankedPlayerData Ranked = HeroesOfDragonland.Multiplayer.RankedPlayerData.New;
        public CosmeticSelections Cosmetics = new();
        public HeroesOfDragonland.Cosmetics.CosmeticCollectionData CosmeticItems = new();
        public BuildPresetPreferences BuildPresets = new();
        [UnityEngine.SerializeField] internal List<string> RecordedRounds = new();
        [UnityEngine.SerializeField] internal List<string> UnlockedAchievements = new();
    }

    [Serializable]
    public sealed class BuildPresetPreferences
    {
        public string SelectedPresetId = "";
    }

    [Serializable]
    public sealed class ProfileSettings
    {
        public string Language = "en";
        public string VoiceLanguage = "en";
        public List<HeroesOfDragonland.Player.ControlBindingPreference> ControlBindings = new();
        public float MasterVolume = .8f, MusicVolume = .65f, EffectsVolume = .85f;
        public float MouseSensitivity = 1;
        public bool Fullscreen, VSync, ReducedResolution;
        public VideoOptions Video;
        public bool HideBlood;
        // Missing in older saves, so zero means the original full-strength feedback.
        public float CameraShakeReduction;
        public float Volume(int index) => index == 0 ? MasterVolume : index == 1 ? MusicVolume : EffectsVolume;
        internal void SetVolume(int index, float value)
        {
            if (index == 0) MasterVolume = value;
            else if (index == 1) MusicVolume = value;
            else EffectsVolume = value;
        }
    }

    [Serializable]
    public sealed class ProfileTotals
    {
        public long Matches, Wins, Losses, Kills, Deaths, CampsCleared, KingsKilled, BossesKilled;
        public long Assists, BossParticipation, ChestsOpened, GuardsKilled;
        public double MatchSeconds;
    }

    [Serializable]
    public sealed class CosmeticSelections
    {
        public string BannerId = "";
        public string AppearanceId = "";
        public int AppearanceCode;
    }
}
