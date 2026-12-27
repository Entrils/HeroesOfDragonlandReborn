#if UNITY_EDITOR || DEBUG
namespace HeroesOfDragonland.Multiplayer
{
    // Shared by the server AI and the offline decision tests. Distances are planar metres.
    internal static class BotTeamRules
    {
        internal static float GateOffset(int lane)
        {
            return lane == 1 ? -1.6f : lane == 2 ? 1.6f : 0f;
        }

        internal static int Priority(TeamPingKind kind, bool human)
        {
            if (human) return 5;
            switch (kind)
            {
                case TeamPingKind.Danger: return 4;
                case TeamPingKind.Enemy: return 3;
                case TeamPingKind.King: return 2;
                default: return 1;
            }
        }

        internal static bool PreferResponder(float distance, int lane, float bestDistance, int bestLane)
        {
            return distance < bestDistance || distance == bestDistance && lane < bestLane;
        }

        internal static bool ReadyForBoss(float health, float stamina)
        {
            return health > .58f && stamina > .32f;
        }

        internal static bool CanEngageBoss(int support, int level, int soloLevel, float quality)
        {
            return support > 0 || level >= soloLevel && quality >= .25f;
        }

        internal static bool InReach(TeamPingKind kind, bool human, float distance, float health, float stamina)
        {
            if (kind == TeamPingKind.Retreat) return distance <= 18;
            if (health < .35f) return false;
            if (kind == TeamPingKind.Boss && !ReadyForBoss(health, stamina)) return false;
            if (human) return distance <= 42;
            switch (kind)
            {
                case TeamPingKind.Danger: return distance <= 45;
                case TeamPingKind.Enemy: return distance <= 16;
                case TeamPingKind.Boss: return distance <= 20;
                default: return distance <= 32;
            }
        }

        internal static bool Matches(TeamPingKind kind, DeveloperBotGoal goal, float distance)
        {
            switch (kind)
            {
                case TeamPingKind.Enemy:
                case TeamPingKind.Danger:
                    return distance <= 6 && (goal == DeveloperBotGoal.EnemyPlayer ||
                        goal == DeveloperBotGoal.AssistAlly || goal == DeveloperBotGoal.DefendFortress);
                case TeamPingKind.Fortress:
                case TeamPingKind.King:
                    return distance <= 10 && (goal == DeveloperBotGoal.King ||
                        goal == DeveloperBotGoal.FortressGuard || goal == DeveloperBotGoal.FortressGate);
                case TeamPingKind.Boss: return distance <= 12 && goal == DeveloperBotGoal.NeutralBoss;
                case TeamPingKind.Camp: return distance <= 8 && goal == DeveloperBotGoal.NeutralCamp;
                case TeamPingKind.Loot: return distance <= 3 &&
                    (goal == DeveloperBotGoal.Chest || goal == DeveloperBotGoal.ContestChest);
                default: return false;
            }
        }

        internal static bool ShouldTravel(TeamPingKind kind, bool human, float distance, float nearestThreat,
            bool matchingTarget, bool defendingHome, float bestScore)
        {
            if (kind == TeamPingKind.Retreat || matchingTarget || defendingHome || nearestThreat < 4) return false;
            if (kind == TeamPingKind.Location || kind == TeamPingKind.Danger) return true;
            if (distance <= 2f) return false;
            if (human) return true;
            // Cover beats farming. A distant siege call cannot pull a bot out of a nearby fight.
            return bestScore < (kind == TeamPingKind.Enemy ? 68 : 59);
        }
    }
}
#endif
