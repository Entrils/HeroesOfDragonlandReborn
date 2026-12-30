using System;
using System.Collections.Generic;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.Profiles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    internal sealed class SettingsPage : VisualElement
    {
        private readonly VisualElement[] pages = new VisualElement[4];
        private readonly Button[] tabs = new Button[4];
        private readonly GraphicsPage graphics;
        private readonly List<(PlayerControl action, int slot, Button cap)> caps = new();
        private readonly Label status;
        private readonly Button clear;
        private Button listening;
        private int armedFrame;
        private int cancelFrame = -1;
        private float pulseStarted;
        private bool waitForMouseRelease;

        internal SettingsPage(PlaytestSettings settings, Action close)
        {
            name = "SettingsPage";
            AddToClassList("dl-settings-page");
            L.Style(this);
            var header = HudMetalwork.WindowHeader("Settings");
            header.Add(ButtonFor(L.Source("Back"), close));
            Add(header);
            RegisterCallback<DetachFromPanelEvent>(_ => Cancel());
            var row = new VisualElement();
            row.AddToClassList("dl-settings-tabs");
            Add(row);
            string[] headings = { L.Source("Audio"), L.Source("Graphics"), L.Source("Controls"), L.Source("Language") };
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                tabs[i] = ButtonFor(headings[i], () => Select(index));
                if (index == 1) tabs[i].name = "Display";
                tabs[i].AddToClassList("dl-branch");
                row.Add(tabs[i]);
                pages[i] = new VisualElement();
                pages[i].AddToClassList("dl-settings");
                Add(pages[i]);
            }
            settings.BuildAudio(pages[0]);
            graphics = new GraphicsPage();
            pages[1].Add(graphics);
            settings.BuildSensitivity(pages[2]);
            BuildLanguages(pages[3]);
            status = new Label(L.Tr("Choose a keycap to change it."));
            status.AddToClassList("dl-binding-status");
            pages[2].Add(status);
            var tools = new VisualElement();
            tools.AddToClassList("dl-settings-tabs");
            clear = ButtonFor(L.Source("Clear selected"), ClearBinding);
            tools.Add(clear);
            tools.Add(ButtonFor(L.Source("Restore defaults"), ConfirmReset));
            pages[2].Add(tools);

            var scroll = new ScrollView();
            scroll.AddToClassList("dl-binding-list");
            pages[2].Add(scroll);
            string group = null;
            foreach (var binding in PlayerBindings.Definitions)
            {
                if (group != binding.Group)
                {
                    group = binding.Group;
                    var title = L.Label(group);
                    title.AddToClassList("dl-section-title");
                    scroll.Add(title);
                }
                var entry = new VisualElement();
                entry.AddToClassList("dl-binding-row");
                var label = L.Label(binding.Title);
                label.AddToClassList("dl-binding-name");
                entry.Add(label);
                for (int slot = 0; slot < 2; slot++)
                {
                    var cap = new Button { name = binding.Action + "-" + slot };
                    bool primary = slot == 0;
                    L.Watch(cap, () => cap.tooltip = L.Format(primary ? L.Source("{0} (primary)") : L.Source("{0} (secondary)"), L.Tr(binding.Title)));
                    cap.AddToClassList("dl-keycap");
                    int index = slot;
                    cap.clicked += () => { if (listening == cap) Apply("Mouse1"); else Arm(cap); };
                    caps.Add((binding.Action, index, cap));
                    entry.Add(cap);
                }
                scroll.Add(entry);
            }

            RegisterCallback<KeyDownEvent>(evt =>
            {
                if (graphics.Confirming && evt.keyCode == KeyCode.Escape)
                {
                    cancelFrame = Time.frameCount;
                    graphics.Finish(false);
                    evt.StopImmediatePropagation();
                }
                else if (listening != null)
                {
                    if (evt.keyCode == KeyCode.Escape) CancelCapture();
                    evt.StopImmediatePropagation();
                }
                else if (evt.keyCode == KeyCode.Escape && cancelFrame != Time.frameCount)
                {
                    close();
                    evt.StopImmediatePropagation();
                }
            }, TrickleDown.TrickleDown);
            RegisterCallback<NavigationSubmitEvent>(evt =>
            {
                if (listening != null && focusController?.focusedElement == listening) evt.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            RegisterCallback<NavigationMoveEvent>(evt =>
            {
                if (listening != null && focusController?.focusedElement == listening) evt.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            RegisterCallback<NavigationCancelEvent>(evt =>
            {
                if (graphics.Confirming) { cancelFrame = Time.frameCount; graphics.Finish(false); }
                else if (listening != null) CancelCapture();
                else if (cancelFrame != Time.frameCount) close();
                evt.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            schedule.Execute(Poll).Every(16);
            Select(0);
            L.Watch(this, Cancel);
        }

        private static void BuildLanguages(VisualElement page)
        {
            page.Add(new LanguageDropdown("InterfaceLanguage", L.Source("Choose display language"), L.Names.Length,
                () => L.Current, L.Select));

            var profile = LocalPlayerProfile.Current;
            page.Add(new LanguageDropdown("VoiceLanguage", L.Source("Voice language"), 2,
                () => profile.Data.Settings.VoiceLanguage == "ru" ? 1 : 0,
                index =>
                {
                    profile.Data.Settings.VoiceLanguage = L.Codes[index];
                    profile.Save();
                }));

            var notice = L.Label("Voice language is saved for future voice-over.");
            notice.AddToClassList("dl-binding-status");
            page.Add(notice);
        }

        internal void FocusTab() => tabs[0].Focus();

        internal void Dismiss()
        {
            graphics.Dismiss();
            Select(0);
        }

        private static Button ButtonFor(string text, Action action)
        {
            var button = new Button(action) { name = text };
            L.Bind(button, text);
            button.AddToClassList("dl-action");
            return button;
        }

        private void Select(int index)
        {
            if (graphics.Confirming) graphics.Finish(false);
            EnableInClassList("video-open", index == 1);
            if (parent != null && parent.ClassListContains("dl-menu-frame"))
                parent.EnableInClassList("video-frame", index == 1);
            Cancel();
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i].EnableInClassList("dl-branch-selected", i == index);
                pages[i].style.display = i == index ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void Arm(Button cap)
        {
            Cancel();
            listening = cap;
            armedFrame = Time.frameCount;
            pulseStarted = Time.unscaledTime;
            waitForMouseRelease = Mouse.current?.leftButton.isPressed == true;
            cap.AddToClassList("dl-keycap-listening");
            cap.text = "…";
            cap.Focus();
            status.text = L.Tr("Press a key or mouse button. Click this keycap again for LMB. Esc cancels.");
            clear.SetEnabled(true);
        }

        private void CancelCapture()
        {
            cancelFrame = Time.frameCount;
            Cancel();
        }

        internal void Cancel()
        {
            if (listening != null)
            {
                listening.RemoveFromClassList("dl-keycap-listening");
                listening.style.backgroundColor = StyleKeyword.Null;
                listening.style.scale = StyleKeyword.Null;
                listening = null;
            }
            if (status != null) status.text = L.Tr("Choose a keycap to change it.");
            clear?.SetEnabled(false);
            foreach (var cap in caps) cap.cap.text = PlayerBindings.Label(PlayerBindings.Binding(cap.action, cap.slot));
        }

        private void Poll()
        {
            if (listening == null || !Application.isFocused) return;
            float pulse = .5f + .5f * Mathf.Sin((Time.unscaledTime - pulseStarted) * 7f);
            listening.style.backgroundColor = Color.Lerp(new Color32(112, 93, 64, 255), new Color32(241, 192, 106, 255), pulse);
            listening.style.scale = new Scale(Vector3.one * (1f + pulse * .045f));
            if (Time.frameCount == armedFrame) return;

            var keyboard = Keyboard.current;
            if (keyboard != null)
                foreach (var key in keyboard.allKeys)
                    if (key.wasPressedThisFrame)
                    {
                        if (key.keyCode == Key.Escape) CancelCapture();
                        else Apply(key.keyCode.ToString());
                        return;
                    }

            var mouse = Mouse.current;
            if (mouse == null) return;
            if (waitForMouseRelease)
            {
                waitForMouseRelease = mouse.leftButton.isPressed;
                return;
            }
            if (mouse.rightButton.wasPressedThisFrame) Apply("Mouse2");
            else if (mouse.middleButton.wasPressedThisFrame) Apply("Mouse3");
            else if (mouse.backButton.wasPressedThisFrame) Apply("Mouse4");
            else if (mouse.forwardButton.wasPressedThisFrame) Apply("Mouse5");
        }

        private void ClearBinding() => Apply("");

        private void Apply(string token)
        {
            if (listening == null) return;
            var target = caps.Find(entry => entry.cap == listening);
            if (!PlayerBindings.Assign(target.action, target.slot, token, out var error))
            {
                status.text = string.IsNullOrEmpty(error) ? L.Tr("This key is reserved. Choose another key.") : error;
                return;
            }
            Cancel();
            status.text = token == "" ? L.Tr("Binding cleared.") : L.Format("Assigned {0}.", PlayerBindings.Label(token));
        }

        private void ConfirmReset()
        {
            Cancel();
            var confirmation = new VisualElement();
            confirmation.AddToClassList("dl-settings-tabs");
            var prompt = L.Label("Restore all default bindings?");
            confirmation.Add(prompt);
            confirmation.Add(ButtonFor(L.Source("Restore"), () => { PlayerBindings.ResetDefaults(); confirmation.RemoveFromHierarchy(); Cancel(); }));
            confirmation.Add(ButtonFor(L.Source("Cancel"), confirmation.RemoveFromHierarchy));
            if (pages[2].Q("ResetBindings") == null)
            {
                confirmation.name = "ResetBindings";
                pages[2].Insert(2, confirmation);
            }
        }
    }
}
