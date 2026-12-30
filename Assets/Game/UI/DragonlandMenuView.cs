using HeroesOfDragonland.Player;
using System;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Profiles;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    internal sealed class DragonlandMenuView
    {
        internal sealed class Actions
        {
            internal Action PlayUnranked, PlayRanked, CreatePrivate;
#if UNITY_EDITOR
            internal Action PlayLocal;
#endif
            internal Action Training, Profile, Results, Quit;
#if UNITY_EDITOR || DEBUG
            internal Action Feedback;
#endif
            internal PlaytestSettings Settings;
            internal Action<string> JoinPrivate, CreateCustom, JoinCustom;
        }

        private readonly VisualElement screen, home, play, choices, frame;
        private readonly SettingsPage settingsPage;
        private readonly Label status, playerName, progress;
        private readonly VisualElement xpFill;
        private VisualElement entering, winTrack, winFill;
        private float transitionStart;
        private Label record;
        private long shownMatches = -1;
        private long shownExperience = -1;
        private int shownLanguage = -1;
        private int shownRating, ratingLanguage = -1;
        private bool shownProvisional;
        private readonly Button playButton, training, profile, settings, results;
        private readonly Actions actions;
        private readonly Button[] tabs = new Button[4];
        private TextField roomCode, customRoom;
        private Label rating;
        private string rememberedCode = "", rememberedRoom;
        private int mode;
        private bool showingPlay;

        internal DragonlandMenuView(VisualElement root, Actions actions, string initialRoom)
        {
            this.actions = actions;
            rememberedRoom = initialRoom;
            var styles = Resources.Load<StyleSheet>("Dragonland/FrontEnd");
            screen = Element("dl-menu");
            L.Style(screen);
            if (styles != null) screen.styleSheets.Add(styles);
            var art = Element("dl-menu-art");
            var texture = Resources.Load<Texture2D>("Dragonland/TitleValley");
            if (texture != null) art.style.backgroundImage = new StyleBackground(texture);
            art.pickingMode = PickingMode.Ignore;
            screen.Add(art);
            screen.RegisterCallback<GeometryChangedEvent>(evt =>
                screen.EnableInClassList("dl-menu-narrow", evt.newRect.width < 940));
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("dl-menu-scroll");
            scroll.contentContainer.AddToClassList("dl-menu-content");
            screen.Add(scroll);
            frame = Element("dl-menu-frame");
            scroll.Add(frame);

            var brand = Element("dl-menu-brand");
            brand.Add(Text("HEROES OF", "dl-menu-overline"));
            brand.Add(MenuHeraldry.Wordmark());
            brand.Add(Text("REBORN", "dl-menu-subtitle"));
            MenuHeraldry.Ornament(brand);
            frame.Add(brand);

            home = Element("dl-menu-home");
            HudGlass.Panel(home);
            frame.Add(home);
            playButton = ToolButton(home, L.Source("Play"), () => ShowPlay(true), MenuIcon.Play);
            playButton.AddToClassList("dl-menu-primary");
            training = ToolButton(home, L.Source("Training grounds"), actions.Training, MenuIcon.Training);
            results = ToolButton(home, L.Source("Match results"), actions.Results, MenuIcon.Results);
            var tools = Element("dl-menu-tools");
            home.Add(tools);
            settings = ToolButton(tools, L.Source("Settings"), () => ShowSettings(true), MenuIcon.Settings);
            ToolButton(tools, L.Source("Quit"), actions.Quit, MenuIcon.Quit);
#if UNITY_EDITOR || DEBUG
            if (actions.Feedback != null)
                AddButton(home, L.Source("Feedback"), actions.Feedback).AddToClassList("dl-menu-quiet");
#endif

            play = Element("dl-menu-play");
            HudGlass.Panel(play);
            frame.Add(play);
            var tabRow = Element("dl-menu-tabs");
            play.Add(tabRow);
            string[] names = { L.Source("Unranked"), L.Source("Ranked"), L.Source("Private"), L.Source("Custom") };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                tabs[i] = AddButton(tabRow, names[i], () => SelectMode(index, true));
                tabs[i].AddToClassList("dl-menu-tab");
            }
            choices = Element("dl-menu-choices");
            play.Add(choices);
            AddButton(play, L.Source("Back"), () => ShowPlay(false)).AddToClassList("dl-menu-quiet");
            settingsPage = new SettingsPage(actions.Settings, () => ShowSettings(false));
            HudMetalwork.StyleWindow(settingsPage, true);
            settingsPage.Query<Button>(className: "dl-action").ForEach(HudGlass.Gloss);
            frame.Add(settingsPage);
            Display(settingsPage, false);
            status = Text("", "dl-menu-status");
            frame.Add(status);

            profile = AddButton(screen, L.Source("Profile"), actions.Profile);
            profile.AddToClassList("dl-menu-profile");
            var emblem = ForgeIcons.Create(48);
            ForgeIcons.Emblem(emblem);
            HudGlass.Round(emblem, 9);
            profile.Add(emblem);
            var identity = Element("dl-menu-identity");
            playerName = Text("", "dl-menu-name");
            progress = Text("", "dl-menu-progress");
            identity.Add(playerName);
            identity.Add(progress);
            var xpTrack = Element("dl-profile-track");
            xpFill = Element("dl-profile-fill");
            xpTrack.Add(xpFill);
            identity.Add(xpTrack);
            profile.Add(identity);
            screen.Add(Text("v" + Application.version, "dl-menu-version"));

            screen.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Escape || !showingPlay) return;
                ShowPlay(false);
                evt.StopPropagation();
            });
            SelectMode(0);
            ShowPlay(false, false);
            Display(screen, false);
            root.Add(screen);
        }

        internal void Hide() => Display(screen, false);

        internal void Refresh(bool busy, bool trainingAvailable, bool trainingComplete,
            bool hasResults, string displayName, string connectionStatus, RankedPlayerData ranked,
            AccountProgression account)
        {
            bool wasVisible = screen.style.display.value != DisplayStyle.None;
            Display(screen, true);
            if (!wasVisible) Reveal(showingPlay ? play : home);
            AnimatePage();
            if (!wasVisible) (showingPlay ? tabs[mode] : playButton).schedule.Execute(() =>
            {
                if (screen.style.display.value != DisplayStyle.None) (showingPlay ? tabs[mode] : playButton).Focus();
            });
            Display(training, trainingAvailable);
            Display(results, hasResults);
            SetText(training, trainingComplete ? L.Tr("Replay training") : L.Tr("Training grounds"));
            if (playerName.text != displayName) playerName.text = displayName;
            if (shownExperience != account.Experience || shownLanguage != L.Current)
            {
                shownExperience = account.Experience;
                shownLanguage = L.Current;
                var target = account.NextLevelExperience;
                xpFill.style.width = Length.Percent(account.LevelFraction * 100);
                progress.text = $"{L.Tr("Lvl")} {account.Level}   ·   {shownExperience}" +
                    (target.HasValue ? $" / {target.Value}" : "") + " XP";
            }
            if (status.text != connectionStatus) status.text = connectionStatus;
            Display(status, !string.IsNullOrEmpty(connectionStatus));
            playButton.SetEnabled(!busy);
            training.SetEnabled(!busy);
            profile.SetEnabled(!busy);
            settings.SetEnabled(!busy);
            choices.SetEnabled(!busy);
            if (showingPlay && rating != null && (ratingLanguage != L.Current ||
                shownRating != ranked.Rating || shownProvisional != ranked.Provisional || shownMatches != ranked.MatchesPlayed))
            {
                ratingLanguage = L.Current;
                shownRating = ranked.Rating;
                shownProvisional = ranked.Provisional;
                shownMatches = ranked.MatchesPlayed;
                rating.text = L.Format("Rating {0}", ranked.Rating) +
                    (ranked.Provisional ? " · " + L.Tr("Provisional") : "");
                record.text = L.Format("Matches {0} · Wins {1} · Losses {2}", ranked.MatchesPlayed, ranked.Wins, ranked.Losses);
                Display(winTrack, ranked.MatchesPlayed > 0);
                winFill.style.width = Length.Percent(100f * ranked.Wins / Math.Max(1L, ranked.MatchesPlayed));
            }
        }

        private void Reveal(VisualElement page)
        {
            if (entering != null)
            {
                entering.style.opacity = 1;
                entering.style.translate = StyleKeyword.Null;
            }
            entering = page;
            transitionStart = Time.unscaledTime;
            AnimatePage();
        }

        private void AnimatePage()
        {
            if (entering == null) return;
            float t = Mathf.Clamp01((Time.unscaledTime - transitionStart) / .18f);
            float rest = (1 - t) * (1 - t) * (1 - t);
            entering.style.opacity = 1 - .8f * rest;
            entering.style.translate = new Translate(-14 * rest, 0);
            if (t >= 1) entering = null;
        }

        private void ShowSettings(bool visible)
        {
            Display(home, !visible);
            Display(profile, !visible);
            Display(settingsPage, visible);
            Reveal(visible ? settingsPage : home);
            PlayerBindings.SetSettingsOpen(visible);
            frame.EnableInClassList("dl-menu-with-settings", visible);
            if (visible) settingsPage.schedule.Execute(settingsPage.FocusTab);
            else { settingsPage.Dismiss(); frame.RemoveFromClassList("video-frame"); actions.Settings.Save(); settings.Focus(); }
        }

        private void ShowPlay(bool value, bool focus = true)
        {
            showingPlay = value;
            frame.EnableInClassList("dl-menu-with-play", value);
            Display(home, !value);
            Display(profile, !value);
            Display(play, value);
            Reveal(value ? play : home);
            if (focus) (value ? tabs[mode] : playButton).Focus();
        }

        private void SelectMode(int index, bool focus = false)
        {
            if (roomCode != null) rememberedCode = roomCode.value;
            if (customRoom != null) rememberedRoom = customRoom.value;
            roomCode = customRoom = null;
            rating = null;
            mode = index;
            choices.Clear();
            if (focus) Reveal(choices);
            for (int i = 0; i < tabs.Length; i++) tabs[i].EnableInClassList("dl-menu-selected", i == mode);
            switch (mode)
            {
                case 0:
                    AddNote(L.Source("Defeat the enemy King"));
                    AddButton(choices, L.Source("Find match · 3v3"), actions.PlayUnranked, true);
#if UNITY_EDITOR
                    if (actions.PlayLocal != null)
                        AddButton(choices, L.Source("Local test with bots"), actions.PlayLocal);
#endif
                    break;
                case 1:
                    ratingLanguage = -1;
                    rating = Text("", "dl-menu-note");
                    var summary = Element("dl-rank-summary");
                    rating.AddToClassList("dl-rank-value");
                    summary.Add(rating);
                    record = Text("", "dl-rank-record");
                    summary.Add(record);
                    winTrack = Element("dl-record-track");
                    winFill = Element("dl-record-fill");
                    winTrack.Add(winFill);
                    summary.Add(winTrack);
                    choices.Add(summary);
                    AddButton(choices, L.Source("Find ranked match · 3v3"), actions.PlayRanked, true);
                    AddNote(L.Source("Requires six human players"));
                    break;
                case 2:
                    AddButton(choices, L.Source("Create private match"), actions.CreatePrivate, true);
                    roomCode = AddField(L.Source("Room code"), rememberedCode, 18);
                    AddNote(L.Source("Enter the 10-character room code from the host."));
                    AddButton(choices, L.Source("Join with code"), () => actions.JoinPrivate(roomCode.value));
                    break;
                case 3:
                    customRoom = AddField(L.Source("Lobby name"), rememberedRoom, 48);
                    AddButton(choices, L.Source("Create custom lobby"), () => actions.CreateCustom(customRoom.value), true);
                    AddButton(choices, L.Source("Join custom lobby"), () => actions.JoinCustom(customRoom.value));
                    break;
            }
            if (focus) tabs[mode].Focus();
        }

        private void AddNote(string key)
        {
            var note = L.Label(key);
            note.AddToClassList("dl-menu-note");
            choices.Add(note);
        }

        private TextField AddField(string label, string value, int maxLength)
        {
            var field = new TextField { value = value, maxLength = maxLength };
            L.Watch(field, () => field.label = L.Tr(label));
            field.AddToClassList("dl-menu-field");
            choices.Add(field);
            return field;
        }

        private static VisualElement Element(string style)
        {
            var element = new VisualElement();
            element.AddToClassList(style);
            return element;
        }

        private static Label Text(string value, string style)
        {
            var label = new Label(value) { enableRichText = false };
            label.AddToClassList(style);
            return label;
        }

        private static Button AddButton(VisualElement parent, string text, Action action, bool primary = false)
        {
            var button = new Button(action) { name = text };
            L.Bind(button, text);
            button.AddToClassList("dl-menu-button");
            HudGlass.Gloss(button);
            if (primary) button.AddToClassList("dl-menu-primary");
            parent.Add(button);
            return button;
        }

        private enum MenuIcon { Play, Training, Results, Settings, Quit }

        private static Button ToolButton(VisualElement parent, string label, Action action, MenuIcon icon)
        {
            var button = AddButton(parent, label, action);
            button.AddToClassList("dl-menu-tool");
            var mark = Element("dl-menu-icon");
            mark.pickingMode = PickingMode.Ignore;
            mark.generateVisualContent += context =>
            {
                var pen = context.painter2D;
                pen.lineWidth = 1.8f;
                pen.strokeColor = icon == MenuIcon.Play ? new Color32(72, 39, 15, 255) : HudGlass.Sky;
                pen.BeginPath();
                void Line(float x, float y, float endX, float endY)
                {
                    pen.MoveTo(new Vector2(x, y));
                    pen.LineTo(new Vector2(endX, endY));
                }
                switch (icon)
                {
                    case MenuIcon.Play:
                        Line(2, 16, 16, 2); Line(2, 2, 16, 16);
                        Line(2, 10, 8, 16); Line(10, 16, 16, 10);
                        Line(2, 6, 2, 2); pen.LineTo(new Vector2(6, 2));
                        Line(12, 2, 16, 2); pen.LineTo(new Vector2(16, 6));
                        break;
                    case MenuIcon.Training:
                        pen.Arc(new Vector2(8, 10), 7, Angle.Degrees(0), Angle.Degrees(360));
                        pen.MoveTo(new Vector2(11, 10));
                        pen.Arc(new Vector2(8, 10), 3, Angle.Degrees(0), Angle.Degrees(360));
                        Line(8, 10, 17, 1); Line(14, 1, 14, 4); pen.LineTo(new Vector2(17, 4));
                        break;
                    case MenuIcon.Results:
                        Line(4, 2, 14, 2); pen.LineTo(new Vector2(12, 10));
                        pen.LineTo(new Vector2(9, 12)); pen.LineTo(new Vector2(6, 10)); pen.ClosePath();
                        Line(9, 12, 9, 16); Line(5, 16, 13, 16);
                        Line(4, 4, 1, 4); pen.LineTo(new Vector2(4, 9));
                        Line(14, 4, 17, 4); pen.LineTo(new Vector2(14, 9));
                        break;
                    case MenuIcon.Settings:
                        Line(2, 5, 16, 5); Line(6, 2, 6, 8);
                        Line(2, 13, 16, 13); Line(12, 10, 12, 16);
                        break;
                    case MenuIcon.Quit:
                        Line(8, 2, 3, 2); pen.LineTo(new Vector2(3, 16)); pen.LineTo(new Vector2(8, 16));
                        Line(7, 9, 16, 9); Line(12, 5, 16, 9); pen.LineTo(new Vector2(12, 13));
                        break;
                }
                pen.Stroke();
            };
            button.Add(mark);
            return button;
        }

        private static void SetText(Button button, string value)
        {
            if (button.text != value) button.text = value;
        }

        private static void Display(VisualElement element, bool visible) =>
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
