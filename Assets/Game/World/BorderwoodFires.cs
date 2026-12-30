using UnityEngine;

namespace HeroesOfDragonland.World
{
    // Shared by the baked ironwork, flame sprites and local point lights.
    public static class BorderwoodFires
    {
        public const int Count = 8;

        public static Vector3 Gate(int index)
        {
            float side = (index & 2) == 0 ? -1 : 1;
            bool inside = index >= 4;
            return new Vector3(side * (inside ? 31.38f : 27.68f), 2.64f, (index & 1) == 0 ? 4.26f : -4.26f);
        }
    }
}
