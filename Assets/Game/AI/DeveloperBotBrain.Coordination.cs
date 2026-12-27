#if UNITY_EDITOR || DEBUG
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    public sealed partial class DeveloperBotBrain
    {
        private TeamPing order;
        private bool playerOrder;
        private float nextReport, nextBossRally;
        private Vector3 ownGate;
        private bool hasGate;

        private bool HasOrder => order.Expires > player.Runner.Tick.Raw && order.Team == player.Team;
        public int CommandSource => HasOrder && playerOrder ? order.Source : 0;
        public string TeamCall => HasOrder ? order.Kind.ToString() : "-";

        private bool NearHome(Vector3 point) =>
            hasOwnFortress && Planar(point - ownFortress).sqrMagnitude <= 16 * 16 ||
            hasGate && Planar(point - ownGate).sqrMagnitude <= 11 * 11;

        internal bool CanRespond(TeamPing ping, bool human, out float distance)
        {
            distance = Distance(ping.Position);
            if (stats.IsDead || ping.Team != player.Team || !BotTeamRules.InReach(ping.Kind, human, distance, Health, Stamina))
                return false;
            if (!human && (Goal == DeveloperBotGoal.Retreat ||
                Goal == DeveloperBotGoal.DefendFortress && ping.Kind != TeamPingKind.Danger)) return false;
            if (HasOrder && order.Round == ping.Round &&
                BotTeamRules.Priority(order.Kind, playerOrder) > BotTeamRules.Priority(ping.Kind, human)) return false;
            return ping.Kind == TeamPingKind.Retreat || spawnService == null || spawnService.AllowsSpawn(player.Team, ping.Position);
        }

        internal void Receive(TeamPing ping, bool human)
        {
            order = ping;
            playerOrder = human;
            // Apply the order on the next normal decision, preserving difficulty timing.
        }

        private void Report(TeamPingKind kind, Vector3 position, bool rally = false)
        {
            if (service == null || age < nextReport) return;
            var match = NetworkMatchPacing.MatchFor(player.Runner);
            if (match == null || !match.CanPlay) return;
            nextReport = age + 1.5f;
            float lifetime = kind == TeamPingKind.Enemy ? 2.5f : 5f;
            int expires = player.Runner.Tick.Raw + Mathf.CeilToInt(lifetime / player.Runner.DeltaTime);
            var ping = new TeamPing(match.RoundNumber, player.Team, player.ParticipantNumber, kind, position, expires);
            if (service.Share(player, ping) && rally)
            {
                // Wait only if a teammate accepted. Regrouping does not count as visible support.
                Receive(ping, false);
                nextBossRally = age + 20;
            }
        }

        private void ReportTarget(DeveloperBotGoal goal, Vector3 position)
        {
            switch (goal)
            {
                case DeveloperBotGoal.DefendFortress: Report(TeamPingKind.Danger, position); break;
                case DeveloperBotGoal.AssistAlly:
                case DeveloperBotGoal.EnemyPlayer: Report(TeamPingKind.Enemy, position); break;
                case DeveloperBotGoal.FortressGate: Report(TeamPingKind.Fortress, position); break;
                case DeveloperBotGoal.King: Report(TeamPingKind.King, position); break;
                case DeveloperBotGoal.NeutralBoss: Report(TeamPingKind.Boss, position); break;
            }
        }

        private bool FollowOrder(float danger, bool matchingTarget, DeveloperBotGoal bestGoal, float bestScore, NetworkFortressGate gate)
        {
            if (!HasOrder) return false;
            float distance = Distance(order.Position);
            if (!matchingTarget && distance <= 2 && order.Kind is not (TeamPingKind.Location or TeamPingKind.Danger))
            {
                // Once the last reported point is clear, resume normal search without circling back.
                order = default;
                return false;
            }
            if (!BotTeamRules.ShouldTravel(order.Kind, playerOrder, distance,
                danger, matchingTarget, bestGoal == DeveloperBotGoal.DefendFortress, bestScore)) return false;
            var point = order.Position;
            var goal = DeveloperBotGoal.Rally;
            if (order.Kind == TeamPingKind.Danger)
            {
                // Watch the marked area from the near side instead of running into the warning.
                var away = Planar(player.transform.position - point);
                point += Vector3.ClampMagnitude(away, 5);
                goal = NearHome(order.Position) ? DeveloperBotGoal.DefendFortress : DeveloperBotGoal.AssistAlly;
            }
            else if (order.Kind == TeamPingKind.Enemy) goal = DeveloperBotGoal.AssistAlly;
            else if (order.Kind is TeamPingKind.Fortress or TeamPingKind.King)
            {
                if (NearHome(point)) goal = DeveloperBotGoal.DefendFortress;
                else
                {
                    if (bestGoal is DeveloperBotGoal.FortressGate or DeveloperBotGoal.FortressGuard) return false;
                    if (gate != null) point = GateWaypoint(gate);
                    goal = DeveloperBotGoal.PushFortress;
                }
            }
            else if (order.Kind == TeamPingKind.Boss)
            {
                // Until a legal boss attack wins selection, rendezvous outside melee range.
                point += Vector3.ClampMagnitude(Planar(player.transform.position - point), 9);
            }
            Navigate(goal, point);
            return true;
        }

        private Vector3 GateWaypoint(NetworkFortressGate gate) => gate.transform.position + gate.transform.right * 2
            + gate.transform.forward * BotTeamRules.GateOffset(player.SpawnLane);

        private Vector3 GateApproach(Collider gate)
        {
            Vector3 position = player.transform.position;
            Vector3 nearest = gate.ClosestPoint(position);
            if (Distance(nearest) <= .85f) return nearest;
            // The authored gate spans local Z. Keep the attack point on the actual collider.
            Vector3 tangent = gate.transform.forward;
            float lateral = Vector3.Dot(position - gate.transform.position, tangent);
            return gate.ClosestPoint(position + tangent * (BotTeamRules.GateOffset(player.SpawnLane) - lateral));
        }
    }
}
#endif
