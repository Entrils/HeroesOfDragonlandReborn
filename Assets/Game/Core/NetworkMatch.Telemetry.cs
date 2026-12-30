using System;
using System.Diagnostics;
using System.IO;
using Fusion;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Teams;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    public sealed partial class NetworkMatch
    {
        private MatchTelemetry telemetry;
        private MatchTelemetry PlayingTelemetry => IsServerOwner && State == MatchPhase.Playing ? telemetry : null;

        [Conditional("UNITY_EDITOR"), Conditional("DEBUG")]
        private void BeginTelemetry()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-no-match-telemetry") >= 0) return;
            string root = Application.persistentDataPath;
#if UNITY_EDITOR || DEBUG
            if (AutomatedMatchSimulation.Active is { FastForward: true } simulation) root = simulation.ReportPath;
#endif
            telemetry = new MatchTelemetry(new LocalMatchTelemetrySink(Path.Combine(root, "MatchTelemetry")), RoundNumber);
        }

        [Conditional("UNITY_EDITOR"), Conditional("DEBUG")]
        private void IncludeTelemetryPlayers()
        {
            if (telemetry == null) return;
            foreach (var player in profileRound.Snapshot()) telemetry.Include(player);
        }

        [Conditional("UNITY_EDITOR"), Conditional("DEBUG")]
        private void UpdateTelemetryClock()
        {
            if (telemetry != null) telemetry.Seconds = PlayingSeconds;
        }

        [Conditional("UNITY_EDITOR"), Conditional("DEBUG")]
        private void MarkTelemetryWinner()
        {
            if (telemetry != null) telemetry.Winner = Winner;
        }

        [Conditional("UNITY_EDITOR"), Conditional("DEBUG")]
        internal void EndTelemetry(TelemetryEndReason reason)
        {
            var completed = telemetry;
            if (completed == null) return;
            telemetry = null;
            if (completed.Winner is TeamId.TeamA or TeamId.TeamB) reason = TelemetryEndReason.KingDefeated;
            try { completed.Export(reason, profileRound.Snapshot()); }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogWarning("[MatchTelemetry] Local export failed (" + exception.GetType().Name + ").");
            }
        }

        private void OnApplicationQuit() => EndTelemetry(TelemetryEndReason.SessionClosed);

        [Conditional("UNITY_EDITOR"), Conditional("DEBUG")]
        private void TrackLevel(NetworkObject avatar, int level)
        {
            if (level <= 1 || telemetry == null) return;
            int participant = profileRound.For(avatar.Id).ParticipantNumber;
            if (participant > 0) telemetry.Level(participant, level);
        }

        [Conditional("UNITY_EDITOR"), Conditional("DEBUG")]
        private void TrackDamage(NetworkObject victim, GameObject source, float amount)
        {
            var active = PlayingTelemetry;
            if (active == null || source == null || !source.TryGetComponent<NetworkObject>(out var attacker)
                || !TryTelemetryPlayer(attacker, out var participant)) return;
            active.Damage(participant, amount);
            if (victim.TryGetComponent<NetworkTestPlayer>(out var defender)
                && attacker.TryGetComponent<NetworkTestPlayer>(out var player) && player.Team != defender.Team)
                active.PlayerHit();
            if (victim.TryGetComponent<NetworkFortressGate>(out var gate))
                active.FortressDamage(gate.Team, amount, gate: true, king: false);
            else if (victim.TryGetComponent<NetworkKingObjective>(out var king))
                active.FortressDamage(king.Team, amount, gate: false, king: true);
            else if (victim.TryGetComponent<NetworkFortressGuard>(out var guard))
                active.FortressDamage(guard.Team, amount, gate: false, king: false);
        }

        private bool TryTelemetryPlayer(NetworkObject actor, out int participant)
        {
            participant = 0;
            if (!NetworkParticipant.IsAdmitted(actor) || actor.Runner != Runner) return false;
            var player = profileRound.For(actor.Id);
            participant = player.ParticipantNumber;
            return participant > 0;
        }

        private static NetworkMatch TelemetryMatch(Component owner)
        {
            if (!owner.TryGetComponent<NetworkObject>(out var actor) || !actor.IsValid || !actor.Runner.IsServer) return null;
            var match = NetworkMatchPacing.MatchFor(actor.Runner);
            return match != null && match.PlayingTelemetry != null ? match : null;
        }

        [Conditional("UNITY_EDITOR"), Conditional("DEBUG")]
        internal static void TrackFrequency(Component owner, TelemetryFrequency kind, string id, long units = 1)
        {
            var match = TelemetryMatch(owner);
            if (match != null && match.TryTelemetryPlayer(owner.GetComponent<NetworkObject>(), out var participant))
                match.telemetry.Count(kind, participant, id, units);
        }

        [Conditional("UNITY_EDITOR"), Conditional("DEBUG")]
        internal static void TrackDeposit(Component owner, InventorySlot[] rewards, InventorySlot[] remaining)
        {
            var match = TelemetryMatch(owner);
            if (match != null && match.TryTelemetryPlayer(owner.GetComponent<NetworkObject>(), out var participant))
                match.telemetry.Deposit(participant, rewards, remaining);
        }

        [Conditional("UNITY_EDITOR"), Conditional("DEBUG")]
        internal static void TrackCampSpawn(NetworkCamp camp)
            => TelemetryMatch(camp)?.telemetry.CampSpawned(camp.Object.Id, camp.Definition.Difficulty, camp.CompletionCount + 1);

        [Conditional("UNITY_EDITOR"), Conditional("DEBUG")]
        internal static void TrackCampHit(NetworkCamp camp, NetworkObject source, int member, bool boss)
        {
            var match = TelemetryMatch(camp);
            if (match != null && match.TryTelemetryPlayer(source, out _))
                match.telemetry.CampHit(camp.Object.Id, member, boss, source.GetComponent<NetworkTestPlayer>().Team);
        }

        [Conditional("UNITY_EDITOR"), Conditional("DEBUG")]
        internal static void TrackBossReset(NetworkCamp camp, int member)
            => TelemetryMatch(camp)?.telemetry.BossReset(camp.Object.Id, member);

        [Conditional("UNITY_EDITOR"), Conditional("DEBUG")]
        internal static void TrackBossKill(NetworkCamp camp, int member)
            => TelemetryMatch(camp)?.telemetry.BossKilled(camp.Object.Id, member);

        [Conditional("UNITY_EDITOR"), Conditional("DEBUG")]
        internal static void TrackCampClear(NetworkCamp camp)
            => TelemetryMatch(camp)?.telemetry.CampCleared(camp.Object.Id);

        [Conditional("UNITY_EDITOR"), Conditional("DEBUG")]
        internal static void TrackChest(NetworkLootChest chest, NetworkObject actor)
        {
            var match = TelemetryMatch(chest);
            if (match != null && match.TryTelemetryPlayer(actor, out var participant))
                match.telemetry.ChestOpened(chest.CampId, participant);
        }

        [Conditional("UNITY_EDITOR"), Conditional("DEBUG")]
        internal static void TrackGateBreach(NetworkFortressGate gate)
            => TelemetryMatch(gate)?.telemetry.GateBreach(gate.Team);
    }
}
