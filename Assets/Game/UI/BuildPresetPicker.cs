using System;
using System.Collections.Generic;
using System.Linq;
using HeroesOfDragonland.Profiles;
using HeroesOfDragonland.Skills;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    public sealed class BuildPresetPicker : VisualElement
    {
        public SessionBuildPreset Selected { get; private set; }
        public string Advice { get; private set; } = "";

        public BuildPresetPicker(PlayerProfile profile, Action selectionChanged)
        {
            Selected = profile.BuildPreset;
            var choices = new DropdownField { name = "BuildPresetPicker" };
            Add(choices);
            L.Watch(this, () =>
            {
                var options = new List<string> { L.Tr("None") };
                int selectedIndex = 0;
                foreach (var option in SessionBuildPreset.All)
                {
                    options.Add(L.Tr(option.DisplayName));
                    if (option == Selected) selectedIndex = options.Count - 1;
                }
                choices.label = L.Tr("Build guide");
                choices.choices = options;
                choices.SetValueWithoutNotify(options[selectedIndex]);
                RefreshAdvice();
            });
            choices.RegisterValueChangedCallback(_ =>
            {
                int index = choices.index;
                Selected = index > 0 && index <= SessionBuildPreset.All.Count ? SessionBuildPreset.All[index - 1] : null;
                profile.SelectBuildPreset(Selected);
                RefreshAdvice();
                selectionChanged();
            });
        }

        private void RefreshAdvice()
        {
            if (Selected == null) { Advice = ""; return; }
            var attributes = Selected.Attributes.Select(stat => L.Tr(stat.ToString()));
            var weapons = Selected.Weapons.Select(weapon => L.Tr(weapon.ToString()));
            var potions = Selected.QuickSlots.Select(effect => L.Tr(effect + " potion"));
            Advice = string.Join(" > ", attributes) + "     ·     " + string.Join(", ", weapons)
                + "     ·     " + string.Join(", ", potions);
        }
    }
}
