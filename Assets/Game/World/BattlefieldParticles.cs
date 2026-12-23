using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeroesOfDragonland.World
{
    // One static batch. The shader handles wind, lifetime, flutter and distance fading.
    internal sealed class BattlefieldParticles : System.IDisposable
    {
        private enum Kind { Pollen, Leaf, Dust, Ash, Spark, Mist, Wisp, Rook }
        private readonly Material material;
        private readonly Mesh mesh;
        private readonly RenderParams render;

        private const float LandscapeScale = 1.25f;
        internal static Vector3 Gate(int i) => new((i < 2 ? -23.02f : 23.02f) * LandscapeScale, 2.45f,
            (i % 2 == 0 ? 3.2f : -3.2f) * LandscapeScale);

        internal BattlefieldParticles(Camera camera)
        {
            var shader = Resources.Load<Shader>("BorderwoodParticles");
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("Borderwood particle shader unavailable.", camera);
                return;
            }
            material = new Material(shader) { hideFlags = HideFlags.DontSave };
            mesh = Build();
            render = new RenderParams(material)
            {
                camera = camera, worldBounds = mesh.bounds,
                shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false
            };
        }

        internal void Draw()
        {
            if (mesh != null) Graphics.RenderMesh(render, mesh, 0, Matrix4x4.identity);
        }

        public void Dispose()
        {
            if (material != null) Object.Destroy(material);
            if (mesh != null) Object.Destroy(mesh);
        }

        private static Mesh Build()
        {
            var random = new System.Random(7529);
            float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
            var vertices = new List<Vector3>();
            var corners = new List<Vector2>();
            var data = new List<Vector4>();
            var indices = new List<int>();
            void Patch(Kind kind, int count, float x, float z, float radius, float bottom, float top, float size)
            {
                for (int i = 0; i < count; i++)
                {
                    float angle = Range(0, Mathf.PI * 2), r = radius * Mathf.Sqrt(Range(0, 1));
                    var center = new Vector3(x + r * Mathf.Cos(angle), Range(bottom, top), z + r * Mathf.Sin(angle));
                    var attributes = new Vector4((int)kind, Range(0, 1), size * Range(.72f, 1.28f), Range(.78f, 1.23f));
                    int start = vertices.Count;
                    for (int j = 0; j < 4; j++)
                    {
                        vertices.Add(center);
                        corners.Add(new Vector2(j == 0 || j == 3 ? -1 : 1, j < 2 ? -1 : 1));
                        data.Add(attributes);
                    }
                    indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
                    indices.Add(start); indices.Add(start + 2); indices.Add(start + 3);
                }
            }

            // These mirrored patches use the original landscape coordinates. Gate() returns world coordinates.
            for (int sign = -1; sign <= 1; sign += 2)
            {
                void Grove(float x, float z)
                {
                    Patch(Kind.Pollen, 68, sign*x, sign*z, 6, .6f, 4.7f, .046f);
                    Patch(Kind.Leaf, 24, sign*x, sign*z, 6, 2.7f, 4.4f, .064f);
                    Patch(Kind.Mist, 4, sign*x, sign*z, 4, .45f, .76f, 2.8f);
                }
                Grove(-34, 22); Grove(-32, 33); Grove(-19, 34); Grove(-18, 20);
                Patch(Kind.Rook, 7, 33*sign, 10*sign, 4.5f, 13f, 15.5f, .52f);
                foreach (int z in new[] { 18, 28, 36 })
                {
                    Patch(Kind.Ash, 48, -4*sign, z*sign, 4.2f, .4f, 3.2f, .032f);
                    Patch(Kind.Mist, 3, -4*sign, z*sign, 2.2f, .38f, .68f, 2.5f);
                }
                Patch(Kind.Dust, 85, 30*sign, 27*sign, 10, .45f, 3, .027f);
                Patch(Kind.Dust, 52, 16*sign, 22*sign, 7, .45f, 3, .027f);
                Patch(Kind.Dust, 45, 20*sign, 35*sign, 5, .45f, 3, .027f);
                Patch(Kind.Pollen, 38, 19*sign, -6*sign, 4, .6f, 4, .047f);
                Patch(Kind.Spark, 22, 8*sign, 7*sign, 1.4f, .2f, 1.6f, .034f);
                Patch(Kind.Spark, 22, 9*sign, -7*sign, 1.4f, .2f, 1.6f, .034f);
                Patch(Kind.Dust, 42, 33*sign, 0, 7, .48f, 3, .026f);
            }
            for (int i = 0; i < 4; i++)
            {
                var p = Gate(i);
                p.x /= LandscapeScale;
                p.z /= LandscapeScale;
                Patch(Kind.Wisp, 1, p.x, p.z, 0, p.y, p.y, .55f);
                Patch(Kind.Spark, 32, p.x, p.z, .19f, p.y-.12f, p.y+.1f, .047f);
            }

            var batch = new Mesh { name = "Borderwood wind", hideFlags = HideFlags.DontSave };
            for (int i = 0; i < vertices.Count; i++)
                vertices[i] = Vector3.Scale(vertices[i], new Vector3(LandscapeScale, 1, LandscapeScale));
            batch.SetVertices(vertices);
            batch.SetUVs(0, corners);
            batch.SetUVs(1, data);
            batch.SetTriangles(indices, 0);
            var bounds = batch.bounds;
            bounds.Expand(22f); // Include the rooks' wide turns as well as local wind animation.
            batch.bounds = bounds;
            batch.UploadMeshData(true);
            return batch;
        }
    }
}
