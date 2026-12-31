using HeroesOfDragonland.UI;
using System;
using System.Collections.Generic;
using HeroesOfDragonland.Profiles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace HeroesOfDragonland.Player
{
    internal enum PlayerControl
    {
        Forward,
        Back,
        Left,
        Right,
        Jump,
        Dodge,
        Light,
        Heavy,
        Block,
        Parry,
        Lock,
        TargetLeft,
        TargetRight,
        Interact,
        Inventory,
        Skills,
        PreviousSlot,
        NextSlot,
        AssignSlot,
        UseSlot,
        Health,
        Stamina,
        Mana,
        Defense,
        Damage,
        Ping,
        Danger,
        Retreat,
        PreviousAlly,
        NextAlly,
        Menu,
        Resume,
        Hud,
        Skill1,
        Skill2,
        Skill3,
        Skill4,
        Skill5,
        WeaponArt,
        ShieldArt,
        Scoreboard,
        Shop,
#if UNITY_EDITOR || DEBUG
        Feedback
#endif
    }

    [Serializable]
    public sealed class ControlBindingPreference
    {
        public string Action;
        public int Slot;
        public string Button;
    }

    internal static class PlayerBindings
    {
        internal readonly struct Definition
        {
            internal readonly PlayerControl Action;
            internal readonly string Id, Group, Title, Primary, Secondary;

            internal Definition(PlayerControl action, string group, string title, string primary, string secondary)
            {
                Action = action;
                Id = action.ToString();
                Group = group;
                Title = title;
                Primary = primary;
                Secondary = secondary;
            }
        }
        internal static readonly Definition[] Definitions =
        {
            new(PlayerControl.Forward, L.Source("Movement"), L.Source("Move forward"), "W", "UpArrow"),
            new(PlayerControl.Back, L.Source("Movement"), L.Source("Move backward"), "S", "DownArrow"),
            new(PlayerControl.Left, L.Source("Movement"), L.Source("Move left"), "A", "LeftArrow"),
            new(PlayerControl.Right, L.Source("Movement"), L.Source("Move right"), "D", "RightArrow"),
            new(PlayerControl.Jump, L.Source("Movement"), L.Source("Jump"), "Space", ""),
            new(PlayerControl.Dodge, L.Source("Movement"), L.Source("Dodge"), "LeftShift", ""),
            new(PlayerControl.Light, L.Source("Combat"), L.Source("Light attack / fire bow"), "Mouse1", ""),
            new(PlayerControl.Heavy, L.Source("Combat"), L.Source("Heavy attack"), "R", ""),
            new(PlayerControl.Block, L.Source("Combat"), L.Source("Block / aim bow"), "Mouse2", ""),
            new(PlayerControl.Parry, L.Source("Combat"), L.Source("Parry"), "C", ""),
            new(PlayerControl.Lock, L.Source("Combat"), L.Source("Toggle target lock"), "Mouse3", ""),
            new(PlayerControl.TargetLeft, L.Source("Combat"), L.Source("Previous target"), "Q", ""),
            new(PlayerControl.TargetRight, L.Source("Combat"), L.Source("Next target"), "E", ""),
            new(PlayerControl.Interact, L.Source("Combat"), L.Source("Interact / open chest"), "F", ""),
            new(PlayerControl.Inventory, L.Source("Inventory & items"), L.Source("Inventory"), "I", ""),
            new(PlayerControl.Skills, L.Source("Inventory & items"), L.Source("Skills"), "K", ""),
            new(PlayerControl.PreviousSlot, L.Source("Inventory & items"), L.Source("Previous quick slot"), "LeftBracket", ""),
            new(PlayerControl.NextSlot, L.Source("Inventory & items"), L.Source("Next quick slot"), "RightBracket", ""),
            new(PlayerControl.AssignSlot, L.Source("Inventory & items"), L.Source("Assign to quick slot"), "F6", ""),
            new(PlayerControl.UseSlot, L.Source("Inventory & items"), L.Source("Use selected item"), "G", ""),
            new(PlayerControl.Health, L.Source("Inventory & items"), L.Source("Health potion"), "F1", ""),
            new(PlayerControl.Stamina, L.Source("Inventory & items"), L.Source("Stamina potion"), "F2", ""),
            new(PlayerControl.Mana, L.Source("Inventory & items"), L.Source("Mana potion"), "F3", ""),
            new(PlayerControl.Defense, L.Source("Inventory & items"), L.Source("Defense potion"), "F4", ""),
            new(PlayerControl.Damage, L.Source("Inventory & items"), L.Source("Damage potion"), "F5", ""),
            new(PlayerControl.Ping, L.Source("Team & spectator"), L.Source("Ping location"), "T", ""),
            new(PlayerControl.Danger, L.Source("Team & spectator"), L.Source("Ping danger"), "Y", ""),
            new(PlayerControl.Retreat, L.Source("Team & spectator"), L.Source("Ping retreat"), "U", ""),
            new(PlayerControl.PreviousAlly, L.Source("Team & spectator"), L.Source("Spectate previous ally"), "PageUp", ""),
            new(PlayerControl.NextAlly, L.Source("Team & spectator"), L.Source("Spectate next ally"), "PageDown", ""),
            new(PlayerControl.Menu, L.Source("Interface"), L.Source("Open pause menu"), "Escape", ""),
            new(PlayerControl.Resume, L.Source("Interface"), L.Source("Resume match"), "Enter", ""),
            new(PlayerControl.Hud, L.Source("Interface"), L.Source("Show HUD details"), "H", ""),
            new(PlayerControl.Skill1, L.Source("Skills"), L.Source("Quick skill 1"), "Digit1", ""),
            new(PlayerControl.Skill2, L.Source("Skills"), L.Source("Quick skill 2"), "Digit2", ""),
            new(PlayerControl.Skill3, L.Source("Skills"), L.Source("Quick skill 3"), "Digit3", ""),
            new(PlayerControl.Skill4, L.Source("Skills"), L.Source("Quick skill 4"), "Digit4", ""),
            new(PlayerControl.Skill5, L.Source("Skills"), L.Source("Quick skill 5"), "Digit5", ""),
            new(PlayerControl.WeaponArt, L.Source("Skills"), L.Source("Weapon art"), "Digit6", ""),
            new(PlayerControl.ShieldArt, L.Source("Skills"), L.Source("Shield art"), "Digit7", ""),
            new(PlayerControl.Scoreboard, L.Source("Interface"), L.Source("Hold for match statistics"), "Tab", ""),
            new(PlayerControl.Shop, L.Source("Inventory & items"), L.Source("Base shop"), "B", ""),
#if UNITY_EDITOR || DEBUG
            new(PlayerControl.Feedback, L.Source("Interface"), L.Source("Development feedback"), "F8", ""),
#endif
        };

        // Earlier versions allowed Space to be shared by attack and jump.
        internal static void MigrateBindings(List<ControlBindingPreference> saved)
        {
            if (saved == null) return;
            saved.RemoveAll(item => item == null || item.Action == "Audio");
            string KeyFor(PlayerControl action, int slot, string fallback) =>
                saved.Find(item => item.Action == action.ToString() && item.Slot == slot
                    && (item.Button == "" || IsValid(item.Button)))?.Button ?? fallback;
            if (KeyFor(PlayerControl.Jump, 0, "Space") != "Space" && KeyFor(PlayerControl.Jump, 1, "") != "Space") return;
            saved.RemoveAll(item => item.Action == nameof(PlayerControl.Light) && item.Button == "Space");
            // Clearing Mouse1 used to leave the implicit Space secondary as the only attack.
            if (KeyFor(PlayerControl.Light, 0, "Mouse1") == "" && KeyFor(PlayerControl.Light, 1, "") == ""
                && !saved.Exists(item => item.Button == "Mouse1"))
                saved.RemoveAll(item => item.Action == nameof(PlayerControl.Light) && item.Slot == 0);
        }

        private static List<ControlBindingPreference> Preferences => LocalPlayerProfile.Current.Data.Settings.ControlBindings ??= new();
        private static bool settingsOpen;
        private static int releasedFrame = -1;
        internal static bool Suppressed => settingsOpen || releasedFrame == Time.frameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() { settingsOpen = false; releasedFrame = -1; }

        internal static void SetSettingsOpen(bool open)
        {
            if (settingsOpen && !open) releasedFrame = Time.frameCount;
            settingsOpen = open;
        }

        internal static string Binding(PlayerControl action, int slot)
        {
            var definition = Definitions[(int)action];
            foreach (var item in Preferences)
                if (item != null && item.Slot == slot && item.Action == definition.Id
                    && (item.Button == "" || IsValid(item.Button))) return item.Button;
            // Saved controls take priority over newly introduced default bindings.
            if (slot == 0 && (int)action >= (int)PlayerControl.Skill1 && (int)action <= (int)PlayerControl.Shop)
                foreach (var saved in Preferences)
                    if (saved != null && saved.Button == definition.Primary && saved.Slot is 0 or 1
                        && Enum.TryParse<PlayerControl>(saved.Action, out var owner)
                        && Enum.IsDefined(typeof(PlayerControl), owner) && owner.ToString() == saved.Action)
                        return "";
            return slot == 0 ? definition.Primary : definition.Secondary;
        }

        // Keep only canonical tokens. Resolve the device at use time so hot-plugging still works.
        private static readonly Dictionary<string, Key> Keys = BuildKeyMap();

        private static Dictionary<string, Key> BuildKeyMap()
        {
            var keys = new Dictionary<string, Key>(StringComparer.Ordinal);
            foreach (Key key in Enum.GetValues(typeof(Key)))
                if (key != Key.None) keys[key.ToString()] = key;
            return keys;
        }

        private static bool IsValid(string token) => token is "Mouse1" or "Mouse2" or "Mouse3" or "Mouse4" or "Mouse5"
            || (token != null && Keys.ContainsKey(token));

        internal static bool Assign(PlayerControl action, int slot, string token, out string message)
        {
            message = "";
            if (slot is < 0 or > 1 || (token != "" && (!IsValid(token) || token == nameof(Key.Escape)))) return false;
            if (token == "" && Binding(action, 1 - slot) == "")
            {
                message = L.Tr("Keep at least one key for this action.");
                return false;
            }
            if (token != "")
            foreach (var definition in Definitions)
            for (int other = 0; other < 2; other++)
            {
                if (definition.Action == action && other == slot) continue;
                if (Binding(definition.Action, other) != token) continue;
                message = L.Format("Already assigned to {0}. Change that binding first.", L.Tr(definition.Title));
                return false;
            }
            Preferences.RemoveAll(item => item == null || (item.Action == action.ToString() && item.Slot == slot));
            Preferences.Add(new ControlBindingPreference { Action = action.ToString(), Slot = slot, Button = token });
            LocalPlayerProfile.Current.Save();
            return true;
        }

        internal static void ResetDefaults()
        {
            Preferences.Clear();
            LocalPlayerProfile.Current.Save();
        }

        internal static ButtonControl Control(string token)
        {
            if (string.IsNullOrEmpty(token)) return null;
            var mouse = Mouse.current;
            return token switch
            {
                "Mouse1" => mouse?.leftButton, "Mouse2" => mouse?.rightButton,
                "Mouse3" => mouse?.middleButton, "Mouse4" => mouse?.backButton,
                "Mouse5" => mouse?.forwardButton,
                _ => Keys.TryGetValue(token, out var key) ? Keyboard.current?[key] : null
            };
        }

        internal static string Label(string token) => token switch
        {
            "Mouse1" => "LMB", "Mouse2" => "RMB", "Mouse3" => "MMB",
            "Mouse4" => "Mouse 4", "Mouse5" => "Mouse 5", "" => L.Tr("Unassigned"),
            "Digit1" => "1", "Digit2" => "2", "Digit3" => "3", "Digit4" => "4", "Digit5" => "5",
            "Escape" => "Esc", "Tab" => "Tab", "LeftShift" => "L Shift", "RightShift" => "R Shift",
            _ => Control(token)?.displayName ?? token
        };

        internal static string Hint(PlayerControl action) => Label(Binding(action, 0) is { Length: > 0 } key ? key : Binding(action, 1));

        internal static bool Pressed(PlayerControl action) => !Suppressed &&
            (Control(Binding(action, 0))?.wasPressedThisFrame == true || Control(Binding(action, 1))?.wasPressedThisFrame == true);

        internal static bool Held(PlayerControl action) => !Suppressed &&
            (Control(Binding(action, 0))?.isPressed == true || Control(Binding(action, 1))?.isPressed == true);

        internal static bool AnyHeld()
        {
            foreach (var definition in Definitions)
            {
                if (definition.Action == PlayerControl.Scoreboard) continue;
                if (Control(Binding(definition.Action, 0))?.isPressed == true || Control(Binding(definition.Action, 1))?.isPressed == true) return true;
            }
            return Mouse.current?.leftButton.isPressed == true;
        }

        internal static Vector2 Movement => new((Held(PlayerControl.Right) ? 1 : 0) - (Held(PlayerControl.Left) ? 1 : 0),
            (Held(PlayerControl.Forward) ? 1 : 0) - (Held(PlayerControl.Back) ? 1 : 0));
    }
}
