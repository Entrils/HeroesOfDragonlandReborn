using HeroesOfDragonland.Items;
using HeroesOfDragonland.Progression;
using HeroesOfDragonland.Skills;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    internal enum BotRole { Vanguard, Archer, Battlemage }

    // Only the brain's currently visible opponents contribute to this short-lived memory.
    internal sealed class BotBuildPlan
    {
        internal readonly BotRole Role;
        internal int Attributes, Skills, Adaptations;
        private float bowUntil, magicUntil, meleeUntil;
        private bool counterMagic, counterBow, underPressure;

        internal BotBuildPlan(int lane) => Role = lane == 1 ? BotRole.Archer :
            lane == 2 ? BotRole.Battlemage : BotRole.Vanguard;

        internal void Observe(WeaponArchetype weapon, float now)
        {
            if (weapon == WeaponArchetype.Staff) magicUntil = now + 90;
            else if (weapon == WeaponArchetype.Bow) bowUntil = now + 90;
            else meleeUntil = now + 90;
        }

        internal void UpdateCounters(float now)
        {
            bool magic = now < magicUntil, bow = now < bowUntil;
            if (magic && !counterMagic || bow && !counterBow) Adaptations++;
            counterMagic = magic;
            counterBow = bow;
            underPressure = now < meleeUntil;
        }

        internal TacticalKind Tactic => counterBow ? TacticalKind.SmokeBomb :
            Role == BotRole.Vanguard ? TacticalKind.FireBomb :
            Role == BotRole.Archer ? TacticalKind.FrostBomb : TacticalKind.HealingTotem;

        internal bool IsCounterPurchase(ItemDefinition item)
        {
            if (counterBow && item.Deployable && item.Deployable.Kind == TacticalKind.SmokeBomb) return true;
            if (counterMagic)
                foreach (var bonus in item.StatModifiers)
                    if (bonus.Stat == ItemStat.MagicalDefense && bonus.Value > 0) return true;
            return false;
        }

        internal void Allocate(SessionProgression progression, SessionSkills skills)
        {
            if (progression != null && progression.ProgressionPoints > 0)
            {
                ItemStat core = Role == BotRole.Archer ? ItemStat.Dexterity :
                    Role == BotRole.Battlemage ? ItemStat.Mind : ItemStat.Strength;
                // Meet weapon thresholds first. Further points alternate damage and survival.
                var stat = progression.GetAllocatedPoints(core) < 2 || Attributes % 2 == 1 ? core :
                    counterMagic || counterBow || Attributes % 4 == 2 ? ItemStat.Vitality : ItemStat.Endurance;
                if (progression.TryIncreaseAttribute(stat, progression.SessionId, out _)) Attributes++;
            }
            if (skills == null || skills.SkillPoints <= 0) return;
            SkillBranch branch = Role == BotRole.Archer ? SkillBranch.Agility :
                Role == BotRole.Battlemage ? SkillBranch.Magic : SkillBranch.Warrior;
            int selected = -1, best = -1;
            for (int i = 0; i < skills.NodeCount; i++)
            {
                var node = skills.GetDefinition(i);
                if (node == null || !skills.CanLearn(i, out _)) continue;
                if (node.IsSpecialization && node.Branch != branch) continue;
                int score = node.Branch == branch ? 6 : 0;
                if (node.IsSpecialization) score += 12;
                if (node.Effect == SkillEffect.Ability) score += 5;
                if (skills.GetRank(i) == 0) score += 4;
                if (counterMagic && node.Effect is SkillEffect.Health or SkillEffect.Defense) score += 8;
                if ((counterBow || underPressure) && node.Effect == SkillEffect.DodgeEfficiency) score += 6;
                if (score > best) { best = score; selected = i; }
            }
            if (selected >= 0 && skills.TryLearn(selected, skills.SessionId, out _)) Skills++;
        }

        internal float Score(ItemDefinition item)
        {
            if (!item) return 0;
            float score = 10 + (int)item.Rarity * 12 + Mathf.Min(200, item.Value) * .03f;
            if (item.Weapon)
            {
                var type = item.Weapon.Archetype;
                if (type == WeaponArchetype.Bow && Role != BotRole.Archer) return 0;
                if (Role == BotRole.Archer && type == WeaponArchetype.Bow ||
                    Role == BotRole.Battlemage && type == WeaponArchetype.Staff ||
                    Role == BotRole.Vanguard && type is WeaponArchetype.Sword or WeaponArchetype.Spear)
                    score += 38;
            }
            else if (item.EquipmentSlot == EquipmentSlot.OffHand && !item.IsQuiver && Role != BotRole.Vanguard)
                return 0;
            foreach (var bonus in item.StatModifiers)
                score += bonus.Stat switch
                {
                    ItemStat.MagicalDefense => bonus.Value * (counterMagic ? 2 : .35f),
                    ItemStat.Armor => bonus.Value * (counterBow || underPressure ? 1.3f : .65f),
                    ItemStat.MaxHealth => bonus.Value * .18f,
                    ItemStat.MaxMana when Role == BotRole.Battlemage => bonus.Value * .4f,
                    ItemStat.MaxStamina when Role == BotRole.Archer => bonus.Value * .4f,
                    _ => 0
                };
            return score;
        }
    }
}
