using HeroesOfDragonland.Audio;
using HeroesOfDragonland.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    [DisallowMultipleComponent, RequireComponent(typeof(UIDocument))]
    public sealed class AudioSettingsView : MonoBehaviour
    {
        [SerializeField] private AudioPreferences preferences;
        [SerializeField] private GameAudioService audioService;
        [SerializeField] private LocalGameplayInputGate inputGate;
        private VisualElement root, panel;
        private readonly Slider[] sliders = new Slider[3];
        private bool open;
        public bool IsOpen => open;
        private void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear(); root.pickingMode = PickingMode.Ignore;
            var button = new Button(() => SetOpen(!open)) { text = L.Tr("Audio") };
            button.style.position = Position.Absolute; button.style.left = 18; button.style.bottom = 58;
            var sheet = Resources.Load<StyleSheet>("Dragonland/FrontEnd");
            if (sheet != null) root.styleSheets.Add(sheet);
            button.style.height = 34;
            button.style.paddingLeft = button.style.paddingRight = 12;
            HudGlass.Shortcut(button);
            root.Add(button);
            button.schedule.Execute(() => button.text = L.Tr("Audio") + " [" + PlayerBindings.Hint(PlayerControl.Audio) + "]").Every(160);
            panel = new VisualElement(); panel.name = "AudioSettings";
            panel.style.position = Position.Absolute; panel.style.left = 18; panel.style.bottom = 98;
            panel.style.width = 300; panel.style.maxWidth = Length.Percent(90);
            panel.style.paddingLeft = panel.style.paddingRight = 16; panel.style.paddingTop = panel.style.paddingBottom = 12;
            HudMetalwork.StyleWindow(panel, true);
            panel.AddToClassList("dl-settings");
            panel.Add(HudMetalwork.WindowHeader("Audio"));
            string[] labels = { "Master", "Music", "SFX" };
            for (int i = 0; i < sliders.Length; i++)
            {
                int index = i;
                var slider = new Slider(labels[i], 0, 1) { name = "Audio" + labels[i], showInputField = true };
                slider.RegisterValueChangedCallback(change => preferences?.Set(index, change.newValue));
                slider.style.marginTop = 12; sliders[i] = slider; panel.Add(slider);
            }
            var close = new Button(() => SetOpen(false)) { text = L.Tr("Close") };
            HudGlass.Gloss(close);
            close.AddToClassList("dl-action");
            panel.Add(close); root.Add(panel);
            if (preferences != null) preferences.Changed += Refresh;
            SetOpen(false); Refresh();
        }
        private void Update()
        {
#if UNITY_EDITOR || DEBUG
            if (ClosedAlphaFeedbackMenu.CapturesInput) return;
#endif
            if (!Application.isFocused) return;
            if (PlayerBindings.Pressed(PlayerControl.Audio)) SetOpen(!open);
            else if (open && PlayerBindings.Pressed(PlayerControl.Menu)) SetOpen(false);
        }
        private void Start() => Refresh();
        private void Refresh() { for (int i = 0; i < sliders.Length; i++) sliders[i]?.SetValueWithoutNotify(preferences != null ? preferences.Get(i) : 0); }
        public void SetOpen(bool value)
        {
            open = value; if (panel != null) panel.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            inputGate?.SetBlocked(this, open);
            if (!open) preferences?.Save();
            else { Refresh(); audioService?.Play(AudioCue.UiClick, Vector3.zero, this); }
        }
        private void OnDisable()
        {
            if (preferences != null) preferences.Changed -= Refresh;
            SetOpen(false); root?.Clear();
        }
    }
}
