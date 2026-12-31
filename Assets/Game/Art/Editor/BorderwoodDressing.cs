using HeroesOfDragonland.World;
using UnityEngine;
using static HeroesOfDragonland.Art.Editor.BorderwoodGeometry;
using static UnityEngine.Vector3;

namespace HeroesOfDragonland.Art.Editor
{
    // All positions are in the same 110 m world space as the road mask.
    internal static class BorderwoodDressing
    {
        private static readonly Color Iron = new(.055f, .064f, .075f, 0);
        private static readonly Color Gold = new(.71f, .37f, .082f, .12f);
        private const float Leaf = 240f / 255f;

        internal static void ClearGateInsert(Mesh mesh)
        {
            // Exact local envelope of the detached insert. Leave all adjoining stone intact.
            var post = new Bounds(new Vector3(0, 2.37f, -.025f), new Vector3(.82f, 4.22f, .22f));
            var vertices = mesh.vertices;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var ids = mesh.GetTriangles(sub);
                int count = 0;
                for (int i = 0; i < ids.Length; i += 3)
                {
                    if (post.Contains(vertices[ids[i]]) && post.Contains(vertices[ids[i + 1]])
                        && post.Contains(vertices[ids[i + 2]])) continue;
                    for (int j = 0; j < 3; j++) ids[count++] = ids[i + j];
                }
                if (count != ids.Length) mesh.SetTriangles(ids, 0, count, sub, false);
            }
            // Build all distances from the cleared arch so the centre post cannot reappear.
            UnityEditor.MeshLodUtility.GenerateMeshLods(mesh, 5);
            BorderwoodMeshDetail.PreserveSections(mesh);
        }

        internal static void Gatehouse(BorderwoodGeometry g, int side)
        {
            Arch(g, side);
            for (int i = 0; i < BorderwoodFires.Count; i++)
            {
                var flame = BorderwoodFires.Gate(i);
                if (flame.x * side < 0) continue;
                var basePoint = flame - up * .57f;
                var wall = right * side * (i < 4 ? .93f : -.92f);
                var edge = forward * .10f;
                foreach (int dir in new[] { -1, 1 })
                {
                    var end = basePoint + edge * dir;
                    g.Quad(end - up * .045f, end + wall - up * .045f, end + wall - up * .68f, end - up * .14f, Iron);
                    g.Quad(end, end + wall, end + wall - up * .045f, end - up * .045f, Gold);
                }
                g.Quad(basePoint - edge, basePoint + edge, basePoint + wall + edge, basePoint + wall - edge, Iron);
                g.Spire(basePoint - up * .37f, .035f, .16f, .37f, Gold);
                BorderwoodLandmarks.Beacon(g, basePoint, .415f, new Color(1, .34f, .045f));
            }
            // Repeat the two chevrons / three bars on the inner approach to each team's gate.
            foreach (int flank in new[] { -1, 1 })
                Standard(g, new Vector3(32.55f * side, 5.32f, flank * 8.38f), side);
        }

        // Join the taller eclipse facade to the original lower arch without extending into the route.
        private static void Arch(BorderwoodGeometry g, int side)
        {
            Vector3 Stone(int step, float rise, float depth)
            {
                float a = Mathf.PI * (step / 22f - .5f);
                return new Vector3(side * depth, 3.24f + (1.84f + rise) * Mathf.Cos(a), (4.12f + rise * .29f) * Mathf.Sin(a));
            }
            for (int i = 0; i < 22; i++)
            {
                var stone = new Color(.192f,.17f,.145f,0) * (.8f + .19f * Mathf.Cos(4 * i));
                float depth = 28.95f + i % 3 * .018f;
                var a = Stone(i, 0, depth);
                var b = Stone(i+1, 0, depth);
                g.Quad(a, b, Stone(i+1, 1.65f, depth), Stone(i, 1.65f, depth), stone);
                g.Quad(a, b, Stone(i+1, 0, 29.8f), Stone(i, 0, 29.8f), stone * .78f);
                g.Quad(Stone(i, .09f, 28.91f), Stone(i+1, .09f, 28.91f),
                    Stone(i+1, .135f, 28.91f), Stone(i, .135f, 28.91f), Gold);
                g.Quad(Stone(i, .01f, 29.09f), Stone(i+1, .01f, 29.09f),
                    Stone(i+1, 1.67f, 29.09f), Stone(i, 1.67f, 29.09f), Iron);
            }
            Vector3 Badge(float x, float y, float depth) => new(side * depth, y, x);
            void Shield(float w, float depth, Color color)
            {
                g.Quad(Badge(-w, 5 + .55f*w, depth), Badge(w, 5 + .55f*w, depth),
                    Badge(w, 5 - .27f*w, depth), Badge(-w, 5 - .27f*w, depth), color);
                g.Triangle(Badge(-w, 5 - .27f*w, depth), Badge(w, 5 - .27f*w, depth), Badge(0, 5 - .63f*w, depth), color);
            }
            Shield(1.05f, 28.86f, Gold);
            Shield(.98f, 28.83f, side < 0 ? new Color(.018f,.06f,.23f,.08f) : new Color(.24f,.015f,.02f,.08f));
            for (int j = 0; j < (side < 0 ? 2 : 3); j++)
            for (int dir = -1; dir <= 1; dir += 2)
            {
                float y = 5.26f - .22f*j;
                float edge = side < 0 ? y - .18f : y;
                g.Quad(Badge(0,y,28.8f), Badge(dir*.53f,edge,28.8f),
                    Badge(dir*.53f,edge-.072f,28.8f), Badge(0,y-.072f,28.8f), Gold);
            }
        }

        private static void Standard(BorderwoodGeometry g, Vector3 top, int side)
        {
            var cloth = side < 0 ? new Color(.018f, .079f, .265f, .058f) : new Color(.224f, .014f, .026f, .058f);
            Vector3 Point(float u, float v, float depth = 0) =>
                top + forward * u - up * v + right * side * (.072f * Mathf.Cos(u * 11) + depth);
            for (int n = 0; n < 16; n++)
            {
                float a = (n - 8) * .10f, b = a + .1f;
                float dropA = 3.78f - Mathf.Abs(a) * .82f, dropB = 3.78f - Mathf.Abs(b) * .82f;
                var pleat = cloth * (.78f + .2f * Mathf.Cos(11 * (a + .05f)));
                g.Quad(Point(a, 0), Point(b, 0), Point(b, dropB), Point(a, dropA), n == 0 || n == 15 ? Gold : pleat);
                g.Quad(Point(a, dropA), Point(b, dropB), Point(b, dropB + .07f), Point(a, dropA + .07f), Gold);
                g.Quad(Point(a, dropA - .26f, .014f), Point(b, dropB - .26f, .014f),
                    Point(b, dropB - .23f, .014f), Point(a, dropA - .23f, .014f), Gold);
                if (n % 2 == 0)
                    g.Spire(Point(a, .15f, .021f), .045f, .039f, .098f, Gold, 6);
                if (n < 3 || n >= 13) continue;
                for (int j = 0; j < (side < 0 ? 2 : 3); j++)
                {
                    float y = 1.24f + j * .36f;
                    float left = y + (side < 0 ? Mathf.Abs(a) * .67f : 0);
                    float rightEdge = y + (side < 0 ? Mathf.Abs(b) * .67f : 0);
                    g.Quad(Point(a, left, .018f), Point(b, rightEdge, .018f),
                        Point(b, rightEdge + .12f, .018f), Point(a, left + .12f, .018f), Gold);
                }
            }
            g.Quad(Point(-.98f, 0, .13f), Point(.98f, 0, .13f), Point(.98f, .11f, .13f), Point(-.98f, .11f, .13f), Gold);
            foreach (int end in new[] { -1, 1 })
            {
                var p = Point(.91f * end, 0, .13f);
                g.Spire(p - up * .13f, .09f, .08f, .28f, Gold);
                g.Spire(p + up * .14f, .085f, 0, .2f, Gold);
            }
        }

        internal static void Meadow(BorderwoodGeometry g, Texture2D map, int side, int z)
        {
            bool forest = side * z < 0;
            var rng = new System.Random(forest ? 12101 : 12102);
            float Range(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            // Paired groups of rushes fringe the roads. Keep courtyards and central paving clear.
            for (int i = 0; i < 1160; i++)
            {
                var p = new Vector3(side * Range(.6f, 53), 0, z * Range(13.8f, 53));
                if (Mathf.Abs(p.z) < 20 && Mathf.Abs(p.x) > 27) continue;
                bool scar = Mathf.Abs(p.x) < 7;
                float density = Mathf.PerlinNoise(Mathf.Abs(p.x) * .27f, Mathf.Abs(p.z) * .27f);
                if (density < (forest ? .45f : .52f)) continue;
                for (int j = 0; j < 3; j++)
                {
                    Vector3 clump = p + Radial(Range(0, 360)) * (side * Range(0, 1.22f));
                    float track = map.GetPixelBilinear(clump.x / 110 + .5f, clump.z / 110 + .5f).r;
                    if (track < .47f) continue;
                    float h = Range(.18f, .52f) * (forest ? 1 : .86f);
                    var tint = scar ? new Color(.26f,.078f,.36f,Leaf) : forest
                        ? Color.Lerp(new Color(.046f,.137f,.062f,Leaf), new Color(.26f,.37f,.064f,Leaf), Range(0,1))
                        : Color.Lerp(new Color(.25f,.148f,.048f,Leaf), new Color(.62f,.42f,.17f,Leaf), Range(0,1));
                    for (int k = 0; k < 8; k++)
                    {
                        var dir = Radial(i + k * 137.5f) * side;
                        var foot = clump + dir * Range(.01f,.18f) - up * .015f;
                        var blade = up * h * Range(.46f,1) + dir * h * Range(.16f,.69f);
                        var across = Cross(up, dir) * (forest ? .047f : .03f);
                        var shade = tint * Range(.28f, .63f);
                        shade.a = Leaf;
                        g.Blade(foot, across, foot + blade, shade, tint);
                    }
                    if (j != 0 || i % 3 != 0) continue;
                    var head = clump + up * h * 1.24f;
                    var seed = scar ? new Color(.52f,.22f,.89f,Leaf) : forest
                        ? new Color(.88f,.58f,.14f,Leaf) : new Color(.84f,.64f,.35f,Leaf);
                    g.Triangle(clump - right * .015f, clump + right * .015f, head, tint);
                    g.Spire(head - up * .077f, .038f, 0, .14f, seed, 4);
                }
            }
        }
    }
}
