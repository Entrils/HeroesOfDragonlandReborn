using HeroesOfDragonland.Player;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    internal sealed class SkillHotbar : VisualElement
    {
        private static readonly PlayerControl[] Keys =
        {
            PlayerControl.Skill1, PlayerControl.Skill2, PlayerControl.Skill3,
            PlayerControl.Skill4, PlayerControl.Skill5
        };

        // Keep a slot for each active node, including skills not yet learned.
        internal static int NodeAt(SessionSkills skills, int slot)
        {
            for (int i = 0; i < skills.NodeCount; i++)
            {
                var node = skills.GetDefinition(i);
                if (node != null && node.Kind == SkillKind.Active && slot-- == 0) return i;
            }
            return -1;
        }

        internal static string KeyHint(SessionSkills skills, int index)
        {
            for (int slot = 0; slot < Keys.Length; slot++)
                if (NodeAt(skills, slot) == index) return PlayerBindings.Hint(Keys[slot]);
            return "";
        }

        internal static int PressedNode(SessionSkills skills)
        {
            for (int slot = 0; slot < Keys.Length; slot++)
                if (PlayerBindings.Pressed(Keys[slot])) return NodeAt(skills, slot);
            return -1;
        }

        private readonly Slot[] slots = new Slot[Keys.Length];
        private readonly Slot weapon = new(), shield = new();
        private bool hasSkills, local;
        internal bool Visible => hasSkills && local;

        internal SkillHotbar()
        {
            name = "SkillHotbar";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = Length.Percent(50);
            style.translate = new Translate(Length.Percent(-50), 0);
            style.bottom = 16;
            style.flexDirection = FlexDirection.Row;
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = new Slot();
                Add(slots[i]);
            }
            weapon.style.marginLeft = 14;
            Add(weapon);
            Add(shield);
            SetLocal(false);
        }

        internal void SetLocal(bool value)
        {
            local = value;
            style.display = Visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        internal void Refresh(SessionSkills skills)
        {
            hasSkills = false;
            for (int i = 0; i < slots.Length; i++)
            {
                int index = skills != null ? NodeAt(skills, i) : -1;
                slots[i].style.display = index >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (index < 0) continue;
                hasSkills = true;
                slots[i].Refresh(skills, index, Keys[i]);
            }
            var arts = skills != null ? skills.GetComponent<WeaponArts>() : null;
            hasSkills |= weapon.RefreshArt(arts, false);
            hasSkills |= shield.RefreshArt(arts, true);
            SetLocal(local);
        }

        private sealed class Slot : VisualElement
        {
            private readonly Image icon = ForgeIcons.Create(52);
            private readonly Label key = new(), countdown = new();
            private readonly VisualElement shade = new();
            private SkillDefinition current;

            internal bool RefreshArt(WeaponArts arts, bool offhand)
            {
                var rules = arts != null ? arts.Equipped(offhand) : default;
                bool visible = rules.Art != WeaponArt.None;
                style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!visible) return false;
                icon.image = ForgeIcons.ArtSheet;
                icon.uv = ForgeIcons.ArtRect(rules.Art);
                var action = offhand ? PlayerControl.ShieldArt : PlayerControl.WeaponArt;
                RefreshState(action, arts.Affordable(rules), arts.Remaining(offhand), rules.Cooldown);
                return true;
            }

            internal Slot()
            {
                style.marginLeft = style.marginRight = 3;
                style.alignItems = Align.Center;
                var frame = new VisualElement();
                frame.style.paddingLeft = frame.style.paddingRight = 6;
                frame.style.paddingTop = frame.style.paddingBottom = 6;
                HudGlass.Panel(frame);
                Add(frame);
                HudGlass.Round(icon, 8);
                frame.Add(icon);
                shade.style.position = Position.Absolute;
                shade.style.left = shade.style.right = shade.style.bottom = 6;
                shade.style.backgroundColor = new Color(0, 0, 0, .74f);
                frame.Add(shade);
                countdown.StretchToParentSize();
                countdown.style.fontSize = 21;
                countdown.style.unityFontStyleAndWeight = FontStyle.Bold;
                countdown.style.unityTextAlign = TextAnchor.MiddleCenter;
                countdown.style.color = Color.white;
                frame.Add(countdown);
                key.style.marginTop = -3;
                key.style.minWidth = 31;
                key.style.maxWidth = 66;
                key.style.height = 21;
                key.style.fontSize = 14;
                key.style.unityTextAlign = TextAnchor.MiddleCenter;
                key.style.backgroundColor = (Color)new Color32(6, 21, 37, 214);
                HudGlass.Round(key, 5);
                key.style.unityFontStyleAndWeight = FontStyle.Bold;
                key.style.borderBottomWidth = 1;
                Add(key);
            }

            internal void Refresh(SessionSkills skills, int index, PlayerControl action)
            {
                var node = skills.GetDefinition(index);
                if (node != current)
                {
                    current = node;
                    ForgeIcons.Skill(icon, node);
                }
                bool learned = skills.IsLearned(index);
                float left = learned ? skills.CooldownRemaining(index) : 0;
                RefreshState(action, learned, left, skills.Cooldown(node));
            }

            private void RefreshState(PlayerControl action, bool learned, float left, float duration)
            {
                var hint = PlayerBindings.Hint(action);
                key.text = hint == L.Tr("Unassigned") ? "—" : hint;
                key.style.fontSize = key.text.Length > 6 ? 10 : 14;
                key.style.color = key.style.borderBottomColor = learned ? (left > 0 ? HudGlass.Gold : HudGlass.Mint) : (Color)new Color32(172, 190, 208, 255);
                icon.style.opacity = learned ? 1f : .27f;
                shade.style.display = left > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (left > 0) shade.style.height = 52 * Mathf.Clamp01(left / Mathf.Max(.01f, duration));
                countdown.text = left > 0 ? Mathf.CeilToInt(left).ToString() : "";
            }
        }
    }
}
