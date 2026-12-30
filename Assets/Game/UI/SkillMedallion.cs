using System;
using HeroesOfDragonland.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    internal sealed class SkillMedallion : Button
    {
        private readonly Image emblem = ForgeIcons.Create(68);
        private readonly Label caption = new() { pickingMode = PickingMode.Ignore };
        private readonly VisualElement marks = new() { pickingMode = PickingMode.Ignore };
        private SkillDefinition skill;
        private int rank;

        internal SkillMedallion(Action clicked) : base(clicked)
        {
            AddToClassList("forge-node");
            HudGlass.Gloss(this);
            HudGlass.Round(emblem, 34);
            Add(emblem);
            Add(caption);
            marks.style.height = 15;
            marks.style.width = Length.Percent(100);
            marks.generateVisualContent += DrawRanks;
            Add(marks);
        }

        internal void ShowSkill(SkillDefinition definition, int current, bool selected, bool available)
        {
            if (skill != definition || rank != current)
            {
                skill = definition;
                rank = current;
                ForgeIcons.Skill(emblem, skill);
                marks.MarkDirtyRepaint();
            }
            caption.text = L.Tr(skill.DisplayName);
            EnableInClassList("forge-picked", selected);
            EnableInClassList("dl-learned", rank > 0);
            emblem.style.opacity = rank > 0 || available || selected ? 1f : .52f;
        }

        private void DrawRanks(MeshGenerationContext context)
        {
            if (skill == null || skill.MaxRank <= 0) return;
            var pen = context.painter2D;
            float width = marks.contentRect.width;
            float spacing = Mathf.Min(16, width / skill.MaxRank);
            for (int i = 0; i < skill.MaxRank; i++)
            {
                float x = width * .5f + (i - (skill.MaxRank - 1) * .5f) * spacing;
                pen.BeginPath();
                pen.MoveTo(new Vector2(x, 2));
                pen.LineTo(new Vector2(x + 4, 7));
                pen.LineTo(new Vector2(x, 12));
                pen.LineTo(new Vector2(x - 4, 7));
                pen.ClosePath();
                pen.fillColor = i < rank ? HudMetalwork.Brass : HudMetalwork.Ink;
                pen.Fill();
                pen.strokeColor = HudMetalwork.Brass;
                pen.lineWidth = 1;
                pen.Stroke();
            }
        }
    }
}
