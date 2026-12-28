using System.Collections.Generic;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    internal sealed class LootRibbon : VisualElement
    {
        private const int PageSize = 3;
        private sealed class Row : VisualElement
        {
            private readonly Image icon = ForgeIcons.Create(46);
            private readonly Label title = new(), rarity = new(), quantity = new();

            internal Row()
            {
                style.flexDirection = FlexDirection.Row;
                style.alignItems = Align.Center;
                style.marginTop = 6;
                style.borderLeftWidth = 3;
                style.paddingLeft = 6;
                Add(icon);
                var words = new VisualElement();
                words.style.flexGrow = words.style.flexShrink = 1;
                words.style.minWidth = 0;
                words.style.marginLeft = words.style.marginRight = 9;
                rarity.style.fontSize = 11;
                title.style.whiteSpace = WhiteSpace.Normal;
                title.style.fontSize = 15;
                title.style.color = Color.white;
                words.Add(rarity);
                words.Add(title);
                Add(words);
                quantity.style.flexShrink = 0;
                quantity.style.fontSize = 16;
                quantity.style.color = HudMetalwork.Brass;
                Add(quantity);
            }

            internal void Bind(ItemDefinition item, int amount)
            {
                ForgeIcons.Item(icon, item);
                rarity.text = L.Tr(item.Rarity.ToString()).ToUpperInvariant();
                rarity.style.color = style.borderLeftColor = InventoryEquipmentView.RarityColor(item.Rarity);
                title.text = RelicText.Name(item);
                quantity.text = "×" + amount;
            }
        }

        private readonly Label heading = new();
        private readonly Row[] rows = new Row[PageSize];
        private readonly Queue<List<(ItemDefinition item, int amount)>> pages = new();
        private List<(ItemDefinition item, int amount)> tail;
        private int displayed, language;
        private float start, duration;

        internal LootRibbon()
        {
            name = "ChestLoot";
            style.position = Position.Absolute;
            style.top = Length.Percent(36);
            style.right = Length.Percent(3);
            style.width = 352;
            style.maxWidth = Length.Percent(37);
            HudMetalwork.Plate(this);
            style.paddingLeft = style.paddingRight = 12;
            style.paddingTop = style.paddingBottom = 9;
            heading.style.color = HudMetalwork.Brass;
            heading.style.whiteSpace = WhiteSpace.Normal;
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            Add(heading);
            for (int i = 0; i < PageSize; i++) Add(rows[i] = new Row());
            ResetQueue();
        }

        // Ordered owner RPCs can arrive across frames. Extend the visible page
        // until full, but never mix rewards from two different chests.
        internal void Push(ItemDefinition item, int amount, bool first)
        {
            if (!item || amount <= 0) return;
            if (first || tail == null || tail.Count == PageSize)
            {
                tail = new List<(ItemDefinition, int)>(PageSize);
                pages.Enqueue(tail);
            }
            tail.Add((item, amount));
        }

        internal void ResetQueue()
        {
            pages.Clear();
            tail = null;
            displayed = 0;
            style.display = DisplayStyle.None;
        }

        internal void Tick()
        {
            if (pages.Count == 0) return;
            float now = Time.unscaledTime;
            if (displayed != 0 && displayed == pages.Peek().Count && now - start >= duration)
            {
                pages.Dequeue();
                if (pages.Count == 0) { ResetQueue(); return; }
                displayed = 0;
            }
            var page = pages.Peek();
            if (displayed != page.Count || language != L.Current)
            {
                bool newPage = displayed == 0;
                language = L.Current;
                displayed = page.Count;
                heading.text = L.Tr("Acquired") + "    ·    [" + PlayerBindings.Hint(PlayerControl.Inventory)
                    + "] " + L.Tr("Inventory");
                duration = 2.6f + .5f * displayed;
                for (int i = 0; i < rows.Length; i++)
                {
                    rows[i].style.display = i < displayed ? DisplayStyle.Flex : DisplayStyle.None;
                    if (i >= displayed) continue;
                    var entry = page[i];
                    rows[i].Bind(entry.item, entry.amount);
                    if (entry.item.Rarity >= ItemRarity.Legendary) duration = 5;
                }
                start = newPage ? now : now - .2f;
                style.display = DisplayStyle.Flex;
            }
            float elapsed = now - start;
            float enter = Mathf.SmoothStep(0, 1, elapsed / .2f);
            style.opacity = enter * Mathf.Clamp01((duration - elapsed) / .32f);
            style.translate = new Translate((1 - enter) * 32, 0);
        }
    }
}
