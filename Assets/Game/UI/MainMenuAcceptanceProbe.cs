using HeroesOfDragonland.Player;
#if UNITY_EDITOR || DEBUG
using System;
using System.Linq;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Presentation;
using HeroesOfDragonland.World;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HeroesOfDragonland.UI
{
    internal static class MainMenuAcceptanceProbe
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Run()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-hodrVerifyLanguage") >= 0)
            {
                bool valid = L.Codes[L.Current] == "ko" && L.Tr("Settings") == "설정" && HeroesOfDragonland.Profiles.LocalPlayerProfile.Current.Data.Settings.VoiceLanguage == "ru";
                if (valid) Debug.Log("[LanguageCheck] PASS Korean interface and Russian voice preference after restart.");
                Application.Quit(valid ? 0 : 1);
                return;
            }
            if (Array.IndexOf(args, "-hodrLanguageCheck") >= 0)
            {
                CheckLanguages();
                return;
            }
            if (Array.IndexOf(args, "-hodrMenuCheck") < 0) return;
            int index = Array.IndexOf(args, "-hodrMenuScreenshots");
            Check(index >= 0 && index + 1 < args.Length ? args[index + 1] : null);
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Dragonland/UI/Capture menu review")]
        private static void Review() => Check("Builds/MenuVisualReview");

        [UnityEditor.MenuItem("Dragonland/UI/Capture menu review", true)]
        private static bool CanReview() => Application.isPlaying && MenuSessionRoute.AtMenu;
#endif

        private static async void CheckLanguages()
        {
            try
            {
                await Until(() => Home()?.Q<Button>("Settings") != null);
                var root = Home();
                Submit(root.Q<Button>("Settings"));
                var settings = root.Q("SettingsPage");
                Submit(settings.Q<Button>("Language"));
                string[] expected = { "Settings", "Настройки", "Einstellungen", "Paramètres", "设置", "Impostazioni", "설정" };
                var display = settings.Q<LanguageDropdown>("InterfaceLanguage");
                var voice = settings.Q<LanguageDropdown>("VoiceLanguage");
                voice.Choose(1);
                voice.Choose(2);
                for (int i = 0; i < expected.Length; i++)
                {
                    display.Choose(i);
                    if (L.Current != i || root.Q<Button>("Settings").text != expected[i] ||
                        display.Q<Label>(className: "dl-language-value").text != L.Names[i])
                        throw new Exception("Language selection did not update the current menus: " + L.Codes[i]);
                    if ((i == 4 || i == 6) && display.Q<Label>(className: "dl-language-value").style.unityFontDefinition.value.fontAsset == null)
                        throw new Exception("Missing CJK font for " + L.Codes[i]);
                    await Awaitable.NextFrameAsync();
                }
                if (voice.Q<Label>(className: "dl-language-value").text != L.Names[1])
                    throw new Exception("Interface language affected the voice preference.");
                if (L.Tr("An untranslated string") != "An untranslated string")
                    throw new Exception("Missing English fallback");
                Debug.Log("[LanguageCheck] PASS all seven languages, live menu refresh and CJK fonts.");
                Application.Quit(0);
            }
            catch (Exception error)
            {
                Debug.LogError("[LanguageCheck] FAIL " + error);
                Application.Quit(1);
            }
        }

        private static async void Check(string screenshots)
        {
            try
            {
                await Until(() => MenuSessionRoute.AtMenu && Home()?.Query<Button>().ToList().Count > 0);
                if (Object.FindAnyObjectByType<MultiplayerBootstrap>() != null) throw new Exception("Battlefield loaded on startup");
                var root = Home();
                if (!Application.isBatchMode) await CheckAppearancePreview();
                Submit(root, "Settings");
                var settings = root.Q("SettingsPage");
                await Until(() => settings.resolvedStyle.display == DisplayStyle.Flex);
                Submit(settings, "Display");
                if (!settings.Query<Toggle>().ToList().Any(toggle => toggle.label == "VSync"))
                    throw new Exception("Display controls missing");
                Submit(settings, "Controls");
                var caps = settings.Query<Button>(className: "dl-keycap").ToList();
                if (caps.Count != PlayerBindings.Definitions.Length * 2) throw new Exception("Missing input slots");
                await Capture(screenshots, "Settings");
                if (!Application.isEditor)
                {
                    var cap = caps.First(button => button.tooltip == "Skills (primary)");
                    Submit(cap);
                    if (!cap.ClassListContains("dl-keycap-listening")) throw new Exception("Key capture did not start");
                    if (!PlayerBindings.Assign(PlayerControl.Skills, 0, "F7", out var error))
                        throw new Exception(error);
                    ((SettingsPage)settings).Cancel();
                    if (cap.text != PlayerBindings.Label("F7")) throw new Exception("Keycap did not show the chosen binding");
                    if (PlayerBindings.Assign(PlayerControl.Inventory, 0, "F7", out _))
                        throw new Exception("Duplicate shortcut accepted");
                    if (PlayerBindings.Assign(PlayerControl.Skills, 0, "", out _))
                        throw new Exception("Removed last shortcut");
                }
                Submit(settings, "Back");
                Submit(root, "Play");
                Submit(root, "Private");
                Submit(root, "Join with code");
                await Until(() => root.Q<Label>(className: "dl-menu-status").text.Contains("room code"));
                Submit(root, "Create private match");
                await Until(() => MenuSessionRoute.OwnsBattlefield || !MenuSessionRoute.AtMenu);
                await Until(() => Object.FindAnyObjectByType<MultiplayerBootstrap>() is { Running: true, Busy: false }
                    || (MenuSessionRoute.AtMenu && !MenuSessionRoute.Loading && Home()?.Q<Button>() != null));
                if (MenuSessionRoute.AtMenu)
                {
                    if (string.IsNullOrWhiteSpace(MenuSessionRoute.Notice)) throw new Exception("Missing connection failure notice");
                    Debug.Log("[MenuCheck] Private host unavailable. Verified return to menu. Testing match isolation with local Fusion.");
                    MenuSessionRoute.Enter(owner => owner.StartSession(Fusion.GameMode.Single, "menu-check"));
                    await Until(() => Object.FindAnyObjectByType<MultiplayerBootstrap>() is { Running: true, Busy: false });
                }
                if (!Application.isEditor && PlayerBindings.Binding(PlayerControl.Skills, 0) != "F7")
                    throw new Exception("Binding did not survive the scene transition");
                var session = Object.FindAnyObjectByType<MultiplayerBootstrap>();
                var fortress = session.GetComponent<NetworkFortressSpawner>();
                await Until(() => fortress.Match != null && fortress.Match.Object != null && fortress.Match.Object.IsValid);
                var match = fortress.Match;
                session.GetComponent<DeveloperBotService>().SetBotCount(5);
                await Until(() => match.TeamACount + match.TeamBCount == 6);
                match.RPC_SetReady(true);
                await Until(() => match.CanStartLobby);
                await Capture(screenshots, "Lobby");
                match.TryStartLobby();
                await Until(() => match.CanPlay);
                var hud = Object.FindAnyObjectByType<GameplayHudView>();
                await Until(() => hud != null && hud.HasLocalPlayer);
                var playerPlate = hud.GetComponent<UIDocument>().rootVisualElement.Q("Player");
                if (playerPlate?.Q<Image>()?.image == null || Resources.Load<Texture2D>("Dragonland/ForgeBanner") == null
                    || Resources.Load<Texture2D>("Dragonland/ForgeItems") == null)
                    throw new Exception("In-game HUD, item or match artwork is missing.");
                await Capture(screenshots, "BattlefieldHUD");
                var lobbyPanel = session.GetComponent<MultiplayerLobbyPanel>();
                lobbyPanel.SetSettingsOpen(true);
                var matchSettings = Object.FindObjectsByType<UIDocument>().Select(item => item.rootVisualElement.Q<SettingsPage>()).First(item => item != null);
                Submit(matchSettings, "Controls");
                if (!PlayerBindings.Suppressed) throw new Exception("Settings did not suspend gameplay input");
                if (!Application.isEditor && matchSettings.Query<Button>(className: "dl-keycap").ToList()
                    .First(button => button.tooltip == "Skills (primary)").text != PlayerBindings.Label("F7"))
                    throw new Exception("Pause settings did not load the updated binding");
                Submit(matchSettings, "Back");
                var skills = Object.FindAnyObjectByType<SessionSkillsPanel>().GetComponent<UIDocument>().rootVisualElement;
                Submit(skills.Q<Button>("SkillsShortcut"));
                await Until(() => skills.Q("SessionSkillsWindow").resolvedStyle.display == DisplayStyle.Flex);
                var options = skills.Query<SkillMedallion>().ToList()
                    .Where(node => node.style.display.value == DisplayStyle.Flex).ToList();
                if (options.Count == 0 || options.Any(node => node.Q<Image>()?.image == null))
                    throw new Exception("Skill branch is empty or missing artwork.");
                var inspected = options.Last();
                Submit(inspected);
                await Until(() => inspected.ClassListContains("forge-picked"));
                if (skills.Query<VisualElement>(className: "dl-skill-card").ToList()
                    .Count(card => card.style.display.value == DisplayStyle.Flex) != 1)
                    throw new Exception("Skill selection must show exactly one detail panel.");
                await Capture(screenshots, "Skills");
                Submit(skills.Q("SessionSkillsWindow"), "Close");
                var bag = Object.FindAnyObjectByType<InventoryEquipmentView>().GetComponent<UIDocument>().rootVisualElement;
                Submit(bag.Q<Button>("InventoryShortcut"));
                await Until(() => bag.Q("InventoryEquipmentWindow").resolvedStyle.display == DisplayStyle.Flex);
                await Capture(screenshots, "Inventory");
                Submit(bag.Q("InventoryEquipmentWindow"), "Close");
                TutorialProgress.Open();
                await Awaitable.NextFrameAsync();
                if (MenuSessionRoute.Loading || !session.Running || !match.CanPlay || Home() != null
                    || Object.FindAnyObjectByType<TutorialFlow>() != null)
                    throw new Exception("Training or title menu interrupted the match");
                await CheckSpectatorReturn(session);
                await session.Disconnect();
                await Until(() => MenuSessionRoute.AtMenu && Home()?.Q<Button>() != null);
                if (Object.FindAnyObjectByType<MultiplayerBootstrap>() != null) throw new Exception("Session survived return to menu");
                if (!Application.isEditor) PlayerBindings.ResetDefaults();
                Debug.Log("[MenuCheck] PASS settings, lobby request, match isolation and return home.");
                if (!Application.isEditor) Application.Quit(0);
            }
            catch (Exception error)
            {
                Debug.LogError("[MenuCheck] FAIL " + error);
                if (!Application.isEditor) Application.Quit(1);
            }
        }

        private static async Awaitable CheckSpectatorReturn(MultiplayerBootstrap session)
        {
            var actor = session.Runner.GetPlayerObject(session.Runner.LocalPlayer);
            var respawn = actor.GetComponent<NetworkPlayerRespawn>();
            var spectator = Object.FindAnyObjectByType<BattlefieldSpectator>();
            var camera = spectator.GetComponent<Camera>();
            await Until(() => !respawn.IsSpawnProtected);
            actor.GetComponent<HeroesOfDragonland.Stats.CharacterStats>().ApplyDamage(float.MaxValue);
            await Until(() => spectator.Active && spectator.Viewed != null && !camera.enabled);
            await Until(() => !respawn.WaitingForRespawn && !spectator.Active && camera.enabled);
            Debug.Log("[MenuCheck] PASS allied spectator view and gameplay camera after respawn.");
        }

        private static async Awaitable CheckAppearancePreview()
        {
            var player = Object.FindAnyObjectByType<MainMenuController>().PreviewPlayer;
            var prefab = player != null ? player.GetComponentInChildren<CharacterAppearanceVisual>(true) : null;
            if (prefab == null) throw new Exception("Main menu is missing its appearance prefab.");
            using var preview = new AppearancePreview(prefab);
            var target = preview.Texture;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                foreach (var slot in CharacterAppearance.Slots)
                {
                    if (slot is AppearanceSlot.Voice or AppearanceSlot.Emblem) continue;
                    bool face = slot != AppearanceSlot.Body;
                    preview.Update(default, face);
                    await Awaitable.NextFrameAsync();
                    await Awaitable.EndOfFrameAsync();
                    var baseline = ReadPixels();
                    if (baseline.All(pixel => pixel.Equals(baseline[0])))
                        throw new Exception($"The {slot} preview is blank. Run the graphics check in a visible player window.");
                    for (int option = 1; option < CharacterAppearance.Count(slot); option++)
                    {
                        preview.Update(default(CharacterAppearance).With(slot, option), face);
                        await Awaitable.NextFrameAsync();
                        await Awaitable.EndOfFrameAsync();
                        if (baseline.SequenceEqual(ReadPixels()))
                            throw new Exception($"No visible preview change for {slot} option {option}.");
                    }
                }
                Debug.Log("[MenuCheck] PASS rendered changes for all visual appearance options.");
            }
            finally { Object.Destroy(image); }

            Color32[] ReadPixels()
            {
                var previous = RenderTexture.active;
                try
                {
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
                    return image.GetPixels32();
                }
                finally { RenderTexture.active = previous; }
            }
        }

        private static async Awaitable Capture(string directory, string page)
        {
            if (string.IsNullOrEmpty(directory) || Application.isBatchMode) return;
            var folder = System.IO.Directory.CreateDirectory(directory);
            await Awaitable.NextFrameAsync();
            await Awaitable.EndOfFrameAsync();
            var frame = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder.FullName, page + ".png"), frame.EncodeToPNG());
            }
            finally { Object.Destroy(frame); }
        }

        private static VisualElement Home() => Object.FindAnyObjectByType<MainMenuController>()?.GetComponent<UIDocument>().rootVisualElement;

        private static void Submit(VisualElement page, string label) => Submit(page.Query<Button>().ToList().First(item => item.text == label));

        private static void Submit(Button button)
        {
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        private static async Awaitable Until(Func<bool> ready)
        {
            float timeout = Time.realtimeSinceStartup + 60;
            while (!ready())
            {
                if (Time.realtimeSinceStartup >= timeout) throw new TimeoutException("Timed out waiting for menu or session transition");
                await Awaitable.NextFrameAsync();
            }
        }
    }
}
#endif
