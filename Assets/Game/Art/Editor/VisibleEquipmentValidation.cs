using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Stats;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Presentation;
using UnityEditor;
using UnityEngine;

namespace HeroesOfDragonland.Art.Editor
{
    // Real Unity objects and real equip/snapshot adapters; not a substitute for a Fusion session.
    public static class VisibleEquipmentValidation
    {
        public static string Status { get; private set; } = "Not run";
        private static void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException("M58: " + message);
        }
        private static void Set(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        private sealed class Fixture : IDisposable
        {
            internal readonly GameObject Root;
            internal readonly Inventory Inventory;
            internal readonly Equipment Equipment;
            internal readonly CharacterVisual Visual;
            internal readonly CharacterEquipmentVisual View;
            internal Fixture(ItemCatalog catalog, bool authority)
            {
                Root = new GameObject("M58 temporary avatar");
                Root.SetActive(false); // Configure Inventory before Awake constructs its state.
                Root.transform.position = new Vector3(0, 0, 100);
                Inventory = Root.AddComponent<Inventory>();
                Set(Inventory, "catalog", catalog);
                Inventory.SetAuthority(authority);
                Equipment = Root.AddComponent<Equipment>();
                Root.AddComponent<EquipmentVisualHooks>();
                var model = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(HumanoidAssetBuilder.VisualPath), Root.transform);
                Visual = model.GetComponent<CharacterVisual>();
                View = Root.AddComponent<CharacterEquipmentVisual>();
                Set(View, "visual", Visual);
                Set(View, "visualCatalog", AssetDatabase.LoadAssetAtPath<EquipmentVisualCatalog>(VisibleEquipmentSetup.CatalogPath));
                Root.SetActive(true);
            }
            public void Dispose() { Root.SetActive(false); UnityEngine.Object.Destroy(Root); }
        }
        private static ItemDefinition Clone(string path, EquipmentSlot slot, List<UnityEngine.Object> owned)
        {
            var source = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            Check(source != null, "Missing test source: " + path);
            var item = UnityEngine.Object.Instantiate(source);
            owned.Add(item);
            var data = new SerializedObject(item);
            data.FindProperty("id").stringValue = Guid.NewGuid().ToString("N");
            data.FindProperty("equipmentSlot").intValue = (int)slot;
            data.FindProperty("equipmentRequirements").arraySize = 0;
            data.ApplyModifiedPropertiesWithoutUndo();
            if (item.Weapon != null)
            {
                var weapon = UnityEngine.Object.Instantiate(item.Weapon);
                owned.Add(weapon);
                var weaponData = new SerializedObject(weapon);
                weaponData.FindProperty("statRequirements").arraySize = 0;
                weaponData.ApplyModifiedPropertiesWithoutUndo();
                Set(item, "weapon", weapon);
            }
            Check(item.TryValidate(out _), "Valid temporary test definition");
            return item;
        }
        private static bool Snapshot(Equipment equipment, long revision, string[] ids)
        {
            // Exercise the same trusted adapter NetworkEquipment.Render calls, without RPC/authority bypass.
            var method = typeof(Equipment).GetMethod("ApplyNetworkSnapshot", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(method != null, "Replication adapter exists");
            return (bool)method.Invoke(equipment, new object[] { revision, ids });
        }
        private static int Find(Inventory inventory, string id)
        {
            for (int i = 0; i < inventory.SlotCount; i++) if (inventory.GetSlot(i).ItemId == id) return i;
            return -1;
        }
        private static void CheckParts(Fixture fixture, EquipmentSlot slot, int expected)
        {
            Check(fixture.View.VisualCount(slot) == expected, slot + " part count");
            var item = fixture.Equipment.GetItem(slot);
            var definition = fixture.View.Catalog.Resolve(item);
            for (int i = 0; i < expected; i++)
            {
                var part = fixture.View.GetVisual(slot, i);
                Check(part != null && part.activeInHierarchy, slot + " active visual");
                var parent = slot == EquipmentSlot.MainHand ? fixture.Visual.GetSocket(CharacterSocket.RightHand)
                    : slot == EquipmentSlot.OffHand ? fixture.Visual.GetSocket(CharacterSocket.LeftHand) : definition.Parts[i].Resolve(fixture.Visual);
                Check(part.transform.parent == parent, slot + " mount follows configured bone/socket");
                Check(part.GetComponentsInChildren<Collider>(true).All(c => !c.enabled), slot + " no visual collision");
                Check(part.GetComponentsInChildren<Rigidbody>(true).All(b => b.isKinematic && !b.detectCollisions), slot + " no visual physics authority");
            }
        }

        [MenuItem("Heroes of Dragonland/Characters/Run Visible Equipment Play Validation (M58)")]
        public static void Start()
        {
            Check(Application.isPlaying, "Use Play Mode through Unity MCP");
            Check(Status != "RUNNING", "Validation is already running");
            VisibleEquipmentSetup.Validate();
            Status = "RUNNING";
            var host = new GameObject("Temporary M58 validation").AddComponent<ArtPipelineValidationHost>();
            host.StartCoroutine(Run(host.gameObject));
        }
        [MenuItem("Heroes of Dragonland/Characters/Run Relics Play Validation (M103)")]
        public static void CheckRelics()
        {
            Check(Application.isPlaying, "M103 requires Play Mode");
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>("Assets/Game/Data/Items/TestItemCatalog.asset");
            var table = AssetDatabase.LoadAssetAtPath<LootTable>("Assets/Game/Data/Battlefield/HighLoot.asset");
            Check(catalog.TryValidate(out var error), error);
            Check(table.TryValidate(catalog, out error), error);
            var random = new System.Random(103);
            var remote = UnityEngine.Object.Instantiate(catalog);
            try
            {
                using var replica = new Fixture(remote, false);
                var gear = replica.Equipment;
                long revision = 0;
                ItemDefinition loot = null;
                for (int i = 0; i < 50 && !loot; i++)
                {
                    Check(table.TryRoll(random, out var drops, out error), error);
                    foreach (var drop in drops)
                    {
                        Check(catalog.TryGet(drop.ItemId, out var item), "Resolve chest roll");
                        if (!item.IsArsenal) continue;
                        Check(item.Enchantment > 0 && item.Enchantment <= 5, "High camp enchantment");
                        Check(catalog.TryGet(item.BaseId, out var original) && original.Enchantment == 0 &&
                            item.StatModifiers.Count == original.StatModifiers.Count + 1, "Template remains unchanged");
                        loot = item;
                        break;
                    }
                }
                Check(loot != null, "No enchanted roll");
                var ids = new string[EquipmentSlots.Count];
                ids[(int)loot.EquipmentSlot - 1] = loot.Id;
                if (loot.IsQuiver) ids[0] = catalog.Items.First(x => x.IsBow).Id;
                Check(Snapshot(gear, ++revision, ids), "Apply enchanted snapshot");
                var copy = gear.GetItem(loot.EquipmentSlot);
                Check(copy != loot && copy.Enchantment == loot.Enchantment && copy.BaseId == loot.BaseId &&
                    copy.StatModifiers.Last().Equals(loot.StatModifiers.Last()), "Independent catalog reconstruction");

                foreach (var order in new[] { ArmorOrder.Vigil, ArmorOrder.Rime, ArmorOrder.Briar })
                {
                    Array.Clear(ids, 0, ids.Length);
                    var pieces = catalog.Items.Where(x => RelicRules.Order(x) == order && x.Rarity == ItemRarity.Common).ToArray();
                    Check(pieces.Length == 6, "Six pieces per set");
                    Check(Snapshot(gear, ++revision, ids), "Empty equipment");
                    for (int i = 0; i < 6; i++)
                    {
                        var piece = pieces[i];
                        var bonus = RelicRules.Bonus(order, i < 2 ? 2 : 4);
                        float predicted = gear.PreviewStat(bonus.Stat, 0, piece.EquipmentSlot, piece);
                        Check(gear.SetCount(order) == i && gear.Revision == revision, "Preview mutated gear");
                        ids[(int)piece.EquipmentSlot - 1] = piece.Id;
                        Check(Snapshot(gear, ++revision, ids) && gear.SetCount(order) == i + 1, "Armor count");
                        float actual = gear.GetModifiedStat(bonus.Stat, 0);
                        Check(Mathf.Approximately(predicted, actual), "Preview mismatch");
                        if (i != 1 && i != 3) continue;
                        float raw = pieces.Take(i + 1).SelectMany(x => x.StatModifiers)
                            .Where(x => x.Stat == bonus.Stat).Sum(x => x.Value);
                        Check(Mathf.Approximately(actual, raw + bonus.Value), "Set bonus missing or counted twice");
                    }
                }
                CheckRelicDamage(catalog, replica, ref revision);
                Debug.Log("M103 passed. Enchantments, replica, set thresholds, previews and six combat powers.");
            }
            finally { UnityEngine.Object.Destroy(remote); }
        }

        private static void CheckRelicDamage(ItemCatalog catalog, Fixture replica, ref long revision)
        {
            using var source = new Fixture(catalog, false);
            using var extra = new Fixture(catalog, true);
            var attacker = source.Root.AddComponent<DamageReceiver>();
            var target = replica.Root.AddComponent<DamageReceiver>();
            var neighbor = extra.Root.AddComponent<DamageReceiver>();
            var owner = attacker.GetComponent<CharacterStats>();
            var health = target.GetComponent<CharacterStats>();
            var bystander = neighbor.GetComponent<CharacterStats>();
            var ids = new string[EquipmentSlots.Count];
            Check(Snapshot(replica.Equipment, ++revision, ids), "Clear armor");
            var hit = typeof(DamageReceiver).GetMethod("TakeDamage", BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { typeof(float), typeof(GameObject), typeof(string), typeof(DamageImpact?) }, null);
            ItemDefinition Gear(string name) => catalog.Items.Single(x => x.name == "Vigil" + name + "Rare");
            void Strike(string name, ImpactWeapon weapon)
            {
                var contact = new DamageImpact(weapon, target.transform.position, Vector3.forward,
                    relic: name == null ? null : Gear(name));
                hit.Invoke(target, new object[] { 10f, source.Root, "M103 test", contact });
            }

            health.ResetToFull();
            Strike("Sword", ImpactWeapon.Sword);
            Check((target.GetComponent<DamageReceiver>().ActiveStatus & CombatStatus.Burning) != 0, "burn visual starts");
            health.TickRegeneration(4);
            Check(target.GetComponent<DamageReceiver>().ActiveStatus == CombatStatus.None, "burn visual expires");
            Check(Mathf.Approximately(health.CurrentHealth, health.MaxHealth - 19), "Three burn ticks");
            health.ResetToFull();
            Strike("Sword", ImpactWeapon.Sword);
            health.ResetToFull();
            health.TickRegeneration(4);
            Check(health.CurrentHealth == health.MaxHealth, "Burn carried into respawn");
            Strike("Spear", ImpactWeapon.Spear);
            health.TickRegeneration(5.1f);
            Strike("Spear", ImpactWeapon.Spear);
            Strike("Spear", ImpactWeapon.Spear);
            var defense = target.GetComponent<CombatDefense>();
            Check(!defense.IsStaggered, "Expired buildup counted");
            Strike("Spear", ImpactWeapon.Spear);
            Check(defense.IsStaggered && defense.LastInterrupt == DefenseInterrupt.Frozen, "Freeze");
            Check(target.GetComponent<DamageReceiver>().ActiveStatus == CombatStatus.Frozen, "frost replaces generic stun");
            health.TickRegeneration(3);
            health.ResetToFull();
            for (int i = 0; i < 3; i++) Strike("Greataxe", ImpactWeapon.Greatsword);
            Check(Mathf.Approximately(health.CurrentHealth, health.MaxHealth - 50), "Rend triggers once");
            owner.ApplyDamage(30);
            float before = owner.CurrentHealth;
            Strike("Staff", ImpactWeapon.Magic);
            Check(Mathf.Approximately(owner.CurrentHealth, before + 1.2f), "Siphon uses actual damage");

            target.transform.position = new Vector3(7000, 100, 7000);
            neighbor.transform.position = target.transform.position + 2 * Vector3.right;
            extra.Root.AddComponent<BoxCollider>().center = Vector3.up;
            Physics.SyncTransforms();
            Strike("Bow", ImpactWeapon.Bow);
            Check(Mathf.Approximately(bystander.CurrentHealth, bystander.MaxHealth - 5.5f), "Storm jump");
            ids[1] = Gear("Shield").Id;
            Check(Snapshot(replica.Equipment, ++revision, ids), "Mirror shield");
            before = owner.CurrentHealth;
            float prior = health.CurrentHealth;
            Strike(null, ImpactWeapon.Magic);
            Check(Mathf.Abs(owner.CurrentHealth - before + (prior - health.CurrentHealth) * .2f) < .001f,
                "Mirror reflects post-defense damage once");

            // Exercise full-set triggers on real health and stamina pools.
            long loadout = 0;
            void Wear(ArmorOrder set)
            {
                var armor = new string[EquipmentSlots.Count];
                foreach (var piece in catalog.Items.Where(x => x.Rarity == ItemRarity.Common &&
                    RelicRules.Order(x) == set))
                    armor[(int)piece.EquipmentSlot - 1] = piece.Id;
                Check(Snapshot(source.Equipment, ++loadout, armor), "Equip " + set);
            }
            Check(Snapshot(replica.Equipment, ++revision, new string[EquipmentSlots.Count]), "Remove mirror shield");
            health.ResetToFull();
            Wear(ArmorOrder.Rime);
            Check(owner.TrySpendStamina(20), "Spend stamina");
            float stamina = owner.CurrentStamina;
            Strike(null, ImpactWeapon.Unarmed);
            Check(Mathf.Approximately(owner.CurrentStamina, stamina + 5), "White Ash recovery");
            Wear(ArmorOrder.Briar);
            before = owner.CurrentHealth;
            Strike(null, ImpactWeapon.Unarmed);
            Check(Mathf.Approximately(owner.CurrentHealth, before + .6f), "Thorn King recovery");
            Wear(ArmorOrder.Vigil);
            attacker.GetComponent<CombatDefense>().SetBlockIntent(true, false);
            before = owner.CurrentHealth;
            float taken = attacker.TakeDamage(10, target.gameObject);
            Check(Mathf.Approximately(owner.CurrentHealth, before - taken + 4), "Last Vigil recovery");
            attacker.GetComponent<CombatDefense>().SetBlockIntent(false, false);

            var rings = new string[EquipmentSlots.Count];
            rings[8] = catalog.Items.Single(x => x.name == "VigilRingLegendary").Id;
            rings[9] = catalog.Items.Single(x => x.name == "RimeRingArcane").Id;
            Check(Snapshot(source.Equipment, ++loadout, rings), "Two high-tier passives");
            owner.ApplyDamage(30);
            Check(owner.TrySpendMana(30), "Spend mana");
            before = owner.CurrentHealth;
            float mana = owner.CurrentMana;
            health.ApplyDamage(health.CurrentHealth - 5);
            Strike(null, ImpactWeapon.Unarmed);
            Check(health.IsDead && Mathf.Approximately(owner.CurrentHealth, before + 12) &&
                Mathf.Approximately(owner.CurrentMana, mana + 15), "Only the strongest kill effect applies");
        }

        private static void CheckArsenal()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>("Assets/Game/Data/Items/TestItemCatalog.asset");
            ItemDefinition Gear(string name) => catalog.Items.Single(item => item.name == name);
            using var replica = new Fixture(catalog, false);
            var ids = new[] { "VigilSwordRare", "BriarShieldMythic", "VigilHelmRare", "RimeCuirassLegendary",
                "RimeGauntletRare", "VigilGreaveRare", "BriarMantleRare", "RimeBootArcane",
                "VigilRingMythic", "RimeRingArcane" }.Select(name => Gear(name).Id).ToArray();
            Check(Snapshot(replica.Equipment, 1, ids), "Receive all ten equipment slots");
            for (int i = 1; i <= EquipmentSlots.Count; i++)
            {
                var slot = (EquipmentSlot)i;
                int count = slot is EquipmentSlot.Hands or EquipmentSlot.Legs or EquipmentSlot.Shoulders or EquipmentSlot.Boots ? 2 : 1;
                Check(replica.View.VisualCount(slot) == count, "Missing arsenal part for " + slot);
                var part = replica.View.GetVisual(slot);
                var lod = part.GetComponent<LODGroup>();
                Check(lod?.lodCount == 2, "Distance mesh missing for " + slot);
                foreach (var level in lod.GetLODs())
                    Check(level.renderers.Length == (int)replica.Equipment.GetItem(slot).Rarity + 1,
                        "Wrong number of rarity layers for " + slot);
                if (i <= 2) Check(part.GetComponentInChildren<ParticleSystem>() != null, "Missing cinders on " + slot);
            }
            var quiver = Gear("RimeQuiverRare");
            Check(quiver.IsQuiver && quiver.Fits(EquipmentSlot.OffHand) && !quiver.Fits(EquipmentSlot.MainHand)
                && RelicRules.Power(quiver) == RelicPower.None, "Quiver is a secondary item, never a mirror shield");
            Check(replica.Equipment.GetModifiedStat(ItemStat.ArrowDamage, 0) == 0, "No extra quiver with shield");
            var shieldId = ids[1];
            ids[1] = quiver.Id;
            Check(!Snapshot(replica.Equipment, 2, ids), "Reject sword with quiver");
            ids[0] = null;
            Check(!Snapshot(replica.Equipment, 2, ids), "Reject quiver without bow");
            ids[0] = Gear("VigilBowLegendary").Id;
            ids[1] = shieldId;
            Check(!Snapshot(replica.Equipment, 2, ids), "Reject bow with shield");
            Check(replica.Equipment.GetItemId(EquipmentSlot.OffHand) == shieldId, "Rejected changes are atomic");
            ids[0] = Gear("BriarGreataxeArcane").Id;
            Check(!Snapshot(replica.Equipment, 2, ids), "Reject two-handed axe with shield");
            ids[1] = null;
            Check(Snapshot(replica.Equipment, 2, ids), "Accept two-handed axe alone");
            ids[0] = Gear("RimeBowCommon").Id;
            Check(Snapshot(replica.Equipment, 3, ids), "Equip common bow");
            Check(replica.View.GetVisual(EquipmentSlot.MainHand).GetComponentInChildren<ParticleSystem>() == null,
                "Common bow must not emit cinders");

            ids[1] = quiver.Id;
            Check(Snapshot(replica.Equipment, 4, ids), "Bow with a different rarity quiver");
            Check(replica.Equipment.GetModifiedStat(ItemStat.ArrowDamage, 0) == 6, "Rare quiver bonus");
            Check(replica.Equipment.HandConflict(EquipmentSlot.MainHand, null) != null, "Remove quiver before bow");
            void CheckArcher()
            {
                var bowPart = replica.View.GetVisual(EquipmentSlot.MainHand);
                var arrows = replica.View.GetVisual(EquipmentSlot.OffHand);
                Check(bowPart && bowPart.transform.parent == replica.Visual.GetSocket(CharacterSocket.LeftHand), "Left bow");
                Check(arrows && arrows.transform.parent == replica.Visual.GetSocket(CharacterSocket.RightHand), "Right quiver");
            }
            CheckArcher();
            replica.View.SetWeaponStowed(true);
            replica.View.SetWeaponStowed(false);
            CheckArcher();
            ids[0] = Gear("VigilSwordRare").Id;
            ids[1] = shieldId;
            Check(Snapshot(replica.Equipment, 5, ids), "Restore sword and shield");
            Check(replica.Equipment.GetModifiedStat(ItemStat.ArrowDamage, 0) == 0, "Unequipped quiver bonus cleared");
            Check(replica.View.GetVisual(EquipmentSlot.OffHand).transform.parent ==
                replica.Visual.GetSocket(CharacterSocket.LeftHand), "Shield restored on left");
            ids[0] = Gear("VigilBowLegendary").Id;
            ids[1] = quiver.Id;
            Check(Snapshot(replica.Equipment, 6, ids), "Switch both hands in one snapshot");
            CheckArcher();

            using var local = new Fixture(catalog, true);
            Check(local.Inventory.TryAdd(quiver) &&
                !local.Equipment.TryEquip(Find(local.Inventory, quiver.Id), EquipmentSlot.OffHand, out _) &&
                Find(local.Inventory, quiver.Id) >= 0, "Reject loose quiver without losing the item");
            foreach (string name in new[] { "VigilRingMythic", "RimeRingArcane" })
            {
                var ring = Gear(name);
                Check(local.Inventory.TryAdd(ring), "Give " + name);
                Check(local.Equipment.TryEquip(Find(local.Inventory, ring.Id), local.Equipment.PreferredSlot(ring), out _), "Equip " + name);
            }
            Check(local.Equipment.GetItemId(EquipmentSlot.Ring1) == ids[8] &&
                local.Equipment.GetItemId(EquipmentSlot.Ring2) == ids[9], "Both rings equipped");
        }

        private static IEnumerator Run(GameObject host)
        {
            var owned = new List<UnityEngine.Object>();
            Fixture local = null, replica = null;
            try
            {
                var items = new List<ItemDefinition>();
                foreach (string name in new[] { "IronSword", "Greatsword", "Spear", "Staff" })
                    items.Add(Clone("Assets/Game/Data/Items/" + name + ".asset", EquipmentSlot.MainHand, owned));
                foreach (var slot in new[] { EquipmentSlot.Head, EquipmentSlot.Chest, EquipmentSlot.Hands, EquipmentSlot.Legs })
                    items.Add(Clone("Assets/Game/Data/Items/ScoutArmor.asset", slot, owned));
                var catalog = ScriptableObject.CreateInstance<ItemCatalog>();
                owned.Add(catalog);
                var catalogData = new SerializedObject(catalog);
                var entries = catalogData.FindProperty("items"); entries.arraySize = items.Count;
                for (int i = 0; i < items.Count; i++) entries.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
                catalogData.ApplyModifiedPropertiesWithoutUndo();
                Check(catalog.TryValidate(out _), "Temporary catalog is valid");
                local = new Fixture(catalog, true);
                foreach (var item in items) Check(local.Inventory.TryAdd(item), "Add local test gear");
                foreach (var item in items.Take(4))
                {
                    Check(local.Equipment.TryEquip(Find(local.Inventory, item.Id), EquipmentSlot.MainHand, out _), "Equip " + item.Weapon.Archetype);
                    CheckParts(local, EquipmentSlot.MainHand, 1);
                    var instance = local.View.GetVisual(EquipmentSlot.MainHand);
                    var visualDefinition = local.View.Catalog.Resolve(item);
                    var expectedPrefab = visualDefinition?.Parts[0].Prefab ?? item.Weapon.WeaponPrefab;
                    Check(instance.name.StartsWith(expectedPrefab.name, StringComparison.Ordinal), "Use the resolved equipment visual");
                    local.View.SetWeaponStowed(true);
                    Check(local.View.GetVisual(EquipmentSlot.MainHand) == instance && instance.transform.parent == local.Visual.GetSocket(CharacterSocket.Back), "Move same weapon to back");
                    local.View.SetWeaponStowed(false);
                    CheckParts(local, EquipmentSlot.MainHand, 1);
                    Check(local.Equipment.TryUnequip(EquipmentSlot.MainHand, out _), "Unequip weapon");
                    Check(local.View.VisualCount(EquipmentSlot.MainHand) == 0 && !instance.activeSelf, "Unequip hides immediately");
                    yield return null;
                }
                foreach (var item in items.Skip(4))
                    Check(local.Equipment.TryEquip(Find(local.Inventory, item.Id), item.EquipmentSlot, out _), "Equip armor " + item.EquipmentSlot);
                var counts = new[] { (EquipmentSlot.Head, 1), (EquipmentSlot.Chest, 1), (EquipmentSlot.Hands, 2), (EquipmentSlot.Legs, 4) };
                foreach (var pair in counts) CheckParts(local, pair.Item1, pair.Item2);
                var head = local.View.GetVisual(EquipmentSlot.Head);
                long revision = local.Equipment.Revision;
                local.View.Refresh(); local.View.Refresh(); local.Root.GetComponent<EquipmentVisualHooks>().Refresh();
                Check(local.View.GetVisual(EquipmentSlot.Head) == head && local.Equipment.Revision == revision, "Idempotent refresh and unchanged equipment state");
                local.Visual.Apply(new CharacterVisualState { Dead = true, ActionSpeed = 1 }, .1f);
                yield return new WaitForSeconds(.6f);
                foreach (var pair in counts) CheckParts(local, pair.Item1, pair.Item2);
                Check(local.View.GetVisual(EquipmentSlot.Head) == head && local.Equipment.Revision == revision, "Death pose retains mounted gear without authority mutation");
                local.Visual.Apply(new CharacterVisualState { ActionSpeed = 1 }, .1f);
                local.View.enabled = false;
                Check(!head.activeSelf && local.View.VisualCount(EquipmentSlot.Head) == 0, "Disable clears owned parts");
                local.View.enabled = true;
                foreach (var pair in counts) CheckParts(local, pair.Item1, pair.Item2);
                yield return null;

                replica = new Fixture(catalog, false);
                var ids = new string[EquipmentSlots.Count];
                ids[0] = items[0].Id;
                foreach (var item in items.Skip(4)) ids[(int)item.EquipmentSlot - 1] = item.Id;
                replica.View.enabled = false;
                Check(Snapshot(replica.Equipment, 1, ids), "Apply public equipment snapshot on non-authority replica");
                replica.View.enabled = true; // Late subscriber/recreated presentation queries the complete state.
                foreach (var pair in counts) CheckParts(replica, pair.Item1, pair.Item2);
                CheckParts(replica, EquipmentSlot.MainHand, 1);
                var remoteHead = replica.View.GetVisual(EquipmentSlot.Head);
                Check(!Snapshot(replica.Equipment, 1, ids), "Repeated snapshot revision rejected");
                Check(replica.View.GetVisual(EquipmentSlot.Head) == remoteHead, "Repeated replica snapshot keeps same instance");
                Check(!replica.Equipment.TryUnequip(EquipmentSlot.Head, out _), "Replica cannot mutate authoritative equipment");
                long remoteRevision = 1;
                foreach (var item in items.Take(4))
                {
                    ids[0] = item.Id;
                    Check(Snapshot(replica.Equipment, ++remoteRevision, ids), "Replicated weapon change");
                    CheckParts(replica, EquipmentSlot.MainHand, 1);
                    Check(replica.View.GetVisual(EquipmentSlot.Head) == remoteHead, "Weapon change does not respawn armor");
                }
                replica.Root.SetActive(false);
                replica.Root.SetActive(true); // Lifecycle reconstruction, not a claimed real network reconnect.
                foreach (var pair in counts) CheckParts(replica, pair.Item1, pair.Item2);
                Check(Snapshot(replica.Equipment, ++remoteRevision, new string[EquipmentSlots.Count]), "Replicated unequip snapshot");
                for (int i = 1; i <= EquipmentSlots.Count; i++) Check(replica.View.VisualCount((EquipmentSlot)i) == 0, "Replica clears all removed slots");
                foreach (var item in items.Skip(4)) Check(local.Equipment.TryUnequip(item.EquipmentSlot, out _), "Unequip each armor slot");
                foreach (var pair in counts) Check(local.View.VisualCount(pair.Item1) == 0, "Armor visual removed on unequip");
                var unsafePrefab = new GameObject("Unsafe equipment test");
                owned.Add(unsafePrefab);
                unsafePrefab.AddComponent<MeshRenderer>();
                unsafePrefab.AddComponent<Camera>().enabled = false;
                Check(!EquipmentVisualSafety.CanSpawn(unsafePrefab, out _), "Reject non-presentation prefab before instantiation");
                CheckArsenal();
                Status = "PASS ten equipment slots, both rings, LODs, cinders and shield conflicts, local four weapons/four armor slots, mounts, stow, idempotence, unequip, death pose, enable/recreation and trusted snapshot replica. Actual Fusion respawn/reconnect/remote sessions still pending.";
                Debug.Log("[M58 Validation] " + Status);
            }
            finally
            {
                local?.Dispose(); replica?.Dispose();
                foreach (var value in owned) if (value != null) UnityEngine.Object.Destroy(value);
                if (Status == "RUNNING") Status = "FAILED; see Console";
                UnityEngine.Object.Destroy(host);
            }
        }
    }
}
