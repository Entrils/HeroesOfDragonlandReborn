using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using HeroesOfDragonland.World;

namespace HeroesOfDragonland.Multiplayer
{
    internal static class MenuSessionRoute
    {
        internal const string MenuPath = "Assets/Scenes/MainMenu.unity";
        private static bool checkedCommandLine;
        private static Func<MultiplayerBootstrap, Task> pending;
        internal static bool Loading { get; private set; }
        internal static bool OwnsBattlefield { get; private set; }
        internal static string Notice { get; private set; }
        private static OnlineSessionKind? resumeQueue;
        internal static bool AtMenu => SceneManager.GetActiveScene().path == MenuPath;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            checkedCommandLine = false;
            pending = null;
            Loading = OwnsBattlefield = false;
            Notice = "";
            resumeQueue = null;
        }

        internal static OnlineSessionKind? TakeQueue()
        {
            var kind = resumeQueue;
            resumeQueue = null;
            return kind;
        }

        internal static AsyncOperation EnterQueue(Func<MultiplayerBootstrap, Task> attach)
        {
            if (!AtMenu || Loading) return null;
            var operation = Load(TutorialProgress.BattlefieldPath);
            if (operation == null) return null;
            pending = attach;
            OwnsBattlefield = true;
            return operation;
        }

        internal static void RestartQueue(OnlineSessionKind kind)
        {
            resumeQueue = kind;
            pending = null;
            ReturnHome();
        }

        internal static void Enter(Func<MultiplayerBootstrap, Task> request)
        {
            if (!AtMenu || Loading) return;
            if (Load(TutorialProgress.BattlefieldPath) == null) return;
            pending = request;
            OwnsBattlefield = true;
        }

        internal static bool StartPending(MultiplayerBootstrap bootstrap)
        {
            var request = pending;
            pending = null;
            if (request == null) return false;
            _ = request(bootstrap);
            return true;
        }

        internal static bool TryCommandLineStartup()
        {
            if (checkedCommandLine || Loading) return false;
            checkedCommandLine = true;
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-hodrMode") < 0
#if UNITY_EDITOR || DEBUG
                && Array.IndexOf(args, "-hodrSoak") < 0
#endif
            ) return false;
            return Load(TutorialProgress.BattlefieldPath) != null;
        }

#if UNITY_EDITOR || DEBUG
        // Standalone QA players can start in a dedicated fixture scene or arrive from the title scene.
        internal static void WhenSessionSceneLoaded(Action install)
        {
            if (!AtMenu) { install(); return; }
            SceneManager.sceneLoaded += OnLoaded;
            void OnLoaded(Scene scene, LoadSceneMode mode)
            {
                SceneManager.sceneLoaded -= OnLoaded;
                if (scene.path == TutorialProgress.BattlefieldPath) install();
            }
        }
#endif

        internal static void Train()
        {
            if (AtMenu && !Loading) Load(TutorialProgress.ScenePath);
        }

        internal static void ReturnHome(string notice = "")
        {
            if (Loading || AtMenu) return;
            if (Load(MenuPath) == null) return;
            Notice = notice;
            OwnsBattlefield = false;
        }

        private static AsyncOperation Load(string path)
        {
            var operation = SceneManager.LoadSceneAsync(path, LoadSceneMode.Single);
            if (operation == null) return null;
            Loading = true;
            SceneManager.sceneLoaded += OnLoaded;
            return operation;
        }

        private static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= OnLoaded;
            Loading = false;
        }
    }
}
