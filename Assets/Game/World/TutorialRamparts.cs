using HeroesOfDragonland.Multiplayer;
using UnityEngine;
using V = System.Numerics.Vector3;

namespace HeroesOfDragonland.World
{
    // One vertex-coloured mesh, using the same stone and emissive channels as the watchtower.
    internal sealed class TutorialRamparts
    {
        private readonly WatchtowerGeometry mesh = new();
        private readonly System.Random random = new(2701);
        private const uint Iron = 0x222836, Trim = 0x878680, Brass = 0x29da943a;
        private static readonly uint[] Ashlar = { 0x555861, 0x61636a, 0x535965, 0x545353, 0x686966, 0x464b54 };
        private uint Stone => Ashlar[random.Next(Ashlar.Length)];
        internal static Vector3 KeepCenter(int side) => new Vector3(side * 8.6f, 3.5f, 24.7f);

        private void Block(float x, float y, float z, float w, float h, float d, uint tint) =>
            mesh.Box(new V(x,y,z), V.UnitX*w, V.UnitY*h, V.UnitZ*d, tint);

        internal Mesh Build()
        {
            foreach (int side in new[] { -1, 1 })
            {
                Wall(side * 12, 13, 36, 5, true);
                Wall(0, 13 + side * 18, 24, 5, false);
                Wall(side * 7, 22, 10, 8, false);
                for (int i = 0; i < 6; i++)
                {
                    float z = -2 + i * 6;
                    Pier(side * 11.85f, z, 3.2f);
                    Standard(side * 11.34f, z, 2.85f, true, i < 3);
                }
                Pier(side * 2.55f, 21.75f, 4.65f);
                Pier(side * 5.35f, 22, 4.05f);
                Standard(side * 4, 21.34f, 3.35f, false, false);
                var keep = KeepCenter(side);
                Keep(keep.x, keep.z);
                Standard(keep.x, keep.z - 2.28f, 6.6f, false, false);
                // Gold studs lead from the practice circle to the gate.
                for (int i = 0; i < 23; i++)
                {
                    float z = i * 1.4f - 3;
                    Block(side * 2.1f, .012f, z, .13f, .03f, .55f, Iron);
                    Block(side * 2.1f, .03f, z, .05f, .013f, .34f, Brass);
                }
            }
            return WatchtowerView.Bake(mesh, "Training ramparts");
        }

        private void Wall(float x, float z, int length, int rows, bool alongZ)
        {
            void Part(float u, float y, float w, float h, float d, uint color)
            {
                if (alongZ) Block(x, y, z + u, d, h, w, color);
                else Block(x + u, y, z, w, h, d, color);
            }
            float depth = rows == 8 ? 1 : .5f;
            float top = rows * .4f;
            Part(0, top * .5f, length, top, depth, Iron);
            for (int row = 0; row < rows; row++)
            {
                float start = -length / 2f;
                while (start < length / 2f)
                {
                    float span = Mathf.Min(length / 2f - start, random.Next(8, 15) * .1f);
                    if (length / 2f - start - span < .36f) span = length / 2f - start;
                    Part(start + span * .5f, row * .4f + .2f, span - .018f, .382f, depth + .04f + random.Next(5) * .01f, Stone);
                    start += span;
                }
            }
            Part(0, .15f, length, .3f, depth + .19f, Iron);
            Part(0, top, length, .18f, depth + .23f, Trim);
            Part(0, top - .18f, length, .09f, depth + .15f, Iron);
            for (int i = 0; i < length; i += 2)
            {
                Part(i - length / 2f + 1, top + .38f, 1.08f, .64f, depth + .05f, Stone);
                Part(i - length / 2f + 1, top + .72f, 1.15f, .1f, depth + .11f, Trim);
            }
        }

        private void Keep(float x, float z)
        {
            for (int i = 0; i < 17; i++)
            {
                Block(x, i * .4f + .2f, z, 4, .4f, 4, Stone);
                for (int j = 0; j < 4; j++)
                    Block(x - 1.5f + j, i * .4f + .2f, z - 2, .985f, .385f, .09f, Stone);
            }
            Block(x, 6.9f, z, 4.42f, .31f, 4.42f, Iron);
            Block(x, 7.07f, z, 4.45f, .06f, 4.45f, Brass);
            for (int i = -1; i <= 1; i++)
                foreach (int side in new[] { -1, 1 })
                {
                    Block(x + i * 1.67f, 7.5f, z + side * 1.7f, .91f, .86f, .9f, Stone);
                    if (i == 0) Block(x + side * 1.7f, 7.5f, z, .9f, .86f, .91f, Stone);
                }
            foreach (int side in new[] { -1, 1 })
            {
                Block(x + side * 1.28f, 5.15f, z - 2.06f, .4f, 1.32f, .08f, Iron);
                Block(x + side * 1.28f, 5.15f, z - 2.12f, .115f, .99f, .07f, 0xccff9426);
            }
        }

        private void Pier(float x, float z, float h)
        {
            Block(x, h / 2, z, .96f, h, .96f, 0x444956);
            Block(x, .35f, z, 1.1f, .7f, 1.1f, 0x363840);
            Block(x, h - .19f, z, 1.12f, .3f, 1.12f, Trim);
            Block(x, h - .46f, z, 1.06f, .1f, 1.06f, Brass);
            Block(x, h, z, .7f, .28f, .7f, Iron);
            Block(x, h + .23f, z, .38f, .29f, .38f, 0xdfff9a26);
        }

        private void Standard(float x, float z, float h, bool side, bool blue)
        {
            var p = new V(x,h,z);
            var u = side ? V.UnitZ * Mathf.Sign(x) : V.UnitX;
            var front = side ? -V.UnitX * Mathf.Sign(x) : -V.UnitZ;
            var y = V.UnitY;
            float size = h > 5 ? 1.45f : 1;
            void Bar(float down, float w, float height, float offset, uint color) =>
                mesh.Box(p - y * down * size + front * offset, u * w * size, y * height * size, front * .038f, color);
            Bar(0, 1.26f, .08f, 0, Brass);
            Bar(1, .95f, 1.98f, .02f, blue ? 0x123788u : 0x911920u);
            Bar(.18f, .94f, .043f, .05f, Brass);
            Bar(1.81f, .94f, .043f, .05f, Brass);
            mesh.Box(p - y * size + front * .068f, (u + y) * .29f * size, (y - u) * .29f * size, front * .04f, Brass);
            mesh.Box(p - y * size + front * .095f, (u + y) * .18f * size, (y - u) * .18f * size, front * .04f,
                blue ? 0xcc5bcaffu : 0xccff5421u);
        }
    }
}
