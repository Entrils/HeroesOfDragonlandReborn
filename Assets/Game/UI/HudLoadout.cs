using HeroesOfDragonland.Items;
using HeroesOfDragonland.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    // Read-only. Activation, ownership and cooldown decisions stay with SessionSkillsPanel.
    internal sealed class HudLoadout : VisualElement
    {
        private readonly VisualElement row = new(), quick = new();
        private readonly Image item = ForgeIcons.Create(45);
        private readonly Label caption = new() { name = "QuickItem" };
        private readonly Image[] icons = new Image[SessionSkills.Capacity];
        private readonly Label[] timers = new Label[SessionSkills.Capacity];
        private int shown;
        private bool hasItem, local;

        internal HudLoadout()
        {
            name = "HudLoadout";
            style.position = Position.Absolute;
            style.left = style.bottom = 22;
            style.width = Length.Percent(23);
            style.maxWidth = 316;
            style.alignItems = Align.FlexStart;
            row.style.flexDirection = quick.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.flexShrink = 0;
            quick.style.alignItems = Align.Center;
            quick.style.maxWidth = Length.Percent(100);
            quick.style.paddingLeft = quick.style.paddingRight = 8;
            quick.style.paddingTop = quick.style.paddingBottom = 6;
            HudMetalwork.Plate(quick);
            caption.style.whiteSpace = WhiteSpace.Normal;
            caption.style.marginLeft = 7;
            caption.style.color = HudMetalwork.Brass;
            quick.Add(item);
            quick.Add(caption);
            Add(row);
            Add(quick);
            RefreshVisibility();
        }

        internal void SetLocal(bool visible) { local = visible; RefreshVisibility(); }

        internal void SetQuick(ItemDefinition definition, string text, bool visible)
        {
            hasItem = visible;
            ForgeIcons.Item(item, definition);
            caption.text = text;
            RefreshVisibility();
        }

        private void RefreshVisibility()
        {
            quick.style.display = hasItem ? DisplayStyle.Flex : DisplayStyle.None;
            style.display = local && (shown > 0 || hasItem) ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void CreateSkill(int index)
        {
            var tile = new VisualElement { pickingMode = PickingMode.Ignore };
            tile.style.marginRight = tile.style.marginBottom = 4;
            tile.style.paddingLeft = tile.style.paddingRight = 5;
            tile.style.paddingTop = tile.style.paddingBottom = 5;
            HudMetalwork.Plate(tile);
            icons[index] = ForgeIcons.Create(32);
            tile.Add(icons[index]);
            var timer = timers[index] = new Label { pickingMode = PickingMode.Ignore };
            timer.StretchToParentSize();
            timer.style.backgroundColor = new Color(0, 0, 0, .64f);
            timer.style.unityTextAlign = TextAnchor.MiddleCenter;
            timer.style.color = Color.white;
            tile.Add(timer);
            row.Add(tile);
        }

        internal void SetSkills(SessionSkills skills)
        {
            int count = 0;
            if (skills != null)
            {
                for (int i = 0; i < skills.NodeCount && count < icons.Length; i++)
                {
                    var node = skills.GetDefinition(i);
                    if (node == null || node.Kind != SkillKind.Active || !skills.IsLearned(i)) continue;
                    if (icons[count] == null) CreateSkill(count);
                    icons[count].parent.style.display = DisplayStyle.Flex;
                    ForgeIcons.Skill(icons[count], node);
                    float remaining = skills.CooldownRemaining(i);
                    timers[count].style.display = remaining > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                    if (remaining > 0) timers[count].text = Mathf.CeilToInt(remaining).ToString();
                    count++;
                }
            }
            for (int i = count; i < shown; i++) icons[i].parent.style.display = DisplayStyle.None;
            shown = count;
            RefreshVisibility();
        }
    }
}
