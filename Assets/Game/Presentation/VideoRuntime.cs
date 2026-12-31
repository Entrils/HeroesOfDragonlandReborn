using System;
using System.Collections.Generic;
using HeroesOfDragonland.Profiles;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HeroesOfDragonland.Presentation
{
    // One runtime copy of the active URP asset for menu, training, battlefield and spectator.
    internal sealed class VideoRuntime : MonoBehaviour
    {
        private static VideoRuntime instance;
        private readonly List<Camera> views = new();
        private RenderPipelineAsset previous;
        private UniversalRenderPipelineAsset pipeline;
        private VolumeProfile profile;
        private Bloom bloom;
        private Vignette vignette;
        private MotionBlur blur;
        private ColorAdjustments color;
        private int oldSync, oldRate, oldMip;
        private float oldLod, oldMeshThreshold;
        private AnisotropicFiltering oldFilter;
        private VideoOptions live, rollback;
        private VideoConfirmation confirmation;
        private float elapsed;
        private int frames;
        private GUIStyle counter;
        internal static VideoRuntime Instance => instance;
        internal static int ParticleTier => instance ? instance.live.Detail.Particles : 2;
        internal VideoOptions Live => live;
        internal string Timing { get; private set; } = "—";
        internal bool Previewing => confirmation.Active;
        internal int Seconds => confirmation.Remaining(Time.realtimeSinceStartupAsDouble);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void StartVideo()
        {
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || instance) return;
            var host = new GameObject("Local video settings");
            DontDestroyOnLoad(host);
            host.AddComponent<VideoRuntime>();
        }

        private void Awake()
        {
            instance = this;
            previous = QualitySettings.renderPipeline;
            oldSync = QualitySettings.vSyncCount;
            oldRate = Application.targetFrameRate;
            oldLod = QualitySettings.lodBias;
            oldMeshThreshold = QualitySettings.meshLodThreshold;
            oldFilter = QualitySettings.anisotropicFiltering;
            oldMip = QualitySettings.globalTextureMipmapLimit;
            if ((previous ? previous : GraphicsSettings.defaultRenderPipeline) is UniversalRenderPipelineAsset source)
            {
                pipeline = Instantiate(source);
                pipeline.name = "Dragonland runtime URP";
                pipeline.hideFlags = HideFlags.DontSave;
            }
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100;
            volume.sharedProfile = profile;
            bloom = profile.Add<Bloom>();
            vignette = profile.Add<Vignette>();
            blur = profile.Add<MotionBlur>();
            color = profile.Add<ColorAdjustments>();

            var video = LocalPlayerProfile.Current.Data.Settings.Video;
            var args = Environment.GetCommandLineArgs();
            bool overrideScreen = Array.Exists(args, arg => arg.StartsWith("-screen-", StringComparison.OrdinalIgnoreCase));
            if (overrideScreen) video = VideoDisplay.Actual(video);
            else VideoDisplay.Resolve(ref video);
            Apply(video);
            if (!overrideScreen && !video.SameDisplay(VideoDisplay.Actual(video))) VideoDisplay.Switch(video);
        }

        internal static void Register(Camera camera)
        {
            if (!instance || !camera) return;
            instance.views.RemoveAll(item => !item);
            if (!instance.views.Contains(camera)) instance.views.Add(camera);
            instance.Configure(camera);
        }

        private void Configure(Camera camera)
        {
            camera.fieldOfView = live.FieldOfView;
            if (!pipeline) return;
            var data = camera.GetUniversalAdditionalCameraData();
            var aa = live.Detail.AntiAliasing;
            data.antialiasing = aa == 0 ? AntialiasingMode.None : aa == 1 ? AntialiasingMode.FastApproximateAntialiasing
                : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = aa >= 4 ? AntialiasingQuality.High : aa == 3 ? AntialiasingQuality.Medium : AntialiasingQuality.Low;
            data.renderShadows = live.Detail.Shadows != 0;
            data.renderPostProcessing = aa != 0 || live.Detail.Bloom + live.Vignette + live.Blur != 0 ||
                live.Exposure != 0 || live.Contrast != 0 || live.Saturation != 0;
        }

        internal static void ApplyGeometry(VideoDetail q, UniversalRenderPipelineAsset target)
        {
            // Authored LODGroups use projected size. Imported mesh LODs use a separate pixel error.
            QualitySettings.lodBias = q.Geometry switch { 0 => .45f, 1 => .60f, 2 => .80f, _ => 1.5f };
            QualitySettings.meshLodThreshold = q.Geometry switch { 0 => 12f, 1 => 8f, 2 => 5f, _ => 1f };
            if (!target) return;
            target.shadowDistance = q.Shadows == 0 ? 0 : q.ShadowRange;
            target.shadowCascadeCount = q.Shadows <= 1 ? 1 : q.Shadows <= 3 ? 2 : 4;
        }

        private void Apply(VideoOptions value)
        {
            live = value;
            var q = value.Detail;
            QualitySettings.vSyncCount = value.Sync ? 1 : 0;
            Application.targetFrameRate = value.TargetRate;
            ApplyGeometry(q, pipeline);
            QualitySettings.anisotropicFiltering = q.Filtering == 0 ? AnisotropicFiltering.Disable :
                q.Filtering == 1 ? AnisotropicFiltering.Enable : AnisotropicFiltering.ForceEnable;
            if (QualitySettings.globalTextureMipmapLimit != 2 - q.Textures)
                QualitySettings.globalTextureMipmapLimit = 2 - q.Textures;
            if (pipeline)
            {
                pipeline.renderScale = value.Scale / 100f;
                pipeline.upscalingFilter = value.UseFsr ? UpscalingFilterSelection.FSR : UpscalingFilterSelection.Linear;
                pipeline.fsrOverrideSharpness = value.UseFsr;
                pipeline.fsrSharpness = value.Sharpness / 100f;
                int resolution = Mathf.Min(SystemInfo.maxTextureSize, 256 << Mathf.Max(1, q.Shadows));
                pipeline.mainLightShadowmapResolution = resolution;
                pipeline.additionalLightsShadowmapResolution = Mathf.Min(2048, resolution);
                if (QualitySettings.renderPipeline != pipeline) QualitySettings.renderPipeline = pipeline;
            }
            bloom.intensity.Override(q.Bloom / 100f);
            bloom.threshold.Override(1.05f);
            vignette.intensity.Override(value.Vignette * .005f);
            blur.intensity.Override(value.Blur / 100f);
            color.postExposure.Override(value.Exposure / 10f);
            color.contrast.Override(value.Contrast);
            color.saturation.Override(value.Saturation);
            foreach (var camera in views) if (camera) Configure(camera);
        }

        internal void TryApply(VideoOptions next)
        {
            if (Previewing) return;
            VideoDisplay.Resolve(ref next);
            bool change = VideoDisplay.CanSwitch && !live.SameDisplay(next);
            if (change) rollback = VideoDisplay.Actual(live);
            Apply(next);
            if (!change) { Save(); return; }
            confirmation.Begin(Time.realtimeSinceStartupAsDouble);
            VideoDisplay.Switch(next);
        }

        internal void FinishPreview(bool keep)
        {
            if (!Previewing) return;
            if (confirmation.Finish(Time.realtimeSinceStartupAsDouble, keep))
            {
                var actual = VideoDisplay.Actual(live);
                if (live.Mode == VideoOptions.Exclusive && live.MilliHz == 0) actual.MilliHz = 0;
                live = actual;
                Save();
                return;
            }
            Apply(rollback);
            VideoDisplay.Switch(rollback);
        }

        private void Save()
        {
            var settings = LocalPlayerProfile.Current.Data.Settings;
            var saved = live;
            if (!VideoDisplay.CanSwitch)
            {
                saved.Mode = settings.Video.Mode;
                saved.Width = settings.Video.Width;
                saved.Height = settings.Video.Height;
                saved.MilliHz = settings.Video.MilliHz;
            }
            settings.Video = saved;
            settings.Fullscreen = saved.Mode != VideoOptions.Window;
            settings.VSync = live.Sync;
            settings.ReducedResolution = live.Scale == 75;
            settings.HideBlood = live.HideBlood;
            settings.CameraShakeReduction = 1 - live.Shake / 100f;
            LocalPlayerProfile.Current.Save();
        }

        private void Update()
        {
            if (Previewing && Seconds == 0) FinishPreview(false);
            elapsed += Time.unscaledDeltaTime;
            frames++;
            if (elapsed < .5f) return;
            Timing = $"{frames / elapsed:0} FPS   ·   {elapsed * 1000 / frames:0.0} ms";
            elapsed = 0;
            frames = 0;
        }

        private void OnGUI()
        {
            if (!live.ShowFps || Event.current.type != EventType.Repaint) return;
            counter ??= new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
            GUI.Box(new Rect(10, 8, 166, 25), Timing, counter);
        }

        private void OnApplicationQuit() => FinishPreview(false);

        private void OnDestroy()
        {
            if (instance != this) return;
            instance = null;
            if (pipeline && QualitySettings.renderPipeline == pipeline) QualitySettings.renderPipeline = previous;
            if (pipeline) Destroy(pipeline);
            if (profile)
            {
                foreach (var component in profile.components) if (component) Destroy(component);
                Destroy(profile);
            }
            QualitySettings.vSyncCount = oldSync;
            Application.targetFrameRate = oldRate;
            QualitySettings.lodBias = oldLod;
            QualitySettings.meshLodThreshold = oldMeshThreshold;
            QualitySettings.anisotropicFiltering = oldFilter;
            if (QualitySettings.globalTextureMipmapLimit != oldMip) QualitySettings.globalTextureMipmapLimit = oldMip;
        }
    }
}
