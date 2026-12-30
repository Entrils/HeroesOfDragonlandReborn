using System;
using System.Collections.Generic;
using UnityEngine;

namespace HeroesOfDragonland.UI
{
    // Scoped to the game's menu callbacks so editor tools and gameplay labels keep their own skin.
    internal static class DragonlandMenuSkin
    {
        private static GUISkin skin;
        private static readonly List<Texture2D> surfaces = new();
        private static Texture2D valley;
        internal static GUIStyle Heading { get; private set; }
        internal static GUIStyle Section { get; private set; }
        internal static GUIStyle Primary { get; private set; }
        internal static GUIStyle BlueTeam { get; private set; }
        internal static GUIStyle RedTeam { get; private set; }

        internal readonly struct Scope : IDisposable
        {
            private readonly GUISkin previous;
            internal Scope(GUISkin current) { previous = GUI.skin; GUI.skin = current; }
            public void Dispose() => GUI.skin = previous;
        }

        internal static Scope Use()
        {
            if (!skin) Build();
            skin.font = L.GUIFont();
            return new Scope(skin);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            if (skin) UnityEngine.Object.Destroy(skin);
            foreach (var texture in surfaces) if (texture) UnityEngine.Object.Destroy(texture);
            surfaces.Clear();
            skin = null;
            valley = null;
        }

        private static void Build()
        {
            skin = UnityEngine.Object.Instantiate(GUI.skin);
            skin.hideFlags = HideFlags.HideAndDontSave;
            valley = Resources.Load<Texture2D>("Dragonland/TitleValley");
            var ivory = new Color32(234, 247, 255, 255);
            var brass = HudGlass.Gold;
            var plate = Surface(new Color32(6, 21, 40, 222), new Color32(126, 187, 214, 218));
            var inset = Surface(new Color32(27, 74, 106, 188), new Color32(108, 175, 206, 210));
            var lit = Surface(new Color32(34, 108, 147, 226), HudGlass.Sky);
            var gold = Surface(new Color32(247, 177, 69, 245), brass);
            var brightGold = Surface(brass, ivory);
            skin.box = Frame(skin.box, plate, 12);
            skin.label.normal.textColor = ivory;
            skin.label.fontSize = 14;
            skin.label.wordWrap = true;
            Heading = new GUIStyle(skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            Section = new GUIStyle(skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
            Section.normal.textColor = brass;
            BlueTeam = new GUIStyle(Section); BlueTeam.normal.textColor = new Color32(146, 196, 241, 255);
            RedTeam = new GUIStyle(Section); RedTeam.normal.textColor = new Color32(244, 157, 139, 255);
            skin.button = Frame(skin.button, inset, 6);
            skin.button.fontSize = 14;
            skin.button.wordWrap = true;
            States(skin.button, inset, lit, ivory);
            skin.button.onNormal.background = lit;
            Primary = new GUIStyle(skin.button) { fontStyle = FontStyle.Bold };
            States(Primary, gold, brightGold, new Color32(29, 34, 32, 255));
            skin.textField = Frame(skin.textField, plate, 6);
            States(skin.textField, plate, lit, ivory);
            skin.toggle.normal.textColor = skin.toggle.onNormal.textColor = ivory;
            skin.toggle.fontSize = 14;
            skin.horizontalSliderThumb.normal.background = gold;
            skin.horizontalSliderThumb.hover.background = brightGold;
            skin.horizontalSliderThumb.active.background = brightGold;
        }

        private static GUIStyle Frame(GUIStyle basis, Texture2D surface, int padding)
        {
            var style = new GUIStyle(basis) { border = new RectOffset(6, 6, 6, 6),
                padding = new RectOffset(padding + 3, padding + 3, padding, padding) };
            style.normal.background = surface;
            return style;
        }

        private static void States(GUIStyle style, Texture2D normal, Texture2D highlighted, Color text)
        {
            foreach (var state in new[] { style.normal, style.onNormal, style.hover, style.onHover,
                style.active, style.onActive, style.focused, style.onFocused })
            {
                state.textColor = text;
            }
            style.normal.background = style.onNormal.background = normal;
            style.hover.background = style.focused.background = style.active.background = highlighted;
            style.onHover.background = style.onFocused.background = style.onActive.background = highlighted;
        }

        private static Texture2D Surface(Color fill, Color edge)
        {
            const int size = 20;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int dx = Mathf.Min(x, size - x - 1), dy = Mathf.Min(y, size - y - 1);
                int depth = Mathf.Min(dx, dy);
                var color = Color.Lerp(fill, Color.black, .18f * (1f - y / (size - 1f)));
                if (y >= size / 2) color = Color.Lerp(color, Color.white, .11f * (2f * y / size - 1));
                if (depth == 0 || dx + dy == 3) color = edge;
                if (depth == 2 && dx + dy < 10) color = Color.Lerp(fill, edge, .65f);
                if (dx + dy < 3) color = Color.clear;
                pixels[y * size + x] = color;
            }
            texture.SetPixels32(pixels); texture.Apply(false, true); surfaces.Add(texture);
            return texture;
        }

        internal static void Backdrop()
        {
            if (valley) GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), valley, ScaleMode.ScaleAndCrop);
        }

        internal static void Banner(string title)
        {
            var rect = GUILayoutUtility.GetRect(1, 54, GUILayout.ExpandWidth(true));
            var previous = GUI.color;
            if (valley)
            {
                GUI.color = new Color(.37f, .43f, .43f);
                GUI.DrawTexture(rect, valley, ScaleMode.ScaleAndCrop);
            }
            GUI.color = HudMetalwork.Brass;
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2, rect.width, 2), Texture2D.whiteTexture);
            GUI.color = previous;
            GUI.Label(new Rect(rect.x + 14, rect.y, rect.width - 28, rect.height), title, Heading);
        }
    }
}
