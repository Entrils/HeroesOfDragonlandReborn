using HeroesOfDragonland.Audio;
using HeroesOfDragonland.Profiles;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HeroesOfDragonland.UI
{
    [DisallowMultipleComponent]
    public sealed class PlaytestSettings : MonoBehaviour
    {
        private static readonly string[] VolumeNames = { L.Source("Master volume"), L.Source("Music volume"), L.Source("Effects volume") };
        [SerializeField] private AudioPreferences audio;
        private UniversalRenderPipelineAsset graphics;
        private RenderPipelineAsset previousPipeline;
        private bool fullscreen, vsync, reducedResolution;
        public static float MouseMultiplier => LocalPlayerProfile.Current.Data.Settings.MouseSensitivity;

        private void Start()
        {
            if (Application.isBatchMode) return;
            var settings = LocalPlayerProfile.Current.Data.Settings;
            fullscreen = settings.Fullscreen;
            vsync = settings.VSync;
            reducedResolution = settings.ReducedResolution;
            ApplyGraphics();
        }

        internal void BuildAudio(VisualElement page)
        {
            var preferences = LocalPlayerProfile.Current.Data.Settings;
            for (int i = 0; i < VolumeNames.Length; i++)
            {
                int channel = i;
                AddSlider(page, VolumeNames[i], 0, 1, preferences.Volume(channel), value =>
                {
                    if (audio != null) audio.Set(channel, value);
                    else preferences.SetVolume(channel, value);
                }).name = "Volume" + channel;
            }
#if UNITY_EDITOR || DEBUG
            if (TryGetComponent<PlaytestDiagnostics>(out var diagnostics))
            {
                var recording = new Toggle { value = diagnostics.Recording };
                L.Watch(recording, () => recording.label = L.Tr("Record playtest diagnostics"));
                recording.RegisterValueChangedCallback(evt => diagnostics.SetRecording(evt.newValue));
                page.Add(recording);
            }
#endif
        }

        internal void BuildSensitivity(VisualElement page) =>
            AddSlider(page, L.Source("Mouse sensitivity"), .25f, 3f, MouseMultiplier,
                value => LocalPlayerProfile.Current.Data.Settings.MouseSensitivity = value);

        internal void BuildDisplay(VisualElement page)
        {
            var preferences = LocalPlayerProfile.Current.Data.Settings;
            AddToggle(L.Source("Borderless fullscreen"), preferences.Fullscreen, value => fullscreen = preferences.Fullscreen = value);
            AddToggle(L.Source("VSync"), preferences.VSync, value => vsync = preferences.VSync = value);
            AddToggle(L.Source("Reduce 3D render scale to 75%"), preferences.ReducedResolution, value => reducedResolution = preferences.ReducedResolution = value);

            var blood = new Toggle { value = !preferences.HideBlood };
            L.Watch(blood, () => blood.label = L.Tr("Blood effects"));
            blood.RegisterValueChangedCallback(evt => preferences.HideBlood = !evt.newValue);
            page.Add(blood);
            AddSlider(page, L.Source("Camera shake"), 0, 1, 1 - preferences.CameraShakeReduction,
                value => preferences.CameraShakeReduction = 1 - value);

            void AddToggle(string label, bool initial, System.Action<bool> change)
            {
                var toggle = new Toggle { value = initial };
                L.Watch(toggle, () => toggle.label = L.Tr(label));
                toggle.RegisterValueChangedCallback(evt => { change(evt.newValue); ApplyGraphics(); });
                page.Add(toggle);
            }
        }

        private static Slider AddSlider(VisualElement page, string label, float min, float max, float initial, System.Action<float> change)
        {
            var slider = new Slider(min, max) { value = initial };
            L.Watch(slider, () => slider.label = L.Tr(label));
            string Format(float value) => max == 1 ? value.ToString("P0") : value.ToString("0.00") + "×";
            var readout = new Label(Format(initial));
            readout.AddToClassList("dl-value");
            slider.Add(readout);
            slider.RegisterValueChangedCallback(evt => { change(evt.newValue); readout.text = Format(evt.newValue); });
            page.Add(slider);
            return slider;
        }

        private void ApplyGraphics()
        {
            if (Screen.fullScreen != fullscreen) Screen.fullScreenMode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            QualitySettings.vSyncCount = vsync ? 1 : 0;
            Application.targetFrameRate = 60;
            if (reducedResolution && graphics == null && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset source)
            {
                previousPipeline = QualitySettings.renderPipeline;
                graphics = Instantiate(source);
                graphics.renderScale = .75f;
                QualitySettings.renderPipeline = graphics;
            }
            else if (!reducedResolution) RestorePipeline();
        }

        private void RestorePipeline()
        {
            if (graphics == null) return;
            if (QualitySettings.renderPipeline == graphics) QualitySettings.renderPipeline = previousPipeline;
            Destroy(graphics);
            graphics = null;
        }

        public void Save()
        {
            if (Application.isBatchMode && !LocalPlayerProfile.WriteMatchTotals) return;
            audio?.Save();
            LocalPlayerProfile.Current.Save();
        }

        private void OnDestroy() => RestorePipeline();
        private void OnApplicationQuit() => Save();
    }
}
