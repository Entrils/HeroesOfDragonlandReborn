using System;
using System.Collections.Generic;
using HeroesOfDragonland.Presentation;
using HeroesOfDragonland.Profiles;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    internal sealed partial class GraphicsPage : VisualElement
    {
        private readonly VideoRuntime runtime;
        private VideoOptions draft;
        private readonly List<Action> refresh = new();
        private readonly List<Vector2Int> sizes = new();
        private readonly List<int> rates = new();
        private readonly Button[] sections = new Button[3], presets = new Button[4];
        private readonly VisualElement[] groups = new VisualElement[3], bars = new VisualElement[3];
        private readonly ScrollView scroll;
        private readonly VisualElement dialog, editor;
        private readonly Button apply, revert, keep;
        private readonly Label title, copy, cost, pixels, timing, badge, countdown, pending;
        private readonly string[] tierNames = { L.Source("Low"), L.Source("Medium"), L.Source("High"), L.Source("Ultra") };
        private string hintTitle, hintText;
        private int impact;
        private bool confirming;
        internal bool Confirming => confirming;

        internal GraphicsPage()
        {
            name = "GraphicsPage";
            AddToClassList("video");
            runtime = VideoRuntime.Instance;
            if (!runtime) { Add(L.Label("Graphics unavailable")); return; }
            draft = runtime.Live;
            editor = Box(this, "video-editor");
            var hardware = Box(editor, "video-hardware");
            var gpu = new Label(SystemInfo.graphicsDeviceName +
                (SystemInfo.graphicsMemorySize > 0 ? $"   ·   {SystemInfo.graphicsMemorySize / 1024f:0.#} GB" : ""));
            gpu.AddToClassList("video-gpu");
            hardware.Add(gpu);
            timing = new Label();
            timing.AddToClassList("video-time");
            hardware.Add(timing);

            var quality = Box(editor, "video-presets");
            badge = new Label();
            badge.AddToClassList("video-badge");
            quality.Add(badge);
            for (int i = 0; i < presets.Length; i++)
            {
                int index = i;
                presets[i] = ActionButton(quality, "Preset" + i, tierNames[i], () => SetPreset(index));
            }
            var recommend = ActionButton(quality, "RecommendQuality", L.Source("Recommend"), () =>
                SetPreset(VideoOptions.Recommend(SystemInfo.graphicsMemorySize)));
            recommend.AddToClassList("video-auto");
            Hint(recommend, L.Source("Recommend"), L.Source("Selects a starting preset from video memory. It does not change resolution or camera preferences."), 0);
            var tabs = Box(editor, "video-tabs");
            string[] headings = { L.Source("Display"), L.Source("Quality"), L.Source("Image") };
            for (int i = 0; i < sections.Length; i++)
            {
                int index = i;
                sections[i] = ActionButton(tabs, "VideoSection" + i, headings[i], () => Section(index));
            }
            var body = Box(editor, "video-body");
            scroll = new ScrollView(ScrollViewMode.Vertical) { name = "VideoList" };
            scroll.AddToClassList("video-list");
            body.Add(scroll);
            for (int i = 0; i < groups.Length; i++) groups[i] = Box(scroll, "video-group");
            var info = Box(body, "video-description");
            title = new Label();
            title.AddToClassList("video-title");
            info.Add(title);
            copy = new Label();
            copy.AddToClassList("video-copy");
            info.Add(copy);
            cost = new Label();
            cost.AddToClassList("video-cost");
            info.Add(cost);
            var meter = Box(info, "video-meter");
            for (int i = 0; i < 3; i++) bars[i] = Box(meter, "video-bar");
            pixels = new Label { name = "RenderSize" };
            pixels.AddToClassList("video-pixels");
            info.Add(pixels);

            BuildScreen();
            BuildQuality();
            BuildImage();
            var footer = Box(editor, "video-footer");
            ActionButton(footer, "GraphicsDefaults", L.Source("Restore defaults"), Defaults);
            pending = L.Label("Unsaved changes");
            pending.AddToClassList("video-pending");
            Box(footer, "video-space").Add(pending);
            revert = ActionButton(footer, "GraphicsRevert", L.Source("Discard"), ResetDraft);
            apply = ActionButton(footer, "GraphicsApply", L.Source("Apply"), Apply);
            apply.AddToClassList("video-primary");

            dialog = Box(this, "video-dialog");
            dialog.name = "ConfirmVideoMode";
            var prompt = L.Label("Keep these display settings?");
            prompt.AddToClassList("video-title");
            dialog.Add(prompt);
            countdown = new Label();
            countdown.AddToClassList("video-countdown");
            dialog.Add(countdown);
            var answers = Box(dialog, "video-answers");
            ActionButton(answers, "UndoVideoMode", L.Source("Revert"), () => Finish(false));
            keep = ActionButton(answers, "KeepVideoMode", L.Source("Keep changes"), () => Finish(true));
            keep.AddToClassList("video-primary");
            dialog.style.display = DisplayStyle.None;
            RegisterCallback<GeometryChangedEvent>(evt => EnableInClassList("video-compact", evt.newRect.width < 740));
            RegisterCallback<DetachFromPanelEvent>(_ => Dismiss());
            schedule.Execute(Tick).Every(200);
            ResetDraft();
            Section(0);
            L.Watch(this, Refresh);
        }

        private static VisualElement Box(VisualElement parent, string css)
        {
            var box = new VisualElement();
            box.AddToClassList(css);
            parent.Add(box);
            return box;
        }

        private static Button ActionButton(VisualElement parent, string id, string label, Action click)
        {
            var button = new Button(click) { name = id };
            button.AddToClassList("video-button");
            L.Bind(button, label);
            parent.Add(button);
            return button;
        }

        private void SetPreset(int tier)
        {
            draft.Detail = VideoDetail.Preset(tier);
            Section(1);
            Refresh();
        }

        private void Section(int index)
        {
            for (int i = 0; i < sections.Length; i++)
            {
                sections[i].EnableInClassList("video-current", i == index);
                groups[i].style.display = i == index ? DisplayStyle.Flex : DisplayStyle.None;
            }
            scroll.scrollOffset = Vector2.zero;
            if (groups[index].childCount > 0 && groups[index].ElementAt(0).userData is Action show) show();
        }

        private void Defaults()
        {
            var defaults = VideoOptions.Default(true, false, false, draft.HideBlood, 100);
            defaults.Width = Display.main.systemWidth;
            defaults.Height = Display.main.systemHeight;
            VideoDisplay.Resolve(ref defaults);
            draft = defaults;
            Modes();
            Refresh();
        }

        private void Modes()
        {
            sizes.Clear();
            sizes.AddRange(VideoDisplay.Sizes(draft.Mode));
            rates.Clear();
            rates.AddRange(VideoDisplay.Rates(draft));
        }

        internal void ResetDraft()
        {
            if (!runtime) return;
            draft = runtime.Live;
            Modes();
            Refresh();
        }

        internal void Dismiss()
        {
            if (!runtime) return;
            if (confirming) Finish(false);
            else ResetDraft();
        }

        private void Apply()
        {
            if (!runtime || confirming) return;
            runtime.TryApply(draft);
            if (!runtime.Previewing) { ResetDraft(); return; }
            confirming = true;
            editor.SetEnabled(false);
            dialog.style.display = DisplayStyle.Flex;
            Tick();
            keep.schedule.Execute(() => { if (confirming) keep.Focus(); });
        }

        internal void Finish(bool accept)
        {
            if (!confirming) return;
            runtime.FinishPreview(accept);
            confirming = false;
            dialog.style.display = DisplayStyle.None;
            editor.SetEnabled(true);
            ResetDraft();
            if (panel != null) sections[0].Focus();
        }

        private void Tick()
        {
            if (!runtime || !confirming && resolvedStyle.display == DisplayStyle.None) return;
            timing.text = runtime.Timing;
            if (!confirming) return;
            if (!runtime.Previewing) { Finish(false); return; }
            countdown.text = $"{Screen.width} × {Screen.height}   ·   " + L.Format("Reverting in {0}s", runtime.Seconds);
        }

        private void Refresh()
        {
            if (!runtime) return;
            foreach (var update in refresh) update();
            int tier = draft.Detail.Tier();
            for (int i = 0; i < presets.Length; i++) presets[i].EnableInClassList("video-selected", i == tier);
            badge.text = tier < 0 ? L.Tr("Customized") : L.Tr("Preset");
            bool changed = !draft.Equals(runtime.Live);
            pending.style.display = changed ? DisplayStyle.Flex : DisplayStyle.None;
            apply.SetEnabled(changed);
            revert.SetEnabled(changed);
            pixels.text = L.Tr("3D resolution") + "\n" + Mathf.RoundToInt(draft.Width * draft.Scale / 100f) +
                " × " + Mathf.RoundToInt(draft.Height * draft.Scale / 100f) + "   ·   " + draft.Scale + "%";
            ShowHint();
        }

        private void ShowHint()
        {
            title.text = L.Tr(hintTitle);
            copy.text = L.Tr(hintText);
            cost.text = impact == 0 ? "" : L.Tr("GPU impact") + "   ·   " + L.Tr(tierNames[impact - 1]);
            for (int i = 0; i < bars.Length; i++)
            {
                bars[i].style.display = impact == 0 ? DisplayStyle.None : DisplayStyle.Flex;
                bars[i].EnableInClassList("video-lit", i < impact);
            }
        }

        private void Hint(VisualElement row, string label, string description, int load)
        {
            void Show() { hintTitle = label; hintText = description; impact = load; ShowHint(); }
            row.userData = (Action)Show;
            row.RegisterCallback<PointerEnterEvent>(_ => Show());
            row.RegisterCallback<FocusInEvent>(_ => Show());
        }
    }
}
