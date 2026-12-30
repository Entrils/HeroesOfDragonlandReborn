using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    // Panel-local geometry keeps the world visible without sampling the camera or fading children.
    internal static class HudGlass
    {
        internal static readonly Color Sky = new Color32(92, 207, 255, 255);
        internal static readonly Color Coral = new Color32(255, 106, 113, 255);
        internal static readonly Color Mint = new Color32(65, 230, 171, 255);
        internal static readonly Color Gold = new Color32(255, 209, 127, 255);
        private static StyleSheet sheet;
        internal const string Underlay = "hud-underlay";

        // Only the local player's sibling documents share these full-size windows.
        // Leave the flash veil, match notices and input gate independent of presentation.
        internal static void RefreshUnderlay(Transform scope)
        {
            if (!scope) return;
            var bag = scope.GetComponentInChildren<InventoryEquipmentView>();
            var skills = scope.GetComponentInChildren<SessionSkillsPanel>();
            bool covered = (bag && bag.IsOpen) || (skills && skills.IsOpen);
            foreach (var document in scope.GetComponentsInChildren<UIDocument>())
            {
                var root = document.rootVisualElement;
                if (root == null) continue;
                foreach (var child in root.Children())
                    if (child.ClassListContains(Underlay))
                        child.style.visibility = covered ? Visibility.Hidden : Visibility.Visible;
            }
        }

        private static void Styles(VisualElement element)
        {
            if (!sheet) sheet = Resources.Load<StyleSheet>("Dragonland/HudGlass");
            if (sheet) element.styleSheets.Add(sheet);
        }

        internal static void Window(VisualElement window)
        {
            Styles(window);
            window.AddToClassList("glass-window");
            Panel(window, true);
        }

        internal static void Shortcut(Button button)
        {
            Styles(button);
            button.AddToClassList("glass-shortcut");
            button.AddToClassList(Underlay);
            Gloss(button);
        }

        internal static void Round(VisualElement element, int radius)
        {
            element.style.borderTopLeftRadius = element.style.borderTopRightRadius =
                element.style.borderBottomLeftRadius = element.style.borderBottomRightRadius = radius;
            element.style.overflow = Overflow.Hidden;
        }

        internal static void Gloss(VisualElement button)
        {
            button.generateVisualContent += context =>
            {
                float w = button.layout.width, h = button.layout.height;
                if (w < 14 || h < 12 || !button.enabledInHierarchy) return;
                Band(context, 3, 2, w - 3, Mathf.Min(23, h * .53f),
                    new Color32(181, 232, 255, 31), new Color32(158, 218, 255, 3), 3, 0);
            };
        }

        internal static void Panel(VisualElement element, bool modal = false)
        {
            element.style.backgroundColor = Color.clear;
            element.generateVisualContent += context =>
            {
                float w = element.layout.width, h = element.layout.height;
                if (w < 18 || h < 12) return;
                float cut = Mathf.Min(modal ? 15 : 10, h * .28f);
                var p = context.painter2D;
                HudMetalwork.Bevel(p, 1, 1, w - 2, h - 2, cut);
                p.fillColor = modal ? new Color32(7, 17, 33, 174) : new Color32(5, 15, 30, 166);
                p.Fill();
                p.strokeColor = new Color32(132, 204, 229, 134);
                p.lineWidth = 1.2f;
                p.Stroke();

                float glint = Mathf.Min(h * .58f, modal ? 116 : 64);
                Band(context, 2, 2, w - 2, glint, new Color32(95, 179, 218, 59),
                    new Color32(47, 125, 165, 0), cut, 0);
                Band(context, 2, h * .62f, w - 2, h - 2, new Color32(3, 10, 28, 0),
                    new Color32(2, 7, 23, 80), 0, cut);
                // Bright upper lip and gold bevels echo the dragon emblem.
                Rim(p, cut, 2, w - cut, 2, new Color32(205, 244, 255, 170));
                for (int i = 0; i < 2; i++)
                {
                    float x = i == 0 ? 1 : w - 1, sign = i == 0 ? 1 : -1;
                    p.BeginPath();
                    p.MoveTo(new Vector2(x, cut + 6));
                    p.LineTo(new Vector2(x, cut + 1));
                    p.LineTo(new Vector2(x + sign * cut, 1));
                    p.LineTo(new Vector2(x + sign * Mathf.Min(w * .25f, cut + 23), 1));
                    p.strokeColor = Gold;
                    p.lineWidth = 1.7f;
                    p.Stroke();
                }
            };
        }

        internal static void Rim(Painter2D p, float x, float y, float endX, float endY, Color color)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(x, y));
            p.LineTo(new Vector2(endX, endY));
            p.strokeColor = color;
            p.lineWidth = 1;
            p.Stroke();
        }

        internal static void Band(MeshGenerationContext context, float left, float top, float right, float bottom,
            Color32 upper, Color32 lower, float topInset = 0, float bottomInset = 0)
        {
            if (right <= left || bottom <= top) return;
            var mesh = context.Allocate(4, 6);
            mesh.SetNextVertex(Point(left + topInset, top, upper));
            mesh.SetNextVertex(Point(right - topInset, top, upper));
            mesh.SetNextVertex(Point(right - bottomInset, bottom, lower));
            mesh.SetNextVertex(Point(left + bottomInset, bottom, lower));
            mesh.SetNextIndex(0); mesh.SetNextIndex(1); mesh.SetNextIndex(2);
            mesh.SetNextIndex(0); mesh.SetNextIndex(2); mesh.SetNextIndex(3);
        }

        private static Vertex Point(float x, float y, Color32 tint) =>
            new() { position = new Vector3(x, y, Vertex.nearZ), tint = tint };
    }
}
