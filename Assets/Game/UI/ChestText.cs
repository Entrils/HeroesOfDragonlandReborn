using HeroesOfDragonland.Player;
using HeroesOfDragonland.World;
using HeroesOfDragonland.World.Camps;

namespace HeroesOfDragonland.UI
{
    internal static class ChestText
    {
        internal static string Prompt(CampDifficulty? camp, string key, int free, int total, int seconds)
        {
            string source = camp switch
            {
                CampDifficulty.Tier1 => L.Tr("Home camp"),
                CampDifficulty.Tier2 => L.Tr("Flank camp"),
                CampDifficulty.Tier3 => L.Tr("Strong camp"),
                CampDifficulty.Contested => L.Tr("Stone Warden"),
                _ => L.Tr("Loot chest")
            };
            return source + "   ·   " + L.Format("Free slots {0}/{1}", free, total)
                + "\n" + (camp.HasValue ? L.Format("[{0}] Open chest", key) : L.Format("[{0}] Take all", key))
                + (seconds > 0 ? "   ·   " + L.Format("Disappears in {0}s", seconds) : "");
        }

        internal static string Result(string message, int missing)
        {
            if (message == LootChest.FullMessage && missing > 0)
                return L.Format("Slots needed: {0}. Open inventory [{1}] and try again.",
                    missing, PlayerBindings.Hint(PlayerControl.Inventory));
            return L.Tr(message);
        }
    }
}
