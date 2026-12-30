using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI.Minimap
{
    // Draw only the snapshot already filtered by TacticalMapSource.
    internal static class TacticalMapInk
    {
        private static readonly Color Ink = new Color32(14, 11, 9, 255);
        private static readonly Color Gold = new Color32(246, 206, 132, 255);

        internal static void Frame(MeshGenerationContext context)
        {
            var p = context.painter2D;
            float w = context.visualElement.contentRect.width;
            if (w < 40) return;
            HudMetalwork.Bevel(p, 1, 1, w - 2, w - 2, 8);
            p.strokeColor = HudMetalwork.Brass;
            p.lineWidth = 1.4f;
            p.Stroke();
            for (int i = 1; i < 32; i++)
            {
                float a = i * w / 32;
                float b = i % 8 == 0 ? 9 : i % 4 == 0 ? 6 : 3;
                p.BeginPath();
                p.MoveTo(new Vector2(a, 0)); p.LineTo(new Vector2(a, b));
                p.MoveTo(new Vector2(a, w)); p.LineTo(new Vector2(a, w - b));
                p.MoveTo(new Vector2(0, a)); p.LineTo(new Vector2(b, a));
                p.MoveTo(new Vector2(w, a)); p.LineTo(new Vector2(w - b, a));
                p.lineWidth = 1;
                p.Stroke();
            }
        }

        internal static void Draw(Painter2D p, MapMarker marker, Vector2 center, Color team)
        {
            float x = center.x, y = center.y;
            Color color = team;
            p.BeginPath();
            switch (marker.Kind)
            {
                case MapMarkerKind.LocalPlayer:
                    float angle = marker.Heading * Mathf.Deg2Rad;
                    var forward = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
                    var right = new Vector2(-forward.y, forward.x);
                    p.MoveTo(center + forward * 10);
                    p.LineTo(center - forward * 7 + right * 7);
                    p.LineTo(center - forward * 4);
                    p.LineTo(center - forward * 7 - right * 7);
                    color = Color.white;
                    break;
                case MapMarkerKind.King:
                    p.MoveTo(new Vector2(x - 5, y + 4)); p.LineTo(new Vector2(x - 7, y - 5));
                    p.LineTo(new Vector2(x - 3, y - 1)); p.LineTo(new Vector2(x, y - 7));
                    p.LineTo(new Vector2(x + 3, y - 1)); p.LineTo(new Vector2(x + 7, y - 5));
                    p.LineTo(new Vector2(x + 5, y + 4));
                    break;
                case MapMarkerKind.Ward:
                    p.Arc(center, 4, Angle.Degrees(0), Angle.Degrees(360));
                    color = new Color(.32f, 1, .9f);
                    break;
                case MapMarkerKind.Watchtower:
                    p.MoveTo(new Vector2(x - 5, y + 6)); p.LineTo(new Vector2(x - 4, y - 2));
                    p.LineTo(new Vector2(x - 6, y - 3)); p.LineTo(new Vector2(x - 6, y - 7));
                    p.LineTo(new Vector2(x - 2, y - 7)); p.LineTo(new Vector2(x - 2, y - 4));
                    p.LineTo(new Vector2(x + 2, y - 4)); p.LineTo(new Vector2(x + 2, y - 7));
                    p.LineTo(new Vector2(x + 6, y - 7)); p.LineTo(new Vector2(x + 6, y - 3));
                    p.LineTo(new Vector2(x + 4, y - 2)); p.LineTo(new Vector2(x + 5, y + 6));
                    break;
                case MapMarkerKind.Fortress:
                    p.MoveTo(new Vector2(x - 7, y + 6)); p.LineTo(new Vector2(x - 7, y - 6));
                    p.LineTo(new Vector2(x - 3, y - 6)); p.LineTo(new Vector2(x - 3, y - 2));
                    p.LineTo(new Vector2(x + 3, y - 2)); p.LineTo(new Vector2(x + 3, y - 6));
                    p.LineTo(new Vector2(x + 7, y - 6)); p.LineTo(new Vector2(x + 7, y + 6));
                    break;
                case MapMarkerKind.Ally:
                    p.Arc(center, 4.5f, Angle.Degrees(0), Angle.Degrees(360));
                    break;
                case MapMarkerKind.Objective:
                    HudMetalwork.Bevel(p, x - 3, y - 6, 6, 12, 1);
                    break;
                default:
                    bool boss = marker.Kind == MapMarkerKind.BossCamp;
                    float radius = boss ? 8 : 5;
                    color = marker.Kind == MapMarkerKind.RevealedEnemy ? new Color(1, .32f, .14f) : Gold;
                    p.MoveTo(new Vector2(x, y - radius)); p.LineTo(new Vector2(x + radius, y));
                    p.LineTo(new Vector2(x, y + radius)); p.LineTo(new Vector2(x - radius, y));
                    break;
            }
            p.ClosePath();
            bool active = marker.State == MapMarkerState.Active;
            p.fillColor = active ? color : Ink;
            p.Fill();
            p.strokeColor = active ? Ink : marker.State == MapMarkerState.Cleared ? Color.gray : color;
            p.lineWidth = active ? 2 : 1;
            p.Stroke();
            if (marker.Kind == MapMarkerKind.BossCamp && active)
            {
                p.BeginPath();
                p.Arc(center, 3, Angle.Degrees(0), Angle.Degrees(360));
                p.fillColor = new Color(.57f, .08f, .035f);
                p.Fill();
            }
            if (marker.State is MapMarkerState.Cleared or MapMarkerState.Unavailable)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(x - 4, y)); p.LineTo(new Vector2(x + 4, y));
                p.strokeColor = marker.State == MapMarkerState.Cleared ? Color.gray : color;
                p.Stroke();
            }
        }
    }
}
