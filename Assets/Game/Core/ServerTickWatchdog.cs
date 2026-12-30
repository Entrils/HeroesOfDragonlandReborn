namespace HeroesOfDragonland.Multiplayer
{
    // Use real time even when the game clock is paused or the match is stalled.
    internal struct ServerTickWatchdog
    {
        private int latest;
        private double lastProgress;

        internal void Reset(int tick, double now)
        {
            latest = tick;
            lastProgress = now;
        }

        internal NetworkConnectionState Observe(int tick, double now)
        {
            if (tick != latest) Reset(tick, now);
            double elapsed = now - lastProgress;
            if (elapsed >= 12) return NetworkConnectionState.ConnectionLost;
            if (elapsed >= 3) return NetworkConnectionState.Interrupted;
            return NetworkConnectionState.Connected;
        }
    }
}
