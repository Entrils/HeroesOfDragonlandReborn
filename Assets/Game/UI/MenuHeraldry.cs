using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    // Outlines in a 36 x 52 design grid. Keep the title independent of the selected UI font.
    internal static class MenuHeraldry
    {
        private static readonly int[][] D = {
            new[] { 0,0, 23,0, 35,11, 35,41, 23,52, 0,52, 4,47, 4,5 },
            new[] { 12,5, 20,5, 27,13, 27,39, 20,47, 12,47 }
        };
        private static readonly int[][] R = {
            new[] { 0,0, 25,0, 34,8, 34,22, 24,30, 34,48, 40,54, 28,52, 16,31, 12,31,
                12,47, 16,52, 0,52, 4,47, 4,5 },
            new[] { 12,5, 21,5, 26,10, 26,20, 20,26, 12,26 }
        };
        private static readonly int[][] A = {
            new[] { -2,52, 2,47, 17,-2, 20,-2, 35,47, 39,52, 23,52, 26,48, 23,37, 10,37, 7,48, 10,52 },
            new[] { 11,32, 17,13, 22,32 }
        };
        private static readonly int[][] G = {
            new[] { 34,13, 25,5, 15,5, 9,12, 9,40, 16,47, 26,47, 26,31, 19,26, 38,26, 34,31, 34,52,
                12,52, 1,41, 1,11, 12,0, 34,0 }
        };
        private static readonly int[][] O = {
            new[] { 12,0, 25,0, 36,11, 36,41, 25,52, 12,52, 1,41, 1,11 },
            new[] { 16,5, 21,5, 28,12, 28,40, 21,47, 16,47, 9,40, 9,12 }
        };
        private static readonly int[][] N = {
            new[] { 0,0, 11,0, 27,33, 27,5, 23,0, 37,0, 33,5, 33,54, 29,52, 10,14, 10,47, 14,52,
                0,52, 4,47, 4,5 }
        };
        private static readonly int[][] L = {
            new[] { 0,0, 16,0, 12,5, 12,47, 26,47, 35,38, 32,52, 0,52, 4,47, 4,5 }
        };
        private static readonly int[][][] Letters = { D, R, A, G, O, N, L, A, N, D };

        internal static void Ornament(VisualElement brand)
        {
            brand.generateVisualContent += context =>
            {
                var p = context.painter2D;
                float center = brand.layout.width / 2;
                if (center < 150) return;
                float y = brand.layout.height - 14;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    float x = center + sign * 104;
                    HudGlass.Rim(p, x, y, center + sign * (center - 23), y, HudGlass.Gold);
                    p.fillColor = HudGlass.Gold;
                    p.BeginPath();
                    p.MoveTo(new Vector2(x, y - 4));
                    p.LineTo(new Vector2(x + 7, y));
                    p.LineTo(new Vector2(x, y + 4));
                    p.LineTo(new Vector2(x - 7, y));
                    p.ClosePath();
                    p.Fill();
                }
            };
        }

        internal static VisualElement Wordmark()
        {
            var title = new VisualElement { name = "Dragonland", pickingMode = PickingMode.Ignore };
            title.AddToClassList("dl-menu-title");
            title.generateVisualContent += context =>
            {
                var p = context.painter2D;
                float scale = Mathf.Min(title.layout.width / 426, title.layout.height / 72);
                if (scale <= 0) return;
                var origin = new Vector2(title.layout.width * .5f - 212 * scale, title.layout.height * .5f);
                Draw(p, origin + Vector2.up * 5, scale, new Color32(2, 8, 18, 245));
                Draw(p, origin + Vector2.up * 2, scale, new Color32(177, 108, 38, 255));
                Draw(p, origin, scale, new Color32(255, 236, 186, 255));
            };
            return title;
        }

        private static void Draw(Painter2D painter, Vector2 origin, float scale, Color color)
        {
            painter.fillColor = color;
            for (int i = 0; i < Letters.Length; i++)
            {
                float height = i == 0 || i == Letters.Length - 1 ? 1.17f : 1;
                painter.BeginPath();
                foreach (var outline in Letters[i])
                {
                    for (int j = 0; j < outline.Length; j += 2)
                    {
                        var point = origin + new Vector2(43 * i + outline[j], (outline[j + 1] - 26) * height) * scale;
                        if (j == 0) painter.MoveTo(point);
                        else painter.LineTo(point);
                    }
                    painter.ClosePath();
                }
                painter.Fill(FillRule.OddEven);
            }
        }
    }
}
