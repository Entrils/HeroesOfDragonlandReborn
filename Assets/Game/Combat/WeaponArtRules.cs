using HeroesOfDragonland.Items;

namespace HeroesOfDragonland.Combat
{
    // Stable values also address the 4 by 2 HUD atlas.
    public enum WeaponArt { None, BladeDance, Bastion, Impale, Earthsplitter, Whirlwind, ArrowRain, Abyss }

    internal struct WeaponArtRules
    {
        internal readonly WeaponArt Art;
        internal readonly int Rank, Pulses;
        internal readonly float Cost, Cooldown, First, Interval, Radius, Damage, Duration;
        internal bool Ranged { get { return Art == WeaponArt.ArrowRain || Art == WeaponArt.Abyss; } }
        internal bool Mana { get { return Art == WeaponArt.Abyss; } }
        internal float Range { get { return Ranged ? 18 + 2 * Rank : Radius; } }
        internal float At(int index) { return First + Interval * index; }
        internal float Dash(float elapsed)
        {
            if (Art != WeaponArt.Impale) return 0;
            float t = System.Math.Max(0f, System.Math.Min(1f, (elapsed - .14f) / .24f));
            return (2.6f + Rank * .35f) * t * t * (3 - 2 * t);
        }

        private WeaponArtRules(WeaponArt art, int rank, float cost, float cooldown, int pulses,
            float first, float interval, float recovery, float radius, float damage)
        {
            Art = art;
            Rank = rank;
            Cost = cost;
            Cooldown = cooldown - rank * .5f;
            Pulses = pulses;
            First = first;
            Interval = interval;
            Duration = first + interval * (pulses - 1) + recovery;
            Radius = radius * (1 + .08f * rank);
            // Weapon damage already scales with rarity, as does the bow's quiver.
            Damage = damage * (1 + .05f * rank);
        }

        internal static WeaponArtRules For(WeaponArt art, ItemRarity rarity)
        {
            int rank = rarity >= ItemRarity.Arcane ? 2 : rarity >= ItemRarity.Legendary ? 1 : 0;
            switch (art)
            {
                case WeaponArt.BladeDance: return new WeaponArtRules(art, rank, 26, 6, 3, .19f, .26f, .34f, 2.45f, .72f);
                case WeaponArt.Bastion: return new WeaponArtRules(art, rank, 20, 9, 1, .24f, 0, .4f, 2.1f, .95f);
                case WeaponArt.Impale: return new WeaponArtRules(art, rank, 24, 7, 1, .38f, 0, .34f, 3.2f, 1.65f);
                case WeaponArt.Earthsplitter: return new WeaponArtRules(art, rank, 34, 10, 6, .54f, .07f, .38f, 6, 1.95f);
                case WeaponArt.Whirlwind: return new WeaponArtRules(art, rank, 36, 11, 3, .34f, .43f, .42f, 2.85f, .62f);
                case WeaponArt.ArrowRain: return new WeaponArtRules(art, rank, 30, 12, 4, .72f, .24f, .28f, 3.3f, .52f);
                case WeaponArt.Abyss: return new WeaponArtRules(art, rank, 35, 14, 6, .58f, .22f, .32f, 4, .38f);
                default: return default(WeaponArtRules);
            }
        }
    }
}
