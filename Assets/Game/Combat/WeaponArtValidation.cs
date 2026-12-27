#if UNITY_EDITOR
using System;
using System.Linq;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Stats;
using HeroesOfDragonland.Teams;
using UnityEditor;
using UnityEngine;

namespace HeroesOfDragonland.Combat
{
    internal static class WeaponArtValidation
    {
        private static void Check(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException("M105 failed: " + message);
        }

        [MenuItem("Heroes of Dragonland/Combat/Run Weapon Arts Validation (M105)")]
        public static void Run()
        {
            Check(Application.isPlaying, "Play Mode required");
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>("Assets/Game/Data/Items/TestItemCatalog.asset");
            var atlas = Resources.Load<Texture2D>("Dragonland/WeaponArts");
            Check(atlas && Mathf.Abs(atlas.width - 2 * atlas.height) < 3, "HUD atlas");
            foreach (string shader in new[] { "Arsenal/RelicLight", "Arsenal/Cinders" })
            {
                var asset = Resources.Load<Shader>(shader);
                Check(asset && !ShaderUtil.ShaderHasError(asset), shader);
            }
            Trial(catalog, "Sword", WeaponArt.BladeDance, 3);
            Trial(catalog, "Shield", WeaponArt.Bastion, 1);
            Trial(catalog, "Spear", WeaponArt.Impale, 1);
            Trial(catalog, "Greatsword", WeaponArt.Earthsplitter, 1);
            Trial(catalog, "Greataxe", WeaponArt.Whirlwind, 3);
            Trial(catalog, "Bow", WeaponArt.ArrowRain, 4);
            Trial(catalog, "Staff", WeaponArt.Abyss, 6);
            Debug.Log("[M105] PASS weapon arts, contacts, costs, immunity, quiver, stun, bleed and cooldowns");
        }

        private static void Trial(ItemCatalog catalog, string weapon, WeaponArt expected, int contacts)
        {
            var root = new GameObject("M105 trial");
            root.SetActive(false);
            root.transform.position = new Vector3(700, 300, 700);
            GameObject Child(string name, TeamId team, float x, float z)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(x, 0, z);
                go.AddComponent<TeamIdentity>().TryConfigure(team, CombatantKind.Player);
                go.AddComponent<DamageReceiver>();
                return go;
            }
            try
            {
                var actor = Child("caster", TeamId.TeamA, 0, 0);
                var inventory = actor.AddComponent<Inventory>();
                var config = new SerializedObject(inventory);
                config.FindProperty("catalog").objectReferenceValue = catalog;
                config.ApplyModifiedPropertiesWithoutUndo();
                // The trial equips every weapon on the same actor, including high-requirement two-handers.
                var attributes = new SerializedObject(actor.AddComponent<CharacterAttributes>());
                var values = attributes.FindProperty("baseAttributes");
                for (int i = 0; i < values.arraySize; i++)
                {
                    var entry = values.GetArrayElementAtIndex(i);
                    if ((ItemStat)entry.FindPropertyRelative("stat").intValue != ItemStat.Level)
                        entry.FindPropertyRelative("value").floatValue = 20;
                }
                attributes.ApplyModifiedPropertiesWithoutUndo();
                var gear = actor.AddComponent<Equipment>();
                var arts = actor.AddComponent<WeaponArts>();
                var stats = actor.GetComponent<CharacterStats>();
                var target = Child("enemy", TeamId.TeamB, 0, 1.55f);
                var ally = Child("ally", TeamId.TeamA, .52f, 1.55f);
                var second = expected == WeaponArt.BladeDance ? Child("second enemy", TeamId.TeamB, -1, 1.4f) : null;
                if (second) second.AddComponent<BoxCollider>().center = Vector3.up;
                foreach (var go in new[] { target, ally })
                {
                    for (int i = 0; i < 2; ++i)
                    {
                        var body = go.AddComponent<CapsuleCollider>();
                        body.center = Vector3.up;
                        body.radius = .32f;
                    }
                }
                root.SetActive(true);
                void EquipItem(ItemDefinition item)
                {
                    Check(inventory.TryAdd(item), item.name);
                    Check(gear.TryEquip(0, item.EquipmentSlot, out var error), item.name + " " + error);
                }
                void Equip(string name) => EquipItem(catalog.Items.Single(x => x.name == "Vigil" + name + "Common"));
                if (second)
                {
                    foreach (var piece in catalog.Items.Where(x => x.Rarity == ItemRarity.Common && RelicRules.Order(x) == ArmorOrder.Rime))
                        EquipItem(piece);
                    Check(gear.SetCount(ArmorOrder.Rime) == 6, "full White Ash set");
                }
                bool shield = expected == WeaponArt.Bastion;
                if (shield) Equip("Sword");
                Equip(weapon);
                if (expected == WeaponArt.ArrowRain)
                {
                    Equip("Quiver");
                    Check(arts.Equipped(true).Art == WeaponArt.None, "quiver cannot bash");
                }
                var rule = arts.Equipped(shield);
                Check(rule.Art == expected, weapon);
                Physics.SyncTransforms();
                int actual = 0;
                var receiver = target.GetComponent<DamageReceiver>();
                receiver.ContactResolved += (cue, source, impact) => ++actual;
                float Pool() => rule.Mana ? stats.CurrentMana : stats.CurrentStamina;
                bool Cast() => arts.TryStart(shield, Vector3.forward, Vector3.forward);
                float before = Pool();
                Check(Cast() && !Cast(), weapon + " single start");
                Check(Mathf.Approximately(before - Pool(), rule.Cost), weapon + " cost");
                arts.Tick(rule.Duration + .01f);
                Check(actual == contacts, weapon + " expected " + contacts + " contacts, got " + actual);
                Check(!arts.Busy && !Cast(), weapon + " cooldown");
                var friend = ally.GetComponent<CharacterStats>();
                Check(friend.CurrentHealth == friend.MaxHealth, weapon + " friendly fire");
                if (shield)
                {
                    Check(target.GetComponent<CombatDefense>().LastInterrupt == DefenseInterrupt.Stunned, "stun");
                    Check((receiver.ActiveStatus & CombatStatus.Stunned) != 0, "stun presentation");
                    Check(arts.TryStart(false, Vector3.forward, Vector3.forward), "independent cooldown");
                    actor.GetComponent<CombatDefense>().Stun(.4f);
                    Check(!arts.Busy, "interrupted");
                }
                if (expected == WeaponArt.Whirlwind)
                {
                    var hp = target.GetComponent<CharacterStats>();
                    float prior = hp.CurrentHealth;
                    receiver.TickRelics(.81f);
                    Check(hp.CurrentHealth < prior, "bleeding");
                    Check((receiver.ActiveStatus & CombatStatus.Bleeding) != 0, "bleed presentation");
                    receiver.TickRelics(2);
                    Check((receiver.ActiveStatus & CombatStatus.Bleeding) == 0, "bleed visual expires");
                }
                arts.Tick(20);
                if (second)
                {
                    var other = second.GetComponent<CharacterStats>();
                    Check(other.CurrentHealth < other.MaxHealth, "hit second enemy");
                    Check(Mathf.Approximately(Pool(), before - rule.Cost + 5), "one refund across targets and pulses");
                    target.GetComponent<CharacterStats>().ResetToFull();
                    other.ResetToFull();
                    before = Pool();
                    Check(Cast(), "repeat after cooldown");
                    arts.Tick(rule.Duration + .01f);
                    Check(Mathf.Approximately(Pool(), before - rule.Cost + 5), "refund resets for next cast");
                    arts.Tick(20);
                }
                if (rule.Mana) stats.TrySpendMana(Pool());
                else stats.TrySpendStamina(Pool());
                Check(!Cast() && arts.Remaining(shield) == 0, weapon + " insufficient resource");
            }
            finally
            {
                root.SetActive(false);
                UnityEngine.Object.Destroy(root);
            }
        }
    }
}
#endif
