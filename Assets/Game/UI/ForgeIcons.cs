using HeroesOfDragonland.Abilities;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    // One shared texture per sheet. Author-assigned sprites take precedence.
    internal static class ForgeIcons
    {
        private static Texture2D items, skills, slots, artSheet;

        internal static Texture2D ArtSheet => artSheet ? artSheet : artSheet = Resources.Load<Texture2D>("Dragonland/WeaponArts");
        internal static Rect ArtRect(WeaponArt art)
        {
            int tile = art == WeaponArt.None ? 7 : (int)art - 1;
            return new Rect(tile % 4 * .25f, (1 - tile / 4) * .5f, .25f, .5f);
        }

        internal static Image Create(int size)
        {
            var icon = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
            icon.style.width = icon.style.height = size;
            icon.style.flexShrink = 0;
            return icon;
        }

        internal static bool Item(Image icon, ItemDefinition item)
        {
            // The new atlases already contain the enamel ground. Reuse it behind legacy icons.
            icon.style.backgroundImage = StyleKeyword.Null;
            if (item != null && (!item.IsArsenal || item.Icon != null))
            {
                string key = "Dragonland/ArsenalGround" + item.Rarity;
                if (!atlases.TryGetValue(key, out var ground) || !ground)
                    atlases[key] = ground = Resources.Load<Texture2D>(key);
                if (ground) icon.style.backgroundImage = new StyleBackground(ground);
            }
            if (item != null && item.Icon != null)
            {
                icon.image = null;
                icon.uv = new Rect(0, 0, 1, 1);
                icon.sprite = item.Icon;
                icon.style.display = DisplayStyle.Flex;
                return true;
            }
            if (item != null && item.IsArsenal)
                return Arsenal(icon, item.ArsenalAtlas, item.IconCell, item.IconColumns);
            if (item && item.Consumable && item.Consumable.Effect == ConsumableEffect.TowerScroll)
                return Arsenal(icon, "Dragonland/TowerScroll", 0, 1, 1);
            if (item && item.Consumable && item.Consumable.Effect >= ConsumableEffect.Bandage)
                return Arsenal(icon, "Dragonland/TacticalItems", (int)item.Consumable.Effect - (int)ConsumableEffect.Bandage, 7, 2);
            if (item && item.Deployable && item.Deployable.Kind != TacticalKind.Trap)
                return Arsenal(icon, "Dragonland/TacticalItems", 5 + (int)item.Deployable.Kind, 7, 2);
            if (item != null && !items) items = Resources.Load<Texture2D>("Dragonland/ForgeItems");
            return Tile(icon, items, item == null ? -1 : ItemTile(item.Id));
        }

        private static readonly System.Collections.Generic.Dictionary<string, Texture2D> atlases = new();
        private static bool Arsenal(Image icon, string path, int tile, int columns = 7, int rows = 3)
        {
            if (!atlases.TryGetValue(path, out var atlas) || !atlas)
                atlases[path] = atlas = Resources.Load<Texture2D>(path);
            icon.sprite = null;
            icon.image = atlas;
            icon.uv = new Rect((tile % columns) / (float)columns, (rows - 1 - tile / columns) / (float)rows, 1f / columns, 1f / rows);
            icon.style.display = atlas ? DisplayStyle.Flex : DisplayStyle.None;
            return atlas != null;
        }

        internal static void EmptySlot(Image icon, EquipmentSlot slot, bool quiver = false)
        {
            if (quiver)
            {
                Arsenal(icon, "Dragonland/ArsenalQuivers", 0, 6);
                return;
            }
            if (slot >= EquipmentSlot.Shoulders)
            {
                Arsenal(icon, "Dragonland/ArsenalMailCommon", slot switch
                {
                    EquipmentSlot.Shoulders => 1, EquipmentSlot.Boots => 5, _ => 6
                });
                return;
            }
            if (!slots) slots = Resources.Load<Texture2D>("Dragonland/ForgeSlots");
            int cell = (int)slot - 1;
            icon.sprite = null;
            icon.image = slots;
            icon.uv = new Rect(cell % 3 / 3f, (1 - cell / 3) * .5f, 1f / 3, .5f);
            icon.style.display = slots != null ? DisplayStyle.Flex : DisplayStyle.None;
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
            if (definition.IsSpecialization)
            {
                if (definition.Branch == SkillBranch.Survival) Emblem(icon);
                else Arsenal(icon, "Dragonland/WeaponArts", definition.Branch switch
                {
                    SkillBranch.Warrior => 1, SkillBranch.Agility => 2, _ => 6
                }, 4, 2);
                return;
            }
            if (definition.Effect == SkillEffect.AttackSpeed)
            {
                Arsenal(icon, "Dragonland/WeaponArts", 0, 4, 2);
                return;
            }
            if (definition.Effect == SkillEffect.Stamina)
            {
                Arsenal(icon, "Dragonland/ForgeItems", 7, 4, 4);
                return;
            }
            int tile = definition.Effect switch
            {
                SkillEffect.Ability when definition.Ability != null => definition.Ability.Effect switch
                {
                    AbilityEffect.FireProjectile => 0, AbilityEffect.Heal => 1, AbilityEffect.Shield => 2, _ => 15
                },
                SkillEffect.Health => 3, SkillEffect.MeleeTraining => 4, SkillEffect.Defense => 5,
                SkillEffect.Poise => 6, SkillEffect.Mana => 8,
                SkillEffect.SpellEfficiency => 9, SkillEffect.PotionEfficiency => 10,
                SkillEffect.MeleeStrike => 11, SkillEffect.Guard => 12, SkillEffect.GuardEfficiency => 13,
                SkillEffect.SpellCooldown => 14, SkillEffect.DodgeEfficiency => 7,
                _ => 15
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
