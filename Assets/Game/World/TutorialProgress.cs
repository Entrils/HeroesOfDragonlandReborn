using UnityEngine;
using HeroesOfDragonland.Multiplayer;
using UnityEngine.SceneManagement;
using HeroesOfDragonland.Profiles;

namespace HeroesOfDragonland.World
{
    public static class TutorialProgress
    {
        public const string SceneName = "TrainingGrounds";
        public const string ScenePath = "Assets/Scenes/TrainingGrounds.unity";
        public const string BattlefieldPath = "Assets/Scenes/DragonlandBattlefield.unity";
        public static bool TutorialCompleted => LocalPlayerProfile.Current.Data.TutorialCompleted;
        public static bool RecommendTutorial => !TutorialCompleted && !LocalPlayerProfile.Current.Data.TutorialSkipped;
        public static void Complete()
        {
            LocalPlayerProfile.Current.Data.TutorialCompleted = true;
            LocalPlayerProfile.Current.Save();
        }
        public static void Skip()
        {
            LocalPlayerProfile.Current.Data.TutorialSkipped = true;
            LocalPlayerProfile.Current.Save();
        }
        public static void Open() => MenuSessionRoute.Train();
        public static void ReturnToMenu()
        {
            if (SceneManager.GetActiveScene().path == ScenePath) MenuSessionRoute.ReturnHome();
        }
#if UNITY_EDITOR || DEBUG
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OpenAcceptanceScene()
        {
            if (SceneManager.GetActiveScene().name != SceneName
                && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-hodrTutorialCheck") >= 0
                && Application.CanStreamedLevelBeLoaded(ScenePath)) Open();
        }
#endif
    }
}
