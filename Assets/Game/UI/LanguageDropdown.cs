using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    // Use Unity's popup for keyboard navigation and outside-click dismissal. Each
    // entry gets its own font because the popup can contain several scripts at once.
    internal sealed class LanguageDropdown : VisualElement
    {
        private readonly int count;
        private readonly Func<int> current;
        private readonly Action<int> select;
        private readonly Button trigger;
        private readonly Label value;

        internal LanguageDropdown(string id, string label, int count, Func<int> current, Action<int> select)
        {
            name = id;
            this.count = count;
            this.current = current;
            this.select = select;
            AddToClassList("dl-language-field");
            Add(L.Label(label));

            trigger = new Button(Open) { name = id + "Trigger" };
            trigger.AddToClassList("dl-action");
            trigger.AddToClassList("dl-language-trigger");
            value = new Label { pickingMode = PickingMode.Ignore };
            value.AddToClassList("dl-language-value");
            trigger.Add(value);
            trigger.Add(new Label("▾") { pickingMode = PickingMode.Ignore });
            Add(trigger);
            L.Watch(this, Refresh);
        }

        private void Refresh()
        {
            int index = current();
            value.text = L.Names[index];
            L.StyleLanguageName(value, index);
        }

        internal void Choose(int index)
        {
            if (index < 0 || index >= count) return;
            select(index);
            Refresh();
        }

        private void Open()
        {
            var menu = new GenericDropdownMenu();
            var content = menu.contentContainer;
            var styles = Resources.Load<StyleSheet>("Dragonland/FrontEnd");
            if (styles != null) content.styleSheets.Add(styles);
            content.AddToClassList("dl-language-popup");
            for (int i = 0; i < count; i++)
            {
                int index = i;
                menu.AddItem(L.Names[i], current() == i, () => Choose(index));
                var entry = content.ElementAt(content.childCount - 1);
                var caption = entry.Q<Label>();
                if (caption != null) L.StyleLanguageName(caption, i);
            }
            menu.DropDown(trigger.worldBound, trigger, DropdownMenuSizeMode.Fixed);
        }
    }
}
