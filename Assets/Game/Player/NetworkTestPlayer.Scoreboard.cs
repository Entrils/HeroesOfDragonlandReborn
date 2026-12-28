using Fusion;

namespace HeroesOfDragonland.Multiplayer
{
    // Public, read-only projection of the current round. Nothing here exposes bag slots.
    public sealed partial class NetworkTestPlayer
    {
        [Networked] public NetworkString<_32> ScoreName { get; private set; }
        [Networked] public int ScoreKills { get; private set; }
        [Networked] public int ScoreDeaths { get; private set; }
        [Networked] public int ScoreAssists { get; private set; }
        [Networked] public int PingMilliseconds { get; private set; }

        internal void PublishScore(MatchStatistics stats)
        {
            if (!HasStateAuthority || !Runner.IsServer) return;
            ScoreKills = stats.Kills;
            ScoreDeaths = stats.Deaths;
            ScoreAssists = stats.Assists;
        }

        internal void SamplePing()
        {
            if (!HasStateAuthority || !Runner.IsServer || IsBot || IsSuspended
                || Object.InputAuthority == PlayerRef.None || !NetworkParticipant.IsAdmitted(Object)) return;
            PingMilliseconds = Object.InputAuthority == Runner.LocalPlayer ? 0
                : ScoreboardRules.Ping(Runner.GetPlayerRtt(Object.InputAuthority));
        }
    }
}
