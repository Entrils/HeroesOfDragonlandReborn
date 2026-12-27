namespace HeroesOfDragonland.Items
{
    // The first enabled tier is the camp's baseline, even when Common is disabled.
    internal struct LootRarityWeights
    {
        private readonly float[] tiers;
        private readonly int baseline;
        private readonly float upgrade;

        internal LootRarityWeights(float[] tiers, float upgrade)
        {
            this.tiers = tiers;
            this.upgrade = upgrade;
            baseline = System.Array.FindIndex(tiers, weight => weight > 0);
        }

        internal double this[int tier]
        {
            get { return (double)tiers[tier] * (tier > baseline ? upgrade : 1f); }
        }
    }
}
