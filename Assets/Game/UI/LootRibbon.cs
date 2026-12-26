using System.Collections.Generic;
using HeroesOfDragonland.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    internal sealed class LootRibbon : VisualElement
    {
        private readonly Image icon = ForgeIcons.Create(58);
        private readonly Label title = new(), legend = new();
        private readonly Queue<ItemDefinition> pending = new();
        private float start, duration;

        internal LootRibbon()
        {
            name = "RareLoot";
            style.position = Position.Absolute;
            style.top = Length.Percent(39);
            style.right = Length.Percent(3);
            style.width = 352;
            style.maxWidth = Length.Percent(39);
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            HudMetalwork.Plate(this);
            style.paddingLeft = style.paddingRight = 12;
            style.paddingTop = style.paddingBottom = 9;
            style.borderLeftWidth = 3;
            Add(icon);
            var words = new VisualElement();
            words.style.flexShrink = 1;
            words.style.marginLeft = 12;
            legend.style.fontSize = 12;
            legend.style.letterSpacing = 1.4f;
            title.style.whiteSpace = WhiteSpace.Normal;
            title.style.fontSize = 17;
            title.style.color = new Color(.97f,.92f,.8f);
            words.Add(legend);
            words.Add(title);
            Add(words);
            ResetQueue();
        }

        internal void Push(ItemDefinition item)
        {
            if (item && item.Rarity >= ItemRarity.Rare) pending.Enqueue(item);
        }

        internal void ResetQueue()
        {
            pending.Clear();
            duration = 0;
            style.display = DisplayStyle.None;
        }

        internal void Tick()
        {
            if (duration == 0 && pending.Count == 0) return;
            float elapsed = Time.unscaledTime - start;
            if (duration == 0 || elapsed >= duration)
            {
                if (pending.Count == 0) { ResetQueue(); return; }
                var item = pending.Dequeue();
                if (!item) { ResetQueue(); return; }
                ForgeIcons.Item(icon, item);
                legend.text = L.Tr(item.Rarity.ToString()).ToUpperInvariant() + "   ·   " + L.Tr("Acquired");
                legend.style.color = style.borderLeftColor = InventoryEquipmentView.RarityColor(item.Rarity);
                title.text = RelicText.Name(item);
                duration = item.Rarity >= ItemRarity.Legendary ? 3.2f : 2.2f;
                start = Time.unscaledTime;
                elapsed = 0;
                style.display = DisplayStyle.Flex;
            }
            float enter = Mathf.SmoothStep(0, 1, elapsed / .2f);
            style.opacity = enter * Mathf.Clamp01((duration - elapsed) / .32f);
            style.translate = new Translate((1 - enter) * 32, 0);
        }
    }
}
