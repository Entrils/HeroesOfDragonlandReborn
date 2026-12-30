using System;
using HeroesOfDragonland.Presentation;
using HeroesOfDragonland.Profiles;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    internal sealed partial class GraphicsPage
    {
        private VisualElement Row(int section, string id, string label, string description, int load)
        {
            var row = Box(groups[section], "video-row");
            row.name = id + "Row";
            var caption = L.Label(label);
            caption.AddToClassList("video-caption");
            row.Add(caption);
            Hint(row, label, description, load);
            return row;
        }

        private void Choice(int section, string id, string label, string description, int load,
            Func<int> read, Action<int> write, Func<int> count, Func<int,string> option, Func<bool> enabled = null)
        {
            var row = Row(section, id, label, description, load);
            var field = Box(row, "video-choice");
            void Pick(int index) { write(index); Refresh(); }
            void Step(int direction) => Pick((Math.Max(0, read()) + count() + direction) % count());
            var prev = new Button(() => Step(-1)) { text = "‹", tabIndex = -1 };
            prev.AddToClassList("video-arrow");
            field.Add(prev);
            var value = new Button { name = id };
            value.AddToClassList("video-value");
            field.Add(value);
            value.clicked += () =>
            {
                var menu = new GenericDropdownMenu();
                var content = menu.contentContainer;
                var sheet = Resources.Load<StyleSheet>("Dragonland/FrontEnd");
                if (sheet) content.styleSheets.Add(sheet);
                content.AddToClassList("dl-language-popup");
                int selected = read();
                for (int i = 0; i < count(); i++)
                {
                    int index = i;
                    menu.AddItem(option(index), index == selected, () => Pick(index));
                    var caption = content.ElementAt(content.childCount - 1).Q<Label>();
                    if (caption != null) L.Style(caption);
                }
                menu.DropDown(field.worldBound, value, DropdownMenuSizeMode.Fixed);
            };
            var next = new Button(() => Step(1)) { text = "›", tabIndex = -1 };
            next.AddToClassList("video-arrow");
            field.Add(next);
            value.RegisterCallback<NavigationMoveEvent>(evt =>
            {
                if (evt.direction != NavigationMoveEvent.Direction.Left && evt.direction != NavigationMoveEvent.Direction.Right) return;
                Step(evt.direction == NavigationMoveEvent.Direction.Left ? -1 : 1);
                evt.StopPropagation();
            });
            refresh.Add(() =>
            {
                int index = read();
                value.text = index < 0 || index >= count() ? "—" : option(index);
                field.SetEnabled(count() > 1 && (enabled == null || enabled()));
            });
        }

        private void Options(int section, string id, string label, string hint, int load,
            Func<int> read, Action<int> write, string[] options, Func<bool> enabled = null)
            => Choice(section, id, label, hint, load, read, write, () => options.Length, i => L.Tr(options[i]), enabled);

        private void Range(int section, string id, string label, string hint, int load, int min, int max,
            Func<int> read, Action<int> write, string suffix, Func<bool> enabled = null)
        {
            var row = Row(section, id, label, hint, load);
            var field = Box(row, "video-choice");
            var slider = new SliderInt(min, max) { name = id };
            slider.AddToClassList("video-slider");
            field.Add(slider);
            var value = new Label();
            value.AddToClassList("video-number");
            field.Add(value);
            slider.RegisterValueChangedCallback(evt => { write(evt.newValue); Refresh(); });
            refresh.Add(() =>
            {
                int current = read();
                slider.SetValueWithoutNotify(current);
                value.text = suffix == "EV" ? (current / 10f).ToString("+0.0;-0.0;0.0") + " EV" : current + suffix;
                field.SetEnabled(enabled == null || enabled());
            });
        }

        private void Flag(int section, string id, string label, string hint, Func<bool> read, Action<bool> write)
        {
            var row = Row(section, id, label, hint, 0);
            var field = Box(row, "video-choice");
            var toggle = new Toggle { name = id };
            toggle.AddToClassList("video-toggle");
            field.Add(toggle);
            toggle.RegisterValueChangedCallback(evt => { write(evt.newValue); Refresh(); });
            refresh.Add(() =>
            {
                toggle.SetValueWithoutNotify(read());
                toggle.text = read() ? L.Tr("On") : L.Tr("Off");
            });
        }

        private void BuildScreen()
        {
            var modes = new[] { L.Source("Borderless fullscreen"), L.Source("Windowed"), L.Source("Exclusive fullscreen") };
            Choice(0, "DisplayMode", L.Source("Window mode"),
                L.Source("Borderless uses the desktop. Exclusive mode lets you select the monitor refresh rate on Windows."), 0,
                () => draft.Mode, i => { draft.Mode = i; draft.MilliHz = 0; VideoDisplay.Resolve(ref draft); Modes(); },
                () => VideoDisplay.Exclusive ? 3 : 2, i => L.Tr(modes[i]), () => VideoDisplay.CanSwitch);
            Choice(0, "Resolution", L.Source("Resolution"),
                L.Source("Choose a supported output size. The native monitor resolution gives the clearest interface."), 3,
                () => sizes.IndexOf(new Vector2Int(draft.Width, draft.Height)), i =>
                { draft.Width = sizes[i].x; draft.Height = sizes[i].y; draft.MilliHz = 0; Modes(); },
                () => sizes.Count, i => sizes[i].x + " × " + sizes[i].y, () => VideoDisplay.CanSwitch);
            Choice(0, "RefreshRate", L.Source("Refresh rate"),
                L.Source("Available in exclusive fullscreen. Automatic selects the highest supported rate."), 0,
                () => rates.IndexOf(draft.MilliHz), i => draft.MilliHz = rates[i], () => rates.Count,
                i => i == 0 ? L.Tr("Automatic") : (rates[i] / 1000f).ToString("0.###") + " Hz");
            Flag(0, "VSync", L.Source("VSync"), L.Source("Prevents tearing. When enabled, the display controls the frame rate."),
                () => draft.Sync, value => draft.Sync = value);
            Choice(0, "FrameLimit", L.Source("Frame rate limit"), L.Source("A stable limit can reduce power use and frame time spikes. Disable VSync to change it."), 0,
                () => Array.IndexOf(VideoOptions.Caps, draft.FrameLimit), i => draft.FrameLimit = VideoOptions.Caps[i],
                () => VideoOptions.Caps.Length, i => i == 0 ? L.Tr("Unlimited") : VideoOptions.Caps[i] + " FPS", () => !draft.Sync);
            Flag(0, "ShowFps", L.Source("FPS counter"), L.Source("Shows average frames per second and frame time in milliseconds."),
                () => draft.ShowFps, value => draft.ShowFps = value);
            Range(0, "RenderScale", L.Source("Render scale"), L.Source("Lower values improve performance. Above 100% the scene is supersampled. Interface resolution stays unchanged."),
                3, 50, 150, () => draft.Scale, value => draft.Scale = value, "%");
            Options(0, "Upscaling", L.Source("Upscaling"), L.Source("Below 100% scale, FSR 1.0 reconstructs details. Linear filtering is faster but softer."),
                1, () => draft.Fsr ? 1 : 0, i => draft.Fsr = i == 1, new[] { L.Source("Linear"), "AMD FSR 1.0" }, () => draft.Scale < 100);
            Range(0, "Sharpness", L.Source("FSR sharpness"), L.Source("Sharpens fine edges when FSR is active. High values can add halos."),
                1, 0, 100, () => draft.Sharpness, value => draft.Sharpness = value, "%", () => draft.UseFsr);
        }

        private void BuildQuality()
        {
            Options(1, "Textures", L.Source("Texture quality"), L.Source("Higher resolutions retain surface detail but use more video memory."),
                2, () => draft.Detail.Textures, i => draft.Detail.Textures = i, new[] { tierNames[0], tierNames[1], tierNames[2] });
            Options(1, "Filtering", L.Source("Anisotropic filtering"), L.Source("Keeps roads and surfaces sharp when viewed at an angle."),
                1, () => draft.Detail.Filtering, i => draft.Detail.Filtering = i, new[] { L.Source("Off"), L.Source("Per texture"), L.Source("Forced") });
            Options(1, "Geometry", L.Source("Model detail"), L.Source("Higher levels keep detailed meshes visible farther away."),
                2, () => draft.Detail.Geometry, i => draft.Detail.Geometry = i, tierNames);
            Options(1, "Shadows", L.Source("Shadow quality"), L.Source("Controls shadow resolution and the number of sun shadow cascades."),
                3, () => draft.Detail.Shadows, i => draft.Detail.Shadows = i, new[] { L.Source("Off"), tierNames[0], tierNames[1], tierNames[2], tierNames[3] });
            Range(1, "ShadowRange", L.Source("Shadow distance"), L.Source("The range of real-time shadows in metres. Reduce this first in large outdoor areas."),
                3, 10, 90, () => draft.Detail.ShadowRange, value => draft.Detail.ShadowRange = value, " m", () => draft.Detail.Shadows > 0);
            Options(1, "Antialiasing", L.Source("Anti-aliasing"), L.Source("FXAA is fast. SMAA better preserves edges on armour, weapons and foliage."),
                2, () => draft.Detail.AntiAliasing, i => draft.Detail.AntiAliasing = i,
                new[] { L.Source("Off"), "FXAA", L.Source("SMAA Low"), L.Source("SMAA Medium"), L.Source("SMAA High") });
            Options(1, "Particles", L.Source("Ambient particles"), L.Source("Changes the density of leaves, dust and embers. Combat warnings stay visible."),
                2, () => draft.Detail.Particles, i => draft.Detail.Particles = i, tierNames);
            Range(1, "Bloom", L.Source("Bloom"), L.Source("Adds a soft glow to bright light sources and spell effects."),
                2, 0, 100, () => draft.Detail.Bloom, value => draft.Detail.Bloom = value, "%");
        }

        private void BuildImage()
        {
            Range(2, "FieldOfView", L.Source("Field of view"), L.Source("Vertical camera angle. Wider views show more of the battlefield but make distant targets smaller."),
                1, 50, 85, () => draft.FieldOfView, value => draft.FieldOfView = value, "°");
            Range(2, "Exposure", L.Source("Brightness"), L.Source("Adjusts scene exposure without changing the interface."), 0,
                -10, 10, () => draft.Exposure, value => draft.Exposure = value, "EV");
            Range(2, "Contrast", L.Source("Contrast"), L.Source("Adjusts the separation between dark and bright areas."),
                0, -30, 30, () => draft.Contrast, value => draft.Contrast = value, "%");
            Range(2, "Saturation", L.Source("Saturation"), L.Source("Changes colour intensity in the world."),
                0, -50, 50, () => draft.Saturation, value => draft.Saturation = value, "%");
            Range(2, "Vignette", L.Source("Vignette"), L.Source("Darkens the edges of the image to draw attention to the centre."),
                1, 0, 100, () => draft.Vignette, value => draft.Vignette = value, "%");
            Range(2, "MotionBlur", L.Source("Motion blur"), L.Source("Softens fast camera motion. Set to zero for a clearer view during rolls."),
                2, 0, 100, () => draft.Blur, value => draft.Blur = value, "%");
            Range(2, "CameraShake", L.Source("Camera shake"), L.Source("Reduces camera movement caused by impacts."),
                0, 0, 100, () => draft.Shake, value => draft.Shake = value, "%");
            Flag(2, "Blood", L.Source("Blood effects"), L.Source("Shows blood particles on hits."), () => !draft.HideBlood, value => draft.HideBlood = !value);
        }
    }
}
