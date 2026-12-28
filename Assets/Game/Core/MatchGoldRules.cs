using HeroesOfDragonland.World.Camps;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    [System.Serializable]
    internal sealed class MatchGoldRules
    {
        [SerializeField, Min(0)] private int starting = 100;
        [SerializeField, Min(0)] private int tier1 = 40, tier2 = 80, tier3 = 150, boss = 300;
        [SerializeField, Min(0)] private int playerKill = 200, playerAssist = 75;

        internal int Starting { get { return starting; } }
        internal int PlayerKill { get { return playerKill; } }
        internal int PlayerAssist { get { return playerAssist; } }
        internal bool IsValid
        {
            get
            {
                return starting >= 0 && tier1 >= 0 && tier2 >= 0 && tier3 >= 0
                    && boss >= 0 && playerKill >= 0 && playerAssist >= 0;
            }
        }

        internal int Camp(CampDifficulty difficulty)
        {
            switch (difficulty)
            {
                case CampDifficulty.Tier1: return tier1;
                case CampDifficulty.Tier2: return tier2;
                case CampDifficulty.Tier3: return tier3;
                case CampDifficulty.Contested: return boss;
                default: return 0;
            }
        }

        internal static int Credit(int balance, int amount)
        {
            if (amount <= 0) return balance;
            return balance > int.MaxValue - amount ? int.MaxValue : balance + amount;
        }
    }
}
