using System;
using System.Collections.Generic;

namespace HeroesOfDragonland.Multiplayer
{
    // Host-only. Index order also determines the alternating Team A / Team B assignment.
    internal sealed class QueueRoster
    {
        internal const int ReadySeconds = 20;
        internal const int LoadSeconds = 120;
        internal const int FreezeSeconds = 30;
        internal const int Size = NetworkTeamRoster.PlayerCapacity;
        private readonly List<int> members = new List<int>(Size);
        private readonly string[] names = new string[Size];
        private readonly bool[] loaded = new bool[Size];
        internal int Generation { get; private set; }
        internal int Count { get { return members.Count; } }
        internal int Accepted { get; private set; }
        internal int Loaded { get; private set; }
        internal bool Loading { get { return Accepted == Size; } }
        internal bool Complete { get { return Loaded == Size; } }
        internal double Deadline { get; private set; }

        internal bool Confirming { get { return Count == Size && !Loading; } }
        internal bool ReadyExpired(double now) { return Confirming && now >= Deadline; }

        internal bool Change(int id, bool joined, double now)
        {
            if (Loading || joined == members.Contains(id) || (joined && Count == Size)) return false;
            if (joined) members.Add(id);
            else members.Remove(id);
            Generation++;
            Accepted = 0;
            Deadline = Count == Size ? now + ReadySeconds : 0;
            Array.Clear(names, 0, Size);
            return true;
        }

        internal bool Accept(int id, int generation, string name, double now)
        {
            int index = members.IndexOf(id);
            if (index < 0 || !Confirming || ReadyExpired(now) || generation != Generation || names[index] != null) return false;
            names[index] = ScoreboardRules.Nickname(name);
            if (++Accepted == Size) Deadline = now + LoadSeconds;
            return true;
        }

        internal bool Expired(double now) { return Loading && !Complete && now >= Deadline; }

        internal bool MarkLoaded(int id, int generation, double now)
        {
            int index = members.IndexOf(id);
            if (index < 0 || generation != Generation || !Loading || Expired(now) || loaded[index]) return false;
            loaded[index] = true;
            Loaded++;
            return true;
        }

        internal QueueSnapshot Snapshot(int sequence, double now)
        {
            return new QueueSnapshot {
                sequence = sequence, generation = Generation, members = members.ToArray(),
                accepted = Accepted, names = (string[])names.Clone(), loaded = (bool[])loaded.Clone(),
                remaining = Count == Size ? (float)Math.Max(0, Deadline - now) : 0
            };
        }
    }

    [Serializable]
    internal sealed class QueueSnapshot
    {
        public int sequence, generation, accepted;
        public int[] members;
        public string[] names;
        public bool[] loaded;
        public float remaining;

        internal bool Loading { get { return accepted == QueueRoster.Size; } }
        internal bool Confirming { get { return members.Length == QueueRoster.Size && !Loading; } }
        internal bool Complete { get { return Loading && Array.TrueForAll(loaded, value => value); } }
        internal bool ValidFor(int id)
        {
            if (members == null || members.Length > QueueRoster.Size || Array.IndexOf(members, id) < 0 ||
                names == null || names.Length != QueueRoster.Size || loaded == null || loaded.Length != QueueRoster.Size ||
                !(remaining >= 0 && remaining <= (Loading ? QueueRoster.LoadSeconds : QueueRoster.ReadySeconds))) return false;
            int count = 0;
            for (int i = 0; i < QueueRoster.Size; i++)
            {
                if (i < members.Length && Array.IndexOf(members, members[i]) != i) return false;
                if (loaded[i] && !Loading) return false;
                if (string.IsNullOrEmpty(names[i])) continue;
                if (names[i].Length > 28 || members.Length != QueueRoster.Size) return false;
                count++;
            }
            return count == accepted;
        }
    }
}
