using HeroesOfDragonland.Audio;
using HeroesOfDragonland.Profiles;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    [DisallowMultipleComponent]
    public sealed class PlaytestSettings : MonoBehaviour
    {
        private static readonly string[] VolumeNames = { L.Source("Master volume"), L.Source("Music volume"), L.Source("Effects volume") };
        [SerializeField] private AudioPreferences audio;
        public static float MouseMultiplier => LocalPlayerProfile.Current.Data.Settings.MouseSensitivity;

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

        public void Save()
        {
            if (Application.isBatchMode && !LocalPlayerProfile.WriteMatchTotals) return;
            audio?.Save();
            LocalPlayerProfile.Current.Save();
        }

        private void OnApplicationQuit() => Save();
    }
}
