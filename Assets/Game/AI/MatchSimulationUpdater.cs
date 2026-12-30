#if UNITY_EDITOR || DEBUG
using Fusion;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    // Explicit headless local runs only. Fusion still dispatches each normal simulation tick.
    [DefaultExecutionOrder(-200)]
    public sealed class MatchSimulationUpdater : MonoBehaviour, INetworkRunnerUpdater
    {
        private NetworkRunner runner;
        public void Initialize(NetworkRunner instance) => runner = instance;
        public void Shutdown(NetworkRunner instance) => runner = null;
        private void Update()
        {
            if (runner) runner.UpdateInternal(.125);
        }
        private void LateUpdate()
        {
            if (runner) runner.RenderInternal();
        }
    }
}
#endif
