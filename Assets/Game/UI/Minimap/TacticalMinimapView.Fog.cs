using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI.Minimap
{
    public sealed partial class TacticalMinimapView
    {
        private const int Resolution = 96;
        private Texture2D fog;
        private readonly Color32[] veil = new Color32[Resolution * Resolution];

        private void CreateFog()
        {
            fog = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false)
            { name = "Team sight", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var layer = new VisualElement { name = "FogOfWar" };
            Fill(layer);
            layer.style.backgroundImage = new StyleBackground(fog);
            map.Add(layer);
        }

        // Soft circles show potential range. Contacts still need a clear server sight line.
        private void UpdateFog(TacticalMapDefinition definition)
        {
            System.Array.Fill(veil, new Color32(6, 9, 20, 158));
            float scale = Resolution / Mathf.Max(definition.Size.x, definition.Size.y);
            foreach (var (marker, uv) in plotted)
            {
                if (marker.Sight <= 0) continue;
                float radius = marker.Sight * scale;
                float cx = uv.x * Resolution, cy = (1 - uv.y) * Resolution;
                int right = Mathf.Min(Resolution, Mathf.CeilToInt(cx + radius));
                int top = Mathf.Min(Resolution, Mathf.CeilToInt(cy + radius));
                for (int y = Mathf.Max(0, (int)(cy - radius)); y < top; y++)
                for (int x = Mathf.Max(0, (int)(cx - radius)); x < right; x++)
                {
                    float dx = x + .5f - cx, dy = y + .5f - cy;
                    float edge = (dx*dx + dy*dy) / (radius*radius);
                    int i = y * Resolution + x;
                    byte alpha = (byte)(158 * Mathf.SmoothStep(0, 1, (edge - .65f) / .35f));
                    if (alpha < veil[i].a) veil[i].a = alpha;
                }
            }
            fog.SetPixels32(veil);
            fog.Apply(false);
        }
    }
}
