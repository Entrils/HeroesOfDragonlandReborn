using System;
using HeroesOfDragonland.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    internal sealed class SkillMedallion : Button
    {
        private readonly Image emblem = ForgeIcons.Create(40);
        private readonly Label caption = new(), badge = new(), priority = new();
        private readonly VisualElement marks = new();
        private readonly SkillDefinition skill;
        private int rank = -1;

        internal SkillMedallion(SkillDefinition definition, string shape, Action clicked) : base(clicked)
        {
            skill = definition;
            name = "Skill-" + skill.name;
            AddToClassList("talent");
            AddToClassList(shape);
            HudGlass.Round(emblem, 9);
            ForgeIcons.Skill(emblem, skill);
            Add(emblem);
            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.AddToClassList("talent-info");
            Add(info);
            caption.AddToClassList("talent-title");
            info.Add(caption);
            if (skill.MaxRank > 1)
            {
                marks.AddToClassList("rank-marks");
                marks.generateVisualContent += DrawRanks;
                info.Add(marks);
            }
            badge.AddToClassList("talent-badge");
            Add(badge);
            priority.AddToClassList("talent-priority");
            Add(priority);
            marks.pickingMode = caption.pickingMode = badge.pickingMode = priority.pickingMode = PickingMode.Ignore;
        }

        internal void ShowSkill(int current, bool selected, bool available, int suggestion, string hint)
        {
            if (rank != current)
            {
                rank = current;
                marks.MarkDirtyRepaint();
            }
            caption.text = L.Tr(skill.DisplayName);
            tooltip = caption.text + "\n" + L.Tr(skill.Description);
            priority.text = suggestion > 0 ? "#" + suggestion : "";
            priority.style.display = suggestion > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            badge.text = hint;
            badge.style.display = hint.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            EnableInClassList("forge-picked", selected);
            EnableInClassList("dl-learned", rank > 0);
            EnableInClassList("can-learn", available);
            EnableInClassList("talent-locked", rank == 0 && !available);
            emblem.style.opacity = rank > 0 || available || selected ? 1f : .52f;
        }

        private void DrawRanks(MeshGenerationContext context)
        {
            var pen = context.painter2D;
            float width = marks.contentRect.width;
            for (int i = 0; i < skill.MaxRank; i++)
            {
                float x = width * .5f + (i - (skill.MaxRank - 1) * .5f) * 14;
                pen.BeginPath();
                pen.MoveTo(new Vector2(x, 1));
                pen.LineTo(new Vector2(x + 4, 5));
                pen.LineTo(new Vector2(x, 9));
                pen.LineTo(new Vector2(x - 4, 5));
                pen.ClosePath();
                pen.fillColor = i < rank ? HudGlass.Mint : HudMetalwork.Ink;
                pen.Fill();
                pen.strokeColor = i < rank ? HudGlass.Mint : (Color)new Color32(143, 166, 188, 255);
                pen.lineWidth = 1;
                pen.Stroke();
            }
        }
    }
}
