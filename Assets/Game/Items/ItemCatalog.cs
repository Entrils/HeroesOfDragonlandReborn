using System;
using System.Collections.Generic;
using UnityEngine;

namespace HeroesOfDragonland.Items
{
    [CreateAssetMenu(menuName = "Heroes of Dragonland/Item Catalog")]
    public sealed class ItemCatalog : ScriptableObject
    {
        [SerializeField] private ItemDefinition[] items = Array.Empty<ItemDefinition>();
        [Tooltip("Shared cooldown in seconds between different potion effects. Zero disables it.")]
        [SerializeField, Range(0, 300)] private float globalPotionCooldown = 0.75f;
        public float GlobalPotionCooldown => globalPotionCooldown;
        public IReadOnlyList<ItemDefinition> Items => Array.AsReadOnly(items ?? Array.Empty<ItemDefinition>());

        private Dictionary<string, ItemDefinition> byId;
        private Dictionary<string, (ItemDefinition template, int roll)> variants;
        private readonly List<ItemDefinition> generated = new();
        private void OnDisable()
        {
            foreach (var item in generated)
            {
                if (!item) continue;
                if (Application.isPlaying) Destroy(item);
                else DestroyImmediate(item);
            }
            generated.Clear();
            byId = null;
            variants = null;
        }
        private void OnValidate() => byId = null;
        private void OnEnable() => byId = null;

        private bool indexValid;
        private bool BuildIndex()
        {
            if (byId != null) return indexValid;
            bool valid = true;
            byId = new Dictionary<string, ItemDefinition>(StringComparer.Ordinal);
            variants = new Dictionary<string, (ItemDefinition, int)>(StringComparer.Ordinal);
            foreach (var item in Items)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Id)) continue;
                if (!byId.TryAdd(item.Id, item)) { byId[item.Id] = null; valid = false; }
                if (!RelicRules.CanEnchant(item) || !Guid.TryParseExact(item.Id, "N", out _)) continue;
                for (int i = 1; i <= RelicRules.EnchantmentCount; i++)
                {
                    string key = RelicRules.VariantId(item.Id, i);
                    if (!variants.TryAdd(key, (item, i))) { byId[key] = null; valid = false; }
                }
            }
            foreach (var key in variants.Keys)
                if (byId.ContainsKey(key)) { byId[key] = null; valid = false; }
            return indexValid = valid;
        }

        // Resolve an ID received from a save/network payload against local content.
        // Unknown or ambiguous IDs fail closed; array order is never identity.
        public bool TryGet(string id, out ItemDefinition definition)
        {
            definition = null;
            if (string.IsNullOrWhiteSpace(id)) return false;
            if (byId == null) BuildIndex();
            if (byId.TryGetValue(id, out definition)) return definition != null && definition.Id == id;
            if (!variants.TryGetValue(id, out var variant) || !variant.template) return false;
            definition = variant.template.EnchantedCopy(variant.roll);
            generated.Add(definition);
            byId[id] = definition;
            return true;
        }

        public bool TryValidate(out string error)
        {
            if (!(globalPotionCooldown >= 0 && globalPotionCooldown <= 300))
            { error = "Global potion cooldown must be between 0 and 300 seconds."; return false; }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in Items)
            {
                if (item == null) { error = "Catalog contains a missing item."; return false; }
                if (!item.TryValidate(out error)) { error = item.name + ": " + error; return false; }
                if (!ids.Add(item.Id)) { error = "Duplicate item ID: " + item.Id; return false; }
            }
            if (!BuildIndex()) { error = "An enchantment ID collides with another catalog entry."; return false; }
            error = null;
            return true;
        }
    }
}
