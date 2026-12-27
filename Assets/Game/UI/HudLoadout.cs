using HeroesOfDragonland.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    // Read-only. Activation, ownership and cooldown decisions stay with SessionSkillsPanel.
    internal sealed class HudLoadout : VisualElement
    {
        private readonly VisualElement quick = new();
        private readonly Image item = ForgeIcons.Create(45);
        private readonly Label caption = new() { name = "QuickItem" };
        private string readyText;
        private int cooldown;
        private bool hasItem, local;

        internal HudLoadout()
        {
            name = "HudLoadout";
            style.position = Position.Absolute;
            style.left = style.bottom = 22;
            style.width = Length.Percent(23);
            style.maxWidth = 316;
            style.alignItems = Align.FlexStart;
            quick.style.flexDirection = FlexDirection.Row;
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
            Add(quick);
            RefreshVisibility();
        }

        internal void SetLocal(bool visible) { local = visible; RefreshVisibility(); }

        internal void SetQuick(ItemDefinition definition, string text, bool visible)
        {
            hasItem = visible;
            ForgeIcons.Item(item, definition);
            readyText = caption.text = text;
            cooldown = 0;
            item.style.opacity = 1;
            RefreshVisibility();
        }

        internal void SetCooldown(float seconds)
        {
            int remaining = Mathf.CeilToInt(seconds);
            if (cooldown == remaining) return;
            cooldown = remaining;
            item.style.opacity = remaining > 0 ? .45f : 1;
            caption.text = remaining > 0 ? readyText + "  ·  " + remaining : readyText;
        }

        private void RefreshVisibility()
        {
            quick.style.display = hasItem ? DisplayStyle.Flex : DisplayStyle.None;
            style.display = local && hasItem ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
