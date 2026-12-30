using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    // All coordinates are panel units. The frame and emblems scale with the HUD document.
    internal static class HudMetalwork
    {
        internal static readonly Color Brass = new Color32(219, 184, 120, 255);
        internal static readonly Color Ink = new Color32(12, 12, 15, 235);

        internal static VisualElement WindowBackdrop(VisualElement parent)
        {
            var backdrop = new VisualElement { pickingMode = PickingMode.Ignore };
            backdrop.StretchToParentSize();
            backdrop.style.backgroundColor = (Color)new Color32(2, 7, 18, 80);
            backdrop.style.display = DisplayStyle.None;
            parent.Add(backdrop);
            return backdrop;
        }

        internal static void StyleWindow(VisualElement window, bool glass = false)
        {
            var sheet = Resources.Load<StyleSheet>("Dragonland/FrontEnd");
            if (sheet != null) window.styleSheets.Add(sheet);
            window.AddToClassList("dl-window");
            window.AddToClassList("forge-window");
            L.Style(window);
            if (glass) HudGlass.Window(window);
            else Plate(window);
        }

        internal static VisualElement WindowHeader(string title)
        {
            var header = new VisualElement();
            header.AddToClassList("dl-window-header");
            var crest = ForgeIcons.Create(42);
            ForgeIcons.Emblem(crest);
            crest.AddToClassList("forge-seal");
            header.Add(crest);
            var label = L.Label(title);
            label.AddToClassList("dl-window-title");
            header.Add(label);
            return header;
        }

        internal static void Plate(VisualElement element)
        {
            element.generateVisualContent += context =>
            {
                Rect r = element.contentRect;
                float w = element.layout.width, h = element.layout.height;
                if (r.width <= 0 || h < 2) return;
                var pen = context.painter2D;
                Bevel(pen, 1, 1, w - 2, h - 2, 7);
                pen.fillColor = Ink;
                pen.Fill();
                pen.lineWidth = 1;
                pen.strokeColor = new Color32(105, 88, 63, 235);
                pen.Stroke();
                for (int i = 0; i < 4; i++)
                {
                    float sx = (i & 1) == 0 ? 1 : -1, sy = i < 2 ? 1 : -1;
                    float x = sx > 0 ? 2 : w - 2, y = sy > 0 ? 2 : h - 2;
                    pen.BeginPath();
                    pen.MoveTo(new Vector2(x, y + sy * 15));
                    pen.LineTo(new Vector2(x, y + sy * 6));
                    pen.LineTo(new Vector2(x + sx * 6, y));
                    pen.LineTo(new Vector2(x + sx * Mathf.Min(w * .25f, 38), y));
                    pen.strokeColor = Brass;
                    pen.lineWidth = 1.5f;
                    pen.Stroke();
                }
            };
        }

        internal static void Bevel(Painter2D pen, float x, float y, float w, float h, float cut)
        {
            cut = Mathf.Min(cut, Mathf.Min(w, h) * .5f);
            pen.BeginPath();
            pen.MoveTo(new Vector2(x + cut, y));
            pen.LineTo(new Vector2(x + w - cut, y));
            pen.LineTo(new Vector2(x + w, y + cut));
            pen.LineTo(new Vector2(x + w, y + h - cut));
            pen.LineTo(new Vector2(x + w - cut, y + h));
            pen.LineTo(new Vector2(x + cut, y + h));
            pen.LineTo(new Vector2(x, y + h - cut));
            pen.LineTo(new Vector2(x, y + cut));
            pen.ClosePath();
        }

        internal static void Inlay(VisualElement parent)
        {
            var rule = new VisualElement { pickingMode = PickingMode.Ignore };
            rule.style.height = 12;
            rule.style.flexShrink = 0;
            rule.generateVisualContent += context =>
            {
                float half = rule.contentRect.width * .5f;
                if (half < 20) return;
                var p = context.painter2D;
                p.BeginPath();
                p.MoveTo(new Vector2(0, 6));
                p.LineTo(new Vector2(half - 12, 6));
                p.LineTo(new Vector2(half, 1));
                p.LineTo(new Vector2(half + 12, 6));
                p.LineTo(new Vector2(half * 2, 6));
                p.MoveTo(new Vector2(half - 12, 6));
                p.LineTo(new Vector2(half, 11));
                p.LineTo(new Vector2(half + 12, 6));
                p.strokeColor = Brass;
                p.lineWidth = 1;
                p.Stroke();
            };
            parent.Add(rule);
        }

        internal static void Sigil(HudMeter meter, params Vector2[] outline)
        {
            var mark = new VisualElement { pickingMode = PickingMode.Ignore };
            mark.style.position = Position.Absolute;
            mark.style.width = mark.style.height = 12;
            mark.style.left = -17;
            mark.style.top = Length.Percent(50);
            mark.style.translate = new Translate(0, -6);
            mark.generateVisualContent += context =>
            {
                var p = context.painter2D;
                p.BeginPath();
                p.MoveTo(outline[0]);
                for (int i = 1; i < outline.Length; i++) p.LineTo(outline[i]);
                p.ClosePath();
                p.fillColor = meter.Tint;
                p.Fill();
            };
            meter.Add(mark);
        }

        internal static VisualElement Crown()
        {
            var crown = new VisualElement();
            crown.style.width = 22;
            crown.style.height = 16;
            crown.generateVisualContent += context =>
            {
                var p = context.painter2D;
                p.BeginPath();
                p.MoveTo(new Vector2(3, 4));
                p.LineTo(new Vector2(7, 8));
                p.LineTo(new Vector2(11, 2));
                p.LineTo(new Vector2(15, 8));
                p.LineTo(new Vector2(19, 4));
                p.LineTo(new Vector2(17, 12));
                p.LineTo(new Vector2(5, 12));
                p.ClosePath();
                p.fillColor = Brass;
                p.Fill();
            };
            return crown;
        }

        internal static void StyleShortcut(Button button, bool inventory)
        {
            button.style.position = Position.Absolute;
            button.style.right = inventory ? 22 : 96;
            button.style.bottom = 22;
            button.style.width = 66;
            button.style.height = 40;
            HudGlass.Shortcut(button);
            button.style.unityTextAlign = TextAnchor.MiddleRight;
            button.style.paddingRight = 6;
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.style.position = Position.Absolute;
            icon.style.left = 8;
            icon.style.top = 6;
            icon.style.width = icon.style.height = 24;
            icon.generateVisualContent += context =>
            {
                var p = context.painter2D;
                p.lineWidth = 2;
                p.strokeColor = inventory ? HudGlass.Gold : HudGlass.Sky;
                p.BeginPath();
                if (inventory)
                {
                    p.MoveTo(new Vector2(7, 6)); p.LineTo(new Vector2(17, 6));
                    p.LineTo(new Vector2(15, 10)); p.LineTo(new Vector2(20, 17));
                    p.LineTo(new Vector2(17, 21)); p.LineTo(new Vector2(7, 21));
                    p.LineTo(new Vector2(4, 17)); p.LineTo(new Vector2(9, 10)); p.ClosePath();
                    p.MoveTo(new Vector2(8, 10)); p.LineTo(new Vector2(16, 10));
                }
                else
                {
                    p.MoveTo(new Vector2(12, 2)); p.LineTo(new Vector2(18, 12));
                    p.LineTo(new Vector2(12, 22)); p.LineTo(new Vector2(6, 12)); p.ClosePath();
                    p.MoveTo(new Vector2(12, 6)); p.LineTo(new Vector2(12, 18));
                    p.MoveTo(new Vector2(3, 12)); p.LineTo(new Vector2(21, 12));
                }
                p.Stroke();
            };
            button.Add(icon);
        }
    }

    internal sealed class HudMeter : VisualElement
    {
        private readonly Color tint;
        private float fraction, trail, trailStart;
        private readonly IVisualElementScheduledItem damageAnimation;
        internal Color Tint => tint;
        internal float Fraction => fraction;
        internal string Readout { get; private set; }

        internal HudMeter(VisualElement parent, Color tint, int height, bool damageTrail = false)
        {
            this.tint = tint;
            style.height = height;
            style.flexShrink = 0;
            style.marginTop = 3;
            generateVisualContent += Paint;
            parent.Add(this);
            if (damageTrail)
            {
                damageAnimation = schedule.Execute(AnimateTrail).Every(16);
                damageAnimation.Pause();
            }
        }

        internal void Set(float value, float maximum, string readout)
        {
            Readout = readout;
            float next = maximum > 0 ? Mathf.Clamp01(value / maximum) : 0;
            if (fraction == next) return;
            if (damageAnimation != null)
            {
                if (next < fraction)
                {
                    trail = Mathf.Max(trail, fraction);
                    trailStart = Time.unscaledTime;
                    damageAnimation.Resume();
                }
                else ResetTrail();
            }
            fraction = next;
            MarkDirtyRepaint();
        }

        internal void ResetTrail()
        {
            trail = 0;
            damageAnimation?.Pause();
            MarkDirtyRepaint();
        }

        private void AnimateTrail()
        {
            float age = Time.unscaledTime - trailStart;
            if (age < .12f) return;
            if (age >= .55f) ResetTrail();
            else MarkDirtyRepaint();
        }

        private void Paint(MeshGenerationContext context)
        {
            float w = contentRect.width, h = contentRect.height;
            if (w < 3 || h < 3) return;
            var p = context.painter2D;
            HudMetalwork.Bevel(p, .5f, .5f, w - 1, h - 1, 3);
            p.fillColor = new Color32(3, 10, 23, 218);
            p.Fill();
            p.strokeColor = new Color32(168, 214, 231, 145);
            p.lineWidth = 1;
            p.Stroke();
            if (trail > fraction)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - trailStart - .12f) / .43f);
                float delayed = Mathf.SmoothStep(trail, fraction, t);
                HudMetalwork.Bevel(p, 1.5f, 1.5f, (w - 3) * delayed, h - 3, 2);
                p.fillColor = HudMetalwork.Brass;
                p.Fill();
            }
            float fill = (w - 3) * fraction;
            if (fill <= 0) return;
            HudMetalwork.Bevel(p, 1.5f, 1.5f, fill, h - 3, 2);
            p.fillColor = tint;
            p.Fill();
            if (fill < 6 || h < 6) return;
            HudGlass.Band(context, 2, 2, fill + 1, h - 2, new Color32(255, 255, 255, 66),
                new Color32(0, 7, 32, 61), 1, 1);
            HudGlass.Rim(p, 3, 2.5f, fill - 1, 2.5f, Color.Lerp(tint, Color.white, .58f));
            if (w >= 100 && h >= 10)
            {
                for (int i = 1; i < 4; i++)
                {
                    float x = 1.5f + (w - 3) * i / 4;
                    HudGlass.Rim(p, x, h * .53f, x, h - 1, new Color32(5, 16, 29, 160));
                }
            }
        }
    }
}
