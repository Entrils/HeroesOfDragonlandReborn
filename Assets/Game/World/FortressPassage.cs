using HeroesOfDragonland.Teams;
using UnityEngine;
using UnityEngine.AI;

namespace HeroesOfDragonland.Multiplayer
{
    // The defender's marked postern remains usable while the main gate is shut.
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class FortressPassage : MonoBehaviour
    {
        [SerializeField] private TeamId owner;
        public const string BlueArea = "Blue fortress passage";
        public const string RedArea = "Red fortress passage";

        public bool Admits(TeamId visitor) => owner is TeamId.TeamA or TeamId.TeamB && visitor == owner;

        public static int NavigationMask(TeamId visitor)
        {
            int enemyArea = NavMesh.GetAreaFromName(visitor == TeamId.TeamA ? RedArea : BlueArea);
            return enemyArea < 0 ? NavMesh.AllAreas : NavMesh.AllAreas & ~(1 << enemyArea);
        }
    }
}
