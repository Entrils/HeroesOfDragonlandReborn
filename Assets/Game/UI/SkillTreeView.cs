using System;
using HeroesOfDragonland.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    // Five hotbar entries, followed by one column per branch. No visual sorting changes a network index.
    internal sealed class SkillTreeView : VisualElement
    {
        internal static readonly string[] BranchNames =
            { L.Source("Warrior"), L.Source("Agility"), L.Source("Magic"), L.Source("Survival") };
        private static readonly Color32[] Tints =
            { new(255, 166, 122, 255), new(106, 231, 189, 255), new(193, 169, 255, 255), new(248, 209, 113, 255) };
        private readonly SkillMedallion[] nodes = new SkillMedallion[SessionSkills.Capacity];
        private readonly Branch[] columns = new Branch[BranchNames.Length];
        private readonly SessionSkills skills;
        private readonly Label specialization;

        internal SkillTreeView(SessionSkills owner, Action<int> select)
        {
            skills = owner;
            name = "SkillTree";
            var active = Row(this, "active-strip");
            var branches = Row(this, "talent-branches");
            specialization = new Label();
            specialization.AddToClassList("specialization-title");
            Add(specialization);
            var choices = Row(this, "specializations");
            for (int i = 0; i < columns.Length; i++)
            {
                columns[i] = new Branch(i);
                branches.Add(columns[i]);
            }
            for (int i = 0; i < skills.NodeCount; i++)
            {
                var definition = skills.GetDefinition(i);
                if (definition == null) continue;
                int index = i;
                int branch = (int)definition.Branch;
                bool spell = definition.Kind == SkillKind.Active;
                bool root = definition.Effect is SkillEffect.GuardEfficiency or SkillEffect.Stamina
                    or SkillEffect.Mana or SkillEffect.Health;
                string shape = spell ? "active-talent" : definition.IsSpecialization ? "mastery" : root ? "root-talent" : "leaf";
                var node = nodes[i] = new SkillMedallion(definition, shape, () => select(index));
                node.style.display = DisplayStyle.Flex;
                if (spell) active.Add(node);
                else if (definition.IsSpecialization)
                {
                    node.style.borderLeftColor = (Color)Tints[branch];
                    choices.Add(node);
                }
                else columns[branch].InsertTalent(node, definition, i, root);
            }
            if (choices.childCount == 0) choices.style.display = specialization.style.display = DisplayStyle.None;
        }

        internal void Refresh(int selection, SessionBuildPreset preset, bool available)
        {
            var chosen = skills.Specialization;
            specialization.text = chosen == null
                ? L.Tr("Specialization  ·  Choose one per round")
                : L.Format("Specialization  ·  {0}", L.Tr(chosen.DisplayName));
            for (int i = 0; i < columns.Length; i++)
                columns[i].Refresh(skills.GetDefinition(selection)?.Branch == (SkillBranch)i, skills);
            for (int i = 0; i < skills.NodeCount; i++)
            {
                if (nodes[i] == null) continue;
                var skill = skills.GetDefinition(i);
                int rank = skills.GetRank(i);
                int target = 0;
                int priority = preset?.SkillPriority(skill, out target) ?? 0;
                string hint = "";
                if (skill.Kind == SkillKind.Active) hint = SkillHotbar.KeyHint(skills, i);
                else if (skill.IsSpecialization)
                    hint = chosen == null ? $"{Mathf.Min(skills.InvestedPoints(skill.Branch), skill.RequiredBranchPoints)}/{skill.RequiredBranchPoints}"
                        : chosen == skill ? L.Tr("Chosen") : "—";
                nodes[i].ShowSkill(rank, i == selection, available && rank < skill.MaxRank && skills.CanLearn(i, out _),
                    rank < target ? priority : 0, hint);
            }
        }

        private static VisualElement Row(VisualElement parent, string style)
        {
            var row = new VisualElement();
            row.AddToClassList(style);
            row.style.flexDirection = FlexDirection.Row;
            parent.Add(row);
            return row;
        }

        private sealed class Branch : VisualElement
        {
            private readonly Label title = new();
            private readonly VisualElement roots, links, leaves;
            private readonly int[] required = new int[2];
            private readonly int branch;
            private int rootIndex = -1, rootRank = -1;

            internal Branch(int index)
            {
                branch = index;
                AddToClassList("talent-column");
                style.borderTopColor = title.style.color = (Color)Tints[index];
                title.AddToClassList("branch-title");
                Add(title);
                roots = Row(this, "talent-roots");
                links = Row(this, "talent-links");
                links.generateVisualContent += DrawLinks;
                leaves = Row(this, "talent-leaves");
            }

            internal void InsertTalent(SkillMedallion node, SkillDefinition definition, int index, bool root)
            {
                if (root) { rootIndex = index; roots.Add(node); return; }
                if (leaves.childCount < required.Length && definition.Prerequisites.Count > 0)
                    required[leaves.childCount] = definition.Prerequisites[0].Rank;
                leaves.Add(node);
            }

            internal void Refresh(bool selected, SessionSkills owner)
            {
                title.text = L.Tr(BranchNames[branch]) + "   ·   " + owner.InvestedPoints((SkillBranch)branch);
                EnableInClassList("current-branch", selected);
                int current = owner.GetRank(rootIndex);
                if (current == rootRank) return;
                rootRank = current;
                links.MarkDirtyRepaint();
            }

            private void DrawLinks(MeshGenerationContext context)
            {
                var p = context.painter2D;
                float w = links.contentRect.width, h = links.contentRect.height;
                for (int i = 0; i < required.Length; i++)
                {
                    // Melee Training is gated by Vitality, not by Efficient Guard.
                    if (required[i] == 0) continue;
                    float x = w * (i == 0 ? .25f : .75f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(w / 2, 0));
                    p.LineTo(new Vector2(w / 2, h / 2));
                    p.LineTo(new Vector2(x, h / 2));
                    p.LineTo(new Vector2(x, h));
                    p.strokeColor = rootRank >= required[i] ? HudGlass.Mint : (Color)new Color32(103, 137, 170, 255);
                    p.lineWidth = 1.6f;
                    p.Stroke();
                }
            }
        }
    }
}
