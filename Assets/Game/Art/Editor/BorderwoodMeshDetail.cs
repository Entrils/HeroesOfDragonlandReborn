using UnityEngine;

namespace HeroesOfDragonland.Art.Editor
{
    internal static class BorderwoodMeshDetail
    {
        // A whole-mesh triangle target can collapse a material to nothing, leaving holes
        // in layered armour, cloth and tower roofs. Keep the last usable section instead.
        internal static void PreserveSections(Mesh mesh)
        {
            if (!mesh || mesh.lodCount < 2) return;
            bool outfit = mesh.name.EndsWith("_Jerkin", System.StringComparison.Ordinal);
            for (int sub = 0; sub < mesh.subMeshCount; ++sub)
            {
                int original = (int)mesh.GetLod(sub, 0).indexCount;
                int minimum = outfit ? original / 3 : Mathf.Min(original, Mathf.Max(144, original / 24));
                int source = 0;
                for (int lod = 1; lod < mesh.lodCount; ++lod)
                {
                    if (mesh.GetLod(sub, lod).indexCount >= minimum)
                    {
                        source = lod;
                        continue;
                    }
                    var indices = mesh.GetTriangles(sub, source, false);
                    mesh.SetTriangles(indices, sub, lod, false, (int)mesh.GetBaseVertex(sub));
                }
            }
        }
    }
}
