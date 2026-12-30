using System;
using System.Collections.Generic;
using HeroesOfDragonland.Profiles;
using UnityEngine;

namespace HeroesOfDragonland.Presentation
{
    internal static class VideoDisplay
    {
        internal static bool Exclusive => Application.platform == RuntimePlatform.WindowsPlayer;
        internal static bool CanSwitch => !Application.isEditor && !Application.isBatchMode;
        internal static int CurrentMode => Screen.fullScreenMode == FullScreenMode.Windowed ? VideoOptions.Window :
            Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen && Exclusive ? VideoOptions.Exclusive : VideoOptions.Borderless;
        internal static int Rate(Resolution r) => r.refreshRateRatio.denominator == 0 ? 0 :
            (int)Math.Round(r.refreshRateRatio.value * 1000);

        internal static VideoOptions Actual(VideoOptions value)
        {
            value.Width = Screen.width;
            value.Height = Screen.height;
            value.Mode = CurrentMode;
            value.MilliHz = value.Mode == VideoOptions.Exclusive ? Rate(Screen.currentResolution) : 0;
            return value;
        }

        internal static List<Vector2Int> Sizes(int mode)
        {
            var result = new List<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                if (r.width < 1024 || r.height < 576) continue;
                if (mode == VideoOptions.Window && (r.width > Display.main.systemWidth || r.height > Display.main.systemHeight)) continue;
                var size = new Vector2Int(r.width, r.height);
                if (!result.Contains(size)) result.Add(size);
            }
            if (mode == VideoOptions.Window || result.Count == 0)
            {
                var current = new Vector2Int(Screen.width, Screen.height);
                if (!result.Contains(current)) result.Add(current);
            }
            result.Sort((a,b) => a.x == b.x ? b.y.CompareTo(a.y) : b.x.CompareTo(a.x));
            return result;
        }

        internal static List<int> Rates(VideoOptions value)
        {
            var rates = new List<int> { 0 };
            if (value.Mode != VideoOptions.Exclusive) return rates;
            foreach (var r in Screen.resolutions)
            {
                int rate = Rate(r);
                if (r.width == value.Width && r.height == value.Height && rate > 0 && !rates.Contains(rate)) rates.Add(rate);
            }
            rates.Sort();
            return rates;
        }

        internal static void Resolve(ref VideoOptions value)
        {
            value.Sanitize();
            if (!CanSwitch) { value = Actual(value); return; }
            if (value.Mode == VideoOptions.Exclusive && (!Exclusive || Screen.resolutions.Length == 0))
                value.Mode = VideoOptions.Borderless;
            if (value.Width == 0)
            {
                value.Width = Screen.width;
                value.Height = Screen.height;
            }
            var sizes = Sizes(value.Mode);
            if (!sizes.Contains(new Vector2Int(value.Width, value.Height)))
            {
                var desktop = new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);
                var fallback = sizes.Contains(desktop) ? desktop : sizes[0];
                value.Width = fallback.x;
                value.Height = fallback.y;
            }
            if (!Rates(value).Contains(value.MilliHz)) value.MilliHz = 0;
        }

        internal static void Switch(VideoOptions value)
        {
            if (!CanSwitch) return;
            var mode = value.Mode == VideoOptions.Window ? FullScreenMode.Windowed :
                value.Mode == VideoOptions.Exclusive ? FullScreenMode.ExclusiveFullScreen : FullScreenMode.FullScreenWindow;
            if (value.Mode == VideoOptions.Exclusive && value.MilliHz > 0)
                foreach (var r in Screen.resolutions)
                    if (r.width == value.Width && r.height == value.Height && Rate(r) == value.MilliHz)
                    {
                        Screen.SetResolution(value.Width, value.Height, mode, r.refreshRateRatio);
                        return;
                    }
            Screen.SetResolution(value.Width, value.Height, mode);
        }
    }
}
