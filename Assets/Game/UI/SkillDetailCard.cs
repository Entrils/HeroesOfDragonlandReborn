using System;
using System.Text;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.Skills;
using HeroesOfDragonland.Stats;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    internal sealed class SkillDetailCard : VisualElement
    {
        private readonly Image icon = ForgeIcons.Create(62);
        private readonly Label title = new(), description = new(), values = new(), requirements = new();
        private readonly Button action, cancel;
        private bool activate;

        internal SkillDetailCard(Action learn, Action use, Action back)
        {
            name = "SkillDetails";
            AddToClassList("dl-skill-card");
            style.display = DisplayStyle.Flex;
            HudGlass.Round(icon, 12);
            Add(icon);
            var info = new VisualElement();
            info.AddToClassList("skill-summary");
            Add(info);
            title.AddToClassList("dl-skill-name");
            info.Add(title);
            info.Add(description);
            values.AddToClassList("skill-values");
            info.Add(values);
            requirements.AddToClassList("skill-requirements");
            Add(requirements);
            var actions = new VisualElement();
            actions.AddToClassList("skill-actions");
            Add(actions);
            action = new Button(() => { if (activate) use(); else learn(); }) { name = "SkillAction" };
            cancel = new Button(back) { name = "CancelSpecialization" };
            L.Bind(cancel, L.Source("Cancel"));
            foreach (var button in new[] { action, cancel })
            {
                button.AddToClassList("dl-action");
                HudGlass.Gloss(button);
                actions.Add(button);
            }
        }

        internal void Refresh(SessionSkills skills, int index, SessionBuildPreset preset, bool available, bool confirming)
        {
            var skill = skills.GetDefinition(index);
            int rank = skills.GetRank(index);
            bool max = rank == skill.MaxRank;
            activate = max && skill.Kind == SkillKind.Active;
            string reason = "";
            bool allowed = activate ? skills.CanActivate(index, out reason) : !max && skills.CanLearn(index, out reason);
            ForgeIcons.Skill(icon, skill);
            string kind = skill.IsSpecialization ? L.Tr("Specialization")
                : skill.Kind == SkillKind.Active ? L.Tr("Active") : L.Tr("Passive");
            title.text = L.Tr(skill.DisplayName) + "   ·   " + kind + "   ·   " + L.Tr(SkillTreeView.BranchNames[(int)skill.Branch]);
            description.text = L.Tr(skill.Description);
            values.text = Values(skills, skill, rank);
            int target = 0;
            int priority = preset?.SkillPriority(skill, out target) ?? 0;
            if (priority > 0) values.text += "    " + L.Format("Guide #{0} · rank {1}", priority, target);
            requirements.style.color = allowed || max && !activate ? HudGlass.Mint : HudGlass.Gold;
            requirements.text = confirming ? L.Tr("This choice locks the other specializations until the next round.")
                : activate ? ActivationStatus(skills, index, reason)
                : max ? L.Tr("Maximum rank reached.") : Requirements(skills, skill, reason);
            action.style.display = max && !activate ? DisplayStyle.None : DisplayStyle.Flex;
            cancel.style.display = confirming ? DisplayStyle.Flex : DisplayStyle.None;
            action.EnableInClassList("dl-learn", !activate);
            action.SetEnabled(available && allowed);
            action.text = activate ? L.Tr("Use") + "   [" + SkillHotbar.KeyHint(skills, index) + "]"
                : confirming ? L.Tr("Confirm choice")
                : (skill.IsSpecialization ? L.Tr("Choose") : rank > 0 ? L.Tr("Rank up") : L.Tr("Learn")) + "   ·   " + skill.PointCost;
        }

        private static string Values(SessionSkills skills, SkillDefinition skill, int rank)
        {
            if (skill.Kind == SkillKind.Active)
            {
                var text = L.Format("{0:0.##} mana · {1:0.##} s cooldown", skills.ManaCost(skill), skills.Cooldown(skill));
                if (skill.Ability != null)
                    text += "   ·   " + L.Format("Cast {0:0.##} s · {1:0.#} m", skill.Ability.CastTime, skill.Ability.Range);
                return text;
            }
            if (skill.IsSpecialization) return rank > 0 ? L.Tr("Chosen") : L.Tr("One specialization per round");
            bool percent = skill.Effect is not (SkillEffect.Health or SkillEffect.Stamina or SkillEffect.Mana
                or SkillEffect.Poise or SkillEffect.MeleeTraining);
            string Bonus(int level) => percent ? (100 * skill.Magnitude * level).ToString("0.#") + "%"
                : (skill.Magnitude * level).ToString("0.#");
            return L.Format("Rank {0}/{1}", rank, skill.MaxRank) + "    ·    " + Bonus(rank)
                + (rank < skill.MaxRank ? "  →  " + Bonus(rank + 1) : "");
        }

        private static string Requirements(SessionSkills skills, SkillDefinition skill, string reason)
        {
            if (skill.IsSpecialization && skills.Specialization is { } chosen)
                return L.Format("Already chosen · {0}", L.Tr(chosen.DisplayName));
            var text = new StringBuilder(L.Format("Level {0}", skill.RequiredLevel));
            foreach (var stat in skill.Requirements)
            {
                skills.GetComponent<CharacterAttributes>().TryGetBaseValue(stat.Stat, out float value);
                text.Append($"\n{L.Tr(stat.Stat.ToString())}  {value:0.#}/{stat.MinimumValue:0.#}");
            }
            foreach (var prerequisite in skill.Prerequisites)
            {
                int current = 0;
                for (int i = 0; i < skills.NodeCount; i++)
                    if (skills.GetDefinition(i) == prerequisite.Skill) current = skills.GetRank(i);
                text.Append("\n").Append(L.Tr(prerequisite.Skill.DisplayName)).Append($"  {Mathf.Min(current, prerequisite.Rank)}/{prerequisite.Rank}");
            }
            if (skill.IsSpecialization)
                text.Append("\n").Append(L.Format("Branch points {0}/{1}", Mathf.Min(skills.InvestedPoints(skill.Branch), skill.RequiredBranchPoints), skill.RequiredBranchPoints));
            if (reason == "Cannot learn while dead." || reason == "Not enough skill points.")
                text.Append("\n").Append(L.Tr(reason));
            return text.ToString();
        }

        private static string ActivationStatus(SessionSkills skills, int index, string reason)
        {
            if (string.IsNullOrEmpty(reason)) return L.Tr("Ready");
            float remaining = skills.CooldownRemaining(index);
            if (remaining > 0) return L.Format("{0} s", remaining.ToString("0.0"));
            var stats = skills.GetComponent<CharacterStats>();
            float cost = skills.ManaCost(skills.GetDefinition(index));
            if (stats.CurrentMana < cost) return L.Format("Mana {0:0.#}/{1:0.#}", stats.CurrentMana, cost);
            return L.Tr(reason);
        }
    }
}
