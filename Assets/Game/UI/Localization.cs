using System;
using System.Collections.Generic;
using System.Globalization;
using HeroesOfDragonland.Profiles;
using UnityEngine;
using FontAsset = UnityEngine.TextCore.Text.FontAsset;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    internal static class L
    {
        internal static readonly string[] Codes = { "en", "ru", "de", "fr", "zh-Hans", "it", "ko" };
        internal static readonly string[] Names = { "English", "Русский", "Deutsch", "Français", "简体中文", "Italiano", "한국어" };
        private static Dictionary<string, string[]> catalog;
        private static int active = -1;
        private static event Action Changed;
        private static readonly Dictionary<int, FontAsset> uiFonts = new();
        private static readonly Dictionary<int, Font> guiFonts = new();
        private static readonly HashSet<int> missingFonts = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { catalog = null; active = -1; Changed = null; }

        internal static int Current
        {
            get
            {
                if (active >= 0) return active;
                active = Array.IndexOf(Codes, LocalPlayerProfile.Current.Data.Settings.Language);
                return active = Math.Max(0, active);
            }
        }

        internal static void Select(int index)
        {
            if (index < 0 || index >= Codes.Length || Current == index) return;
            active = index;
            LocalPlayerProfile.Current.Data.Settings.Language = Codes[index];
            LocalPlayerProfile.Current.Save();
            Changed?.Invoke();
        }

        internal static string Tr(string english)
        {
            if (string.IsNullOrEmpty(english) || Current == 0) return english;
            catalog ??= Load();
            return catalog.TryGetValue(english, out var fields) && !string.IsNullOrWhiteSpace(fields[Current])
                ? fields[Current] : english;
        }

        internal static string Format(string english, params object[] values)
        {
            try { return string.Format(CultureInfo.CurrentCulture, Tr(english), values); }
            catch (FormatException) { return string.Format(CultureInfo.CurrentCulture, english, values); }
        }

        private static Dictionary<string, string[]> Load()
        {
            var entries = new Dictionary<string, string[]>(StringComparer.Ordinal);
            var asset = Resources.Load<TextAsset>("Dragonland/Localization");
            if (asset == null) return entries;
            foreach (var line in asset.text.Split('\n'))
            {
                var fields = line.TrimEnd('\r').Split('\t');
                if (fields.Length != Codes.Length || fields[0] == "en") continue;
                for (int i = 0; i < fields.Length; i++) fields[i] = fields[i].Replace("\\n", "\n");
                entries[fields[0]] = fields;
            }
            return entries;
        }

        internal static string Source(string english) => english;

        internal static Label Label(string english)
        {
            var label = new Label();
            Bind(label, english);
            return label;
        }

        internal static void Bind(TextElement element, string english) => Watch(element, () => element.text = Tr(english));

        internal static void Watch(VisualElement element, Action apply)
        {
            apply();
            if (element.panel != null) Changed += apply;
            element.RegisterCallback<AttachToPanelEvent>(_ => { Changed += apply; apply(); });
            element.RegisterCallback<DetachFromPanelEvent>(_ => Changed -= apply);
        }

        internal static void Style(VisualElement element)
        {
            Watch(element, () =>
            {
                var font = UIFont(Current);
                element.style.unityFontDefinition = font != null ? new StyleFontDefinition(FontDefinition.FromSDFFont(font)) : StyleKeyword.Null;
            });
        }

        internal static void StyleLanguageName(VisualElement element, int index)
        {
            var font = UIFont(index);
            element.style.unityFontDefinition = font != null ? new StyleFontDefinition(FontDefinition.FromSDFFont(font)) : StyleKeyword.Null;
        }

        private static string[] Families(int index) => index switch
        {
            4 => new[] { "Microsoft YaHei", "SimSun", "PingFang SC", "Noto Sans CJK SC" },
            6 => new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" },
            _ => Array.Empty<string>()
        };

        private static FontAsset UIFont(int index)
        {
            if ((index != 4 && index != 6) || missingFonts.Contains(index)) return null;
            if (uiFonts.TryGetValue(index, out var cached) && cached != null) return cached;
            var installed = Font.GetOSInstalledFontNames();
            foreach (var family in Families(index))
            {
                if (Array.IndexOf(installed, family) < 0) continue;
                var font = FontAsset.CreateFontAsset(family, "Regular");
                if (font == null) continue;
                font.hideFlags = HideFlags.HideAndDontSave;
                uiFonts[index] = font;
                return font;
            }
            missingFonts.Add(index);
            return null;
        }

        internal static Font GUIFont()
        {
            int index = Current;
            if (index != 4 && index != 6) return null;
            if (guiFonts.TryGetValue(index, out var cached) && cached != null) return cached;
            var font = Font.CreateDynamicFontFromOSFont(Families(index), 16);
            if (font != null) { font.hideFlags = HideFlags.HideAndDontSave; guiFonts[index] = font; }
            return font;
        }
    }
}
