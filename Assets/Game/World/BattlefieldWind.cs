using System.Collections.Generic;
using UnityEngine;

namespace HeroesOfDragonland.World
{
    // One binding per battlefield. The GPU animates both visible and shadow geometry.
    internal sealed class BattlefieldWind : System.IDisposable
    {
        private readonly Dictionary<(Material Source, string Keyword), Material> variants = new();
        private readonly List<(MeshRenderer Renderer, Material[] Materials, Bounds Bounds)> originals = new();

        internal BattlefieldWind(Transform scenery)
        {
            if (scenery == null) return;
            var shader = Resources.Load<Shader>("BorderwoodWindLit");
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("Borderwood wind shader unavailable. Keeping the original scenery materials.");
                return;
            }

            foreach (var renderer in scenery.GetComponentsInChildren<MeshRenderer>(true))
            {
                string model = renderer.name;
                if (renderer.isPartOfStaticBatch || !IsWindModel(model)) continue;
                var sources = renderer.sharedMaterials;
                Material[] animated = null;
                for (int i = 0; i < sources.Length; i++)
                {
                    var source = sources[i];
                    if (source == null) continue;
                    string keyword = Keyword(model, source.name);
                    if (keyword == null) continue;

                    if (!variants.TryGetValue((source, keyword), out var variant))
                    {
                        variant = new Material(source)
                        {
                            shader = shader,
                            name = source.name + " (wind)",
                            hideFlags = HideFlags.DontSave,
                            shaderKeywords = System.Array.Empty<string>(),
                            enableInstancing = true
                        };
                        if (keyword.Length > 0) variant.EnableKeyword(keyword);
                        variants.Add((source, keyword), variant);
                    }

                    animated ??= (Material[])sources.Clone();
                    animated[i] = variant;
                }
                if (animated == null) continue;
                Bounds bounds = renderer.localBounds;
                originals.Add((renderer, sources, bounds));
                renderer.sharedMaterials = animated;
                // Plant offsets are in metres, cloth folds are in local space.
                Vector3 scale = renderer.transform.lossyScale;
                float minScale = Mathf.Min(Mathf.Abs(scale.x), Mathf.Min(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                bounds.Expand(.6f / Mathf.Clamp(minScale, .01f, 1f));
                renderer.localBounds = bounds;
            }
        }

        private static bool IsWindModel(string model) =>
            model.StartsWith("SM_Oak", System.StringComparison.Ordinal) ||
            model.StartsWith("SM_Fern", System.StringComparison.Ordinal) ||
            model.StartsWith("SM_AF_TreeAncient", System.StringComparison.Ordinal) ||
            model.StartsWith("SM_AF_DeadTree", System.StringComparison.Ordinal) ||
            model.StartsWith("SM_AF_DistantTreeline", System.StringComparison.Ordinal) ||
            model.StartsWith("SM_AF_Bush", System.StringComparison.Ordinal) ||
            model.StartsWith("SM_AF_GrassClump", System.StringComparison.Ordinal) ||
            model.StartsWith("SM_BS_ShatteredStandard_LOD", System.StringComparison.Ordinal);

        // Moss and team colours also appear on static scenery. Scope by both mesh and slot.
        private static string Keyword(string model, string material)
        {
            if (model.StartsWith("SM_Oak", System.StringComparison.Ordinal))
                return material.StartsWith("Bark", System.StringComparison.Ordinal) ? string.Empty : "BW_LEAF";
            if (model.StartsWith("SM_Fern", System.StringComparison.Ordinal)) return "BW_GRASS";
            if (model.StartsWith("SM_BS_", System.StringComparison.Ordinal))
                return material is "M_BS_OldCloth" or "M_FortressTeamA" or "M_FortressTeamB" ? "BW_FLAG" : null;
            if (model.StartsWith("SM_AF_GrassClump", System.StringComparison.Ordinal))
                return material == "M_AF_Moss" ? "BW_GRASS" : null;
            if (model.StartsWith("SM_AF_Bush", System.StringComparison.Ordinal))
                return material is "M_AF_Leaves" or "M_AF_LeavesLight" or "M_AF_Heartwood" ? "BW_BUSH" : null;
            if (material == "M_AF_Bark") return string.Empty;
            return material is "M_AF_Leaves" or "M_AF_LeavesLight" ? "BW_LEAF" : null;
        }

        public void Dispose()
        {
            foreach (var original in originals)
            {
                if (original.Renderer == null) continue;
                original.Renderer.sharedMaterials = original.Materials;
                original.Renderer.localBounds = original.Bounds;
            }
            originals.Clear();
            foreach (var material in variants.Values) Object.Destroy(material);
            variants.Clear();
        }
    }
}
