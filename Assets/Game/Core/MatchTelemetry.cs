using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Teams;
using HeroesOfDragonland.World.Camps;

namespace HeroesOfDragonland.Multiplayer
{
    internal enum TelemetryFrequency
    {
        ItemAcquired, ItemEquipped, ConsumableUsed, SkillPicked, SkillActivated, AbilityStarted, AbilityReleased,
        GoldEarned, GoldSpent, GoldResold
    }
    internal enum TelemetryEndReason { KingDefeated, EmptyMatch, InsufficientPlayers, PreparationFailed, SessionClosed }

    internal sealed class MatchTelemetry
    {
        private const int TimelineCapacity = 16384;
        private sealed class Camp
        {
            internal int Site, Cycle;
            internal string Tier;
            internal float Spawned, FirstHit;
            internal readonly HashSet<(int Member, TeamId Team)> BossPulls = new();
        }

        private sealed class Frequency
        {
            internal readonly MatchTelemetryFrequency Row = new();
            internal readonly HashSet<int> Players = new();
        }

        private readonly IMatchTelemetrySink sink;
        private readonly MatchTelemetryReport report;
        private readonly List<MatchTelemetryEvent> timeline = new();
        private readonly Dictionary<int, MatchTelemetryPlayer> players = new();
        private readonly Dictionary<NetworkId, Camp> camps = new();
        private readonly Dictionary<(TelemetryFrequency Kind, string Id), Frequency> frequencies = new();

        internal MatchTelemetry(IMatchTelemetrySink sink, int roundNumber)
        {
            this.sink = sink;
            report = new MatchTelemetryReport
            {
                roundNumber = roundNumber,
                world = new MatchTelemetryWorld(),
                fortress = new[]
                {
                    new MatchTelemetryFortress { defendingTeam = nameof(TeamId.TeamA) },
                    new MatchTelemetryFortress { defendingTeam = nameof(TeamId.TeamB) }
                }
            };
        }

        internal float Seconds { get; set; }
        internal void PlayerHit()
        {
            if (report.firstPlayerHitSeconds < 0) report.firstPlayerHitSeconds = Seconds;
        }
        internal TeamId Winner { get; set; }

        private MatchTelemetryPlayer Player(int participant)
        {
            if (!players.TryGetValue(participant, out var row))
                players.Add(participant, row = new MatchTelemetryPlayer { player = players.Count + 1, highestLevel = 1 });
            return row;
        }

        internal void Include(MatchPlayerResult player)
        {
            var row = Player(player.ParticipantNumber);
            row.team = player.Team.ToString();
            row.bot = player.IsBot;
        }

        internal void Level(int participant, int level)
        {
            var row = Player(participant);
            if (level <= row.highestLevel) return;
            row.highestLevel = level;
            AddEvent(new MatchTelemetryEvent { kind = "LevelReached", player = row.player, level = level });
        }

        internal void Count(TelemetryFrequency kind, int participant, string id, long units = 1)
        {
            if (string.IsNullOrEmpty(id) || units <= 0) return;
            if (!frequencies.TryGetValue((kind, id), out var frequency))
            {
                frequency = new Frequency();
                frequency.Row.kind = kind.ToString();
                frequency.Row.contentId = id;
                frequencies.Add((kind, id), frequency);
            }
            frequency.Row.actions++;
            frequency.Row.units += units;
            var player = Player(participant);
            frequency.Players.Add(player.player);
            if (kind == TelemetryFrequency.GoldEarned) player.goldEarned += units;
            if (kind == TelemetryFrequency.GoldSpent) player.goldSpent += units;
            if (kind == TelemetryFrequency.GoldResold) player.goldFromSales += units;
        }

        internal void Deposit(int participant, InventorySlot[] rewards, InventorySlot[] remainder)
        {
            var amounts = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (var reward in rewards)
                amounts[reward.ItemId] = amounts.GetValueOrDefault(reward.ItemId) + reward.Amount;
            foreach (var reward in remainder) amounts[reward.ItemId] -= reward.Amount;
            foreach (var pair in amounts) Count(TelemetryFrequency.ItemAcquired, participant, pair.Key, pair.Value);
        }

        internal void Damage(int participant, double amount) => Player(participant).damageDealt += amount;

        internal void FortressDamage(TeamId defendingTeam, float amount, bool gate, bool king)
        {
            var fortress = Fortress(defendingTeam);
            if (fortress == null) return;
            if (fortress.firstAttackSeconds < 0) fortress.firstAttackSeconds = Seconds;
            if (gate)
            {
                fortress.gateDamage += amount;
                if (fortress.firstGateHitSeconds < 0) fortress.firstGateHitSeconds = Seconds;
            }
            if (king)
            {
                fortress.kingDamage += amount;
                if (fortress.firstKingHitSeconds < 0) fortress.firstKingHitSeconds = Seconds;
            }
        }

        internal void GateBreach(TeamId defendingTeam)
        {
            var fortress = Fortress(defendingTeam);
            if (fortress != null && fortress.gateBreachSeconds < 0) fortress.gateBreachSeconds = Seconds;
        }

        private MatchTelemetryFortress Fortress(TeamId team) => team switch
        {
            TeamId.TeamA => report.fortress[0],
            TeamId.TeamB => report.fortress[1],
            _ => null
        };

        internal void CampSpawned(NetworkId id, CampDifficulty tier, int cycle)
        {
            if (tier == CampDifficulty.Contested && report.firstContestedSpawnSeconds < 0)
                report.firstContestedSpawnSeconds = Seconds;
            if (!camps.TryGetValue(id, out var camp)) camps.Add(id, camp = new Camp { Site = camps.Count + 1 });
            camp.Tier = tier.ToString();
            camp.Cycle = cycle;
            camp.Spawned = Seconds;
            camp.FirstHit = -1;
            camp.BossPulls.Clear();
        }

        internal void CampHit(NetworkId id, int member, bool boss, TeamId team)
        {
            if (!camps.TryGetValue(id, out var camp)) return;
            if (camp.FirstHit < 0) camp.FirstHit = Seconds;
            if (!boss || !camp.BossPulls.Add((member, team))) return;
            report.world.bossAttempts++;
            CampEvent("BossAttempt", camp, team, member);
        }

        internal void BossReset(NetworkId id, int member)
        {
            if (!camps.TryGetValue(id, out var camp)) return;
            camp.BossPulls.Remove((member, TeamId.TeamA));
            camp.BossPulls.Remove((member, TeamId.TeamB));
        }

        internal void BossKilled(NetworkId id, int member)
        {
            if (!camps.TryGetValue(id, out var camp)) return;
            report.world.bossKills++;
            CampEvent("BossKilled", camp, member: member);
        }

        internal void CampCleared(NetworkId id)
        {
            if (!camps.TryGetValue(id, out var camp)) return;
            report.world.campsCleared++;
            CampEvent("CampCleared", camp);
        }

        internal void ChestOpened(NetworkId campId, int participant)
        {
            report.world.chestsOpened++;
            camps.TryGetValue(campId, out var camp);
            CampEvent("ChestOpened", camp, player: Player(participant).player);
        }

        private void CampEvent(string kind, Camp camp, TeamId team = TeamId.Unassigned, int member = 0, int player = 0)
        {
            AddEvent(new MatchTelemetryEvent
            {
                kind = kind, campTier = camp?.Tier, site = camp?.Site ?? 0, cycle = camp?.Cycle ?? 0,
                member = member, player = player, team = team == TeamId.Unassigned ? null : team.ToString(),
                secondsSinceSpawn = camp == null ? -1 : Seconds - camp.Spawned,
                secondsSinceFirstHit = camp == null || camp.FirstHit < 0 ? -1 : Seconds - camp.FirstHit
            });
        }

        private void AddEvent(MatchTelemetryEvent entry)
        {
            if (timeline.Count == TimelineCapacity) { report.droppedTimelineEvents++; return; }
            entry.seconds = Seconds;
            timeline.Add(entry);
        }

        internal void Export(TelemetryEndReason reason, MatchPlayerResult[] rows)
        {
            foreach (var result in rows)
            {
                Include(result);
                var row = Player(result.ParticipantNumber);
                var stats = result.Statistics;
                row.kills = stats.Kills;
                row.deaths = stats.Deaths;
                row.assists = stats.Assists;
                row.highestLevel = Math.Max(row.highestLevel, stats.HighestLevel);
                row.playerDamage = stats.PlayerDamage;
                row.damageTaken = stats.DamageTaken;
                row.healing = stats.Healing;
                row.experienceEarned = stats.ExperienceEarned;
                row.itemsAcquired = stats.ItemsAcquired;
                row.campsCleared = stats.CampsCleared;
                row.chestsOpened = stats.ChestsOpened;
                row.bossKills = stats.BossesKilled;
            }
            report.durationSeconds = Seconds;
            report.winningTeam = Winner.ToString();
            report.outcome = reason == TelemetryEndReason.KingDefeated ? "Completed" : "Aborted";
            report.endReason = reason.ToString();
            report.players = players.Values.OrderBy(row => row.player).ToArray();
            report.timeline = timeline.ToArray();
            report.frequencies = frequencies.OrderBy(pair => pair.Key.Kind).ThenBy(pair => pair.Key.Id, StringComparer.Ordinal)
                .Select(pair =>
                {
                    pair.Value.Row.uniquePlayers = pair.Value.Players.Count;
                    return pair.Value.Row;
                }).ToArray();
            sink.Write(report);
        }
    }
}
