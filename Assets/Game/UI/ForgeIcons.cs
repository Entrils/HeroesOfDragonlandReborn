using HeroesOfDragonland.Abilities;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    // One shared texture per sheet. Author-assigned sprites take precedence.
    internal static class ForgeIcons
    {
        private static Texture2D items, skills;

        internal static Image Create(int size)
        {
            var icon = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
            icon.style.width = icon.style.height = size;
            icon.style.flexShrink = 0;
            return icon;
        }

        internal static bool Item(Image icon, ItemDefinition item)
        {
            if (item != null && item.Icon != null)
            {
                icon.image = null;
                icon.uv = new Rect(0, 0, 1, 1);
                icon.sprite = item.Icon;
                icon.style.display = DisplayStyle.Flex;
                return true;
            }
            if (item != null && !items) items = Resources.Load<Texture2D>("Dragonland/ForgeItems");
            return Tile(icon, items, item == null ? -1 : ItemTile(item.Id));
        }

        // Stable catalog IDs, independent of language and asset renames.
        internal static int ItemTile(string id) => id switch
        {
            "b4d4a0612c1acd74d98f66ef3969959f" => 0, // Iron sword
            "3f55d13796b8ca54383c000dfc375d0c" => 1,
            "f0f5377d2b04bb04aa6e4185d75fa693" => 2,
            "6a3406cced299744fae01ff07205855c" => 3,
            "6a94e77a2a431754c8a84e7e9bce2d86" => 4,
            "3ca0581552b29bb4eab88b2e00ea2c07" => 5,
            "7c3f6239de33cab4d94641a03e925f76" => 6,
            "f7f949ca674317c42a8b0492a19fc9f2" => 7,
            "bd81e94fb9e5ce7409c8afa31cd0a477" => 8, // Health
            "bb91086ec56a7424d92d32beaf281860" => 9,
            "a0983de03d6e8b848a34cd7cb0c40593" => 10,
            "e75f3689aff060842b4f7867ef25abe6" => 11,
            "0d3b273b82b057e4c809c1848c7986e7" => 12,
            "1e398758acd3987419f5fba804929dcf" => 13,
            "9b4e0b24a5537434fa2262379a0f8c5b" => 14,
            "adce9fc35c6c0b74fa7e23e1ceeccb81" => 15,
            _ => -1
        };

        internal static void Skill(Image icon, SkillDefinition definition)
        {
            int tile = definition.Effect switch
            {
                SkillEffect.Ability when definition.Ability != null => definition.Ability.Effect switch
                {
                    AbilityEffect.FireProjectile => 0, AbilityEffect.Heal => 1, AbilityEffect.Shield => 2, _ => 15
                },
                SkillEffect.Health => 3, SkillEffect.MeleeTraining => 4, SkillEffect.Defense => 5,
                SkillEffect.Poise => 6, SkillEffect.Stamina => 7, SkillEffect.Mana => 8,
                SkillEffect.SpellEfficiency => 9, SkillEffect.PotionEfficiency => 10,
                SkillEffect.MeleeStrike => 11, SkillEffect.Guard => 12, SkillEffect.GuardEfficiency => 13,
                SkillEffect.SpellCooldown => 14, SkillEffect.DodgeEfficiency => 7,
                SkillEffect.AttackSpeed => 4, _ => 15
            };
            Emblem(icon, tile);
        }

        internal static void Emblem(Image icon, int tile = 15)
        {
            if (!skills) skills = Resources.Load<Texture2D>("Dragonland/ForgeSkills");
            Tile(icon, skills, tile);
        }

        private static bool Tile(Image icon, Texture2D sheet, int index)
        {
            bool valid = sheet != null && index >= 0;
            icon.style.display = valid ? DisplayStyle.Flex : DisplayStyle.None;
            if (icon.sprite != null) icon.sprite = null;
            icon.image = valid ? sheet : null;
            if (!valid) return false;
            const float inset = .002f;
            icon.uv = new Rect(index % 4 * .25f + inset, (3 - index / 4) * .25f + inset,
                .25f - 2 * inset, .25f - 2 * inset);
            return true;
        }
    }
}
