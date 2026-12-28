using System.Collections.Generic;
using HeroesOfDragonland.Teams;

namespace HeroesOfDragonland.World.Camps
{
    // Record positive, server-credited hits separately for each enemy. A leash
    // reset invalidates that fight only. XP and its contribution window are separate.
    internal sealed class CampLootRights<T>
    {
        private readonly Dictionary<int, Dictionary<T, TeamId>> hits = new Dictionary<int, Dictionary<T, TeamId>>();
        internal TeamId FinishingTeam { get; private set; }

        internal void Hit(int enemy, T actor, TeamId team)
        {
            if (team != TeamId.TeamA && team != TeamId.TeamB) return;
            Dictionary<T, TeamId> participants;
            if (!hits.TryGetValue(enemy, out participants))
                hits.Add(enemy, participants = new Dictionary<T, TeamId>());
            participants[actor] = team;
        }

        internal void ResetEnemy(int enemy) { hits.Remove(enemy); }

        internal void Death(int enemy, T killer, TeamId team)
        {
            // Death callbacks run in kill order, even within one simulation tick.
            FinishingTeam = team;
            Hit(enemy, killer, team);
        }

        internal HashSet<T> Winners()
        {
            var eligible = new HashSet<T>();
            foreach (var group in hits.Values)
                foreach (var hit in group)
                    if (hit.Value == FinishingTeam) eligible.Add(hit.Key);
            return eligible;
        }
    }
}
