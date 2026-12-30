using Fusion;
using HeroesOfDragonland.Teams;
using HeroesOfDragonland.World.Camps;

namespace HeroesOfDragonland.Multiplayer
{
    public sealed partial class NetworkMatch
    {
        [Networked] internal TeamId WardenVictor { get; private set; }
        [Networked] private float WardenEventUntil { get; set; }
        [Networked] private float BlessingUntil { get; set; }
        [Networked] internal NetworkBool WardenAlive { get; private set; }
        internal bool WardenAnnouncement => CanPlay && PlayingSeconds < WardenEventUntil;

        internal float BlessingLeft(TeamId team) => BattlefieldRules.BlessingTime(CanPlay,
            team != TeamId.Unassigned && team == WardenVictor, BlessingUntil, PlayingSeconds);

        internal void WardenChanged(NetworkCamp camp, bool spawned, TeamId finisher = TeamId.Unassigned)
        {
            if (!IsServerOwner || !CanPlay || !camp || !camp.CanMutateCamp || camp.Runner != Runner ||
                camp.Definition.Difficulty != CampDifficulty.Contested || (bool)WardenAlive == spawned) return;
            WardenAlive = spawned;
            WardenEventUntil = PlayingSeconds + 6;
            WardenVictor = !spawned && WatchtowerRules.Index(finisher) >= 0 ? finisher : TeamId.Unassigned;
            BlessingUntil = WardenVictor != TeamId.Unassigned ? PlayingSeconds + BattlefieldRules.BlessingSeconds : 0;
        }

        private void ResetWarden()
        {
            WardenVictor = TeamId.Unassigned;
            WardenAlive = false;
            WardenEventUntil = BlessingUntil = 0;
        }
    }
}
