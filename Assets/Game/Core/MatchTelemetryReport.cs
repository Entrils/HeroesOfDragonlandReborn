using System;
using System.IO;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    [Serializable]
    public sealed class MatchTelemetryReport
    {
        public int schemaVersion = 1;
        public int roundNumber;
        public float durationSeconds;
        public float firstPlayerHitSeconds = -1;
        public float firstContestedSpawnSeconds = -1;
        public string outcome, endReason, winningTeam;
        public MatchTelemetryPlayer[] players;
        public MatchTelemetryWorld world;
        public MatchTelemetryFortress[] fortress;
        public MatchTelemetryFrequency[] frequencies;
        public MatchTelemetryEvent[] timeline;
        public int droppedTimelineEvents;
    }

    [Serializable]
    public sealed class MatchTelemetryPlayer
    {
        public int player, kills, deaths, assists, highestLevel, campsCleared, chestsOpened, bossKills;
        public string team;
        public bool bot;
        public long experienceEarned, itemsAcquired;
        public long goldEarned, goldSpent, goldFromSales;
        public double damageDealt;
        public float playerDamage, damageTaken, healing;
    }

    [Serializable]
    public sealed class MatchTelemetryWorld
    {
        public int campsCleared, chestsOpened, bossAttempts, bossKills;
    }

    [Serializable]
    public sealed class MatchTelemetryFortress
    {
        public string defendingTeam;
        public float firstAttackSeconds = -1, firstGateHitSeconds = -1, firstKingHitSeconds = -1, gateBreachSeconds = -1;
        public double gateDamage, kingDamage;
    }

    [Serializable]
    public sealed class MatchTelemetryFrequency
    {
        public string kind, contentId;
        public int actions, uniquePlayers;
        public long units;
    }

    [Serializable]
    public sealed class MatchTelemetryEvent
    {
        public string kind, campTier, team;
        public float seconds, secondsSinceSpawn = -1, secondsSinceFirstHit = -1;
        public int player, site, cycle, member, level;
    }

    public interface IMatchTelemetrySink
    {
        void Write(MatchTelemetryReport report);
    }

    public sealed class LocalMatchTelemetrySink : IMatchTelemetrySink
    {
        private readonly string directory;

        public LocalMatchTelemetrySink(string directory) => this.directory = directory;

        public void Write(MatchTelemetryReport report)
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "round-" + Guid.NewGuid().ToString("N") + ".json");
            string pending = path + ".tmp";
            try
            {
                File.WriteAllText(pending, JsonUtility.ToJson(report, true));
                File.Move(pending, path);
            }
            finally
            {
                if (File.Exists(pending)) File.Delete(pending);
            }
        }
    }
}
