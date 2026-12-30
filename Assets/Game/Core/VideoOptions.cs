using System;

namespace HeroesOfDragonland.Profiles
{
    // Value types keep the pending edit, live preview and confirmed profile independent.
    [Serializable]
    public struct VideoOptions
    {
        public int Version, Mode, Width, Height, MilliHz, FrameLimit;
        public bool Sync, ShowFps;
        public int Scale, Sharpness, FieldOfView, Exposure, Contrast, Saturation, Blur, Vignette, Shake;
        public bool Fsr, HideBlood;
        public VideoDetail Detail;

        internal const int Borderless = 0, Window = 1, Exclusive = 2;
        internal const int ConfirmSeconds = 15;
        internal static readonly int[] Caps = { 0, 30, 45, 60, 75, 90, 120, 144, 165, 180, 200, 240, 360 };

        internal static VideoOptions Default(bool fullscreen, bool sync, bool reduced, bool hideBlood, int shake)
        {
            return new VideoOptions {
                Version = 1, Mode = fullscreen ? Borderless : Window, Sync = sync, FrameLimit = 60,
                Detail = VideoDetail.Preset(2), Scale = reduced ? 75 : 100, Sharpness = 80, FieldOfView = 60,
                HideBlood = hideBlood, Shake = Limit(shake, 0, 100)
            };
        }

        internal static int Limit(int x, int min, int max) { return Math.Min(max, Math.Max(min, x)); }

        internal void Sanitize()
        {
            Version = 1;
            Mode = Limit(Mode, Borderless, Exclusive);
            if (Width < 640 || Height < 360 || Width > 16384 || Height > 16384) Width = Height = 0;
            if (Mode != Exclusive || MilliHz < 0 || MilliHz > 2000000) MilliHz = 0;
            if (Array.IndexOf(Caps, FrameLimit) < 0) FrameLimit = 60;
            Scale = Limit(Scale, 50, 150);
            Sharpness = Limit(Sharpness, 0, 100);
            FieldOfView = Limit(FieldOfView, 50, 85);
            Exposure = Limit(Exposure, -10, 10);
            Contrast = Limit(Contrast, -30, 30);
            Saturation = Limit(Saturation, -50, 50);
            Blur = Limit(Blur, 0, 100);
            Vignette = Limit(Vignette, 0, 100);
            Shake = Limit(Shake, 0, 100);
            Detail.Sanitize();
        }

        internal bool SameDisplay(VideoOptions other)
        {
            return Mode == other.Mode && Width == other.Width && Height == other.Height && MilliHz == other.MilliHz;
        }

        internal bool UseFsr { get { return Fsr && Scale < 100; } }
        internal int TargetRate { get { return Sync || FrameLimit == 0 ? -1 : FrameLimit; } }
        internal static int Recommend(int memoryMb)
        {
            return memoryMb <= 0 ? 1 : memoryMb < 3000 ? 0 : memoryMb < 5500 ? 1 : memoryMb < 10000 ? 2 : 3;
        }
    }

    // Independent of gameplay time and of the menu that initiated the change.
    internal struct VideoConfirmation
    {
        private double deadline;
        internal bool Active { get { return deadline > 0; } }
        internal void Begin(double now) { deadline = now + VideoOptions.ConfirmSeconds; }
        internal int Remaining(double now) { return Active ? Math.Max(0, (int)Math.Ceiling(deadline - now)) : 0; }
        internal bool Finish(double now, bool keep)
        {
            bool accepted = keep && Active && now < deadline;
            deadline = 0;
            return accepted;
        }
    }

    [Serializable]
    public struct VideoDetail
    {
        public int Textures, Filtering, Geometry, Shadows, ShadowRange, AntiAliasing, Particles, Bloom;
        public static VideoDetail Preset(int tier)
        {
            tier = VideoOptions.Limit(tier, 0, 3);
            return new VideoDetail {
                Textures = Math.Min(2, tier), Filtering = Math.Min(2, tier), Geometry = tier,
                Shadows = tier + 1, ShadowRange = 20 + 15 * tier, AntiAliasing = tier + 1,
                Particles = tier, Bloom = tier * 15
            };
        }

        internal int Tier()
        {
            for (int i = 0; i < 4; i++) if (Equals(Preset(i))) return i;
            return -1;
        }

        internal void Sanitize()
        {
            Textures = VideoOptions.Limit(Textures, 0, 2);
            Filtering = VideoOptions.Limit(Filtering, 0, 2);
            Geometry = VideoOptions.Limit(Geometry, 0, 3);
            Shadows = VideoOptions.Limit(Shadows, 0, 4);
            ShadowRange = VideoOptions.Limit(ShadowRange, 10, 90);
            AntiAliasing = VideoOptions.Limit(AntiAliasing, 0, 4);
            Particles = VideoOptions.Limit(Particles, 0, 3);
            Bloom = VideoOptions.Limit(Bloom, 0, 100);
        }
    }
}
