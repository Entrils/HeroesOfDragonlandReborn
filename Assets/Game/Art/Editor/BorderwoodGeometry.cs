using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeroesOfDragonland.Art.Editor
{
    // One static mesh per sector. Colour alpha controls luminous inlays.
    internal sealed class BorderwoodGeometry
    {
        private readonly List<Vector3> vertices = new();
        private readonly List<Color32> colors = new();
        private readonly List<int> indices = new();
        internal static Vector3 Radial(float degrees) =>
            new(Mathf.Sin(degrees * Mathf.Deg2Rad), 0, Mathf.Cos(degrees * Mathf.Deg2Rad));

        internal void Triangle(Vector3 a, Vector3 b, Vector3 c, Color tint)
        {
            int i = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            colors.Add(tint); colors.Add(tint); colors.Add(tint);
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
        }

        internal void Blade(Vector3 foot, Vector3 width, Vector3 tip, Color shade, Color sun)
        {
            Triangle(foot - width, foot + width, tip, shade);
            colors[colors.Count - 1] = sun;
        }

        internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint)
        {
            int i = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            for (int j = 0; j < 4; j++) colors.Add(tint);
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i); indices.Add(i+2); indices.Add(i+3);
        }

        internal void Band(Vector3 p, float r, float width, Color tint, int count = 80, float gap = 0)
        {
            for (int i = 0; i < count; i++)
            {
                var a = Radial(i * 360f / count);
                var b = Radial((i + 1 - gap) * 360f / count);
                Quad(p + a*r, p + b*r, p + b*(r-width), p + a*(r-width), tint);
            }
        }

        internal void Spire(Vector3 p, float r, float top, float height, Color tint, int sides = 8,
            float turn = 0, Vector3 lean = default)
        {
            var crown = p + Vector3.up * height + lean;
            for (int i = 0; i < sides; i++)
            {
                var a = Radial(turn + i*360f/sides);
                var b = Radial(turn + (i+1)*360f/sides);
                if (top == 0) Triangle(p + a*r, p + b*r, crown, tint);
                else
                {
                    Quad(p + a*r, p + b*r, crown + b*top, crown + a*top, tint);
                    Triangle(crown, crown + a*top, crown + b*top, tint);
                }
            }
        }

        internal void Save(Transform parent, string name, Material material, bool meshOnly = false)
        {
            string path = BorderwoodSurface.Folder + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (meshOnly && (!mesh || parent.Find(name)?.GetComponent<MeshFilter>()?.sharedMesh != mesh))
                throw new System.InvalidOperationException("Missing Borderwood mesh binding: " + name);
            if (!mesh)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh, path);
            }
            Write(mesh);
            if (meshOnly)
            {
                AssetDatabase.SaveAssetIfDirty(mesh);
                return;
            }
            var child = parent.Find(name);
            if (!child)
            {
                child = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                child.SetParent(parent, false);
            }
            child.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            child.gameObject.isStatic = false;
        }

        internal Mesh Bake(string name)
        {
            string path = BorderwoodSurface.Folder + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh, path);
            }
            Write(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
            return mesh;
        }

        private void Write(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            EditorUtility.SetDirty(mesh);
        }
    }
}
