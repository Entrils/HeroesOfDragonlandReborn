using System;
using System.Collections.Generic;
using UnityEngine;

namespace HeroesOfDragonland.Items
{
    [CreateAssetMenu(menuName = "Heroes of Dragonland/Item Definition")]
    public sealed class ItemDefinition : ScriptableObject
    {
        [Tooltip("Stable identity assigned from the asset GUID by the editor importer. Preserve the .meta file.")]
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField, TextArea] private string description;
        [SerializeField] private Sprite icon;
        [SerializeField] private ItemCategory category;
        [SerializeField] private ItemRarity rarity;
        [SerializeField] private EquipmentSlot equipmentSlot;
        [SerializeField] private bool isQuiver;
        public bool IsQuiver => isQuiver;
        [SerializeField, Min(1)] private int maximumStackSize = 1;
        [SerializeField, Min(0)] private int value;
        [SerializeField] private EquipmentRequirement[] equipmentRequirements = Array.Empty<EquipmentRequirement>();
        [SerializeField] private ItemStatModifier[] statModifiers = Array.Empty<ItemStatModifier>();

        [SerializeField, Min(0f)] private float weight;
        public float Weight => weight;

        [SerializeField] private WeaponDefinition weapon;
        public WeaponDefinition Weapon => weapon;
        [SerializeField] private ConsumableDefinition consumable;
        public ConsumableDefinition Consumable => consumable;
        [SerializeField] private DeployableDefinition deployable;
        public DeployableDefinition Deployable => deployable;

        public string Id => id;
        public int Enchantment { get; private set; }
        public string BaseId { get; private set; }

        internal ItemDefinition EnchantedCopy(int roll)
        {
            var copy = Instantiate(this);
            copy.hideFlags = HideFlags.HideAndDontSave;
            copy.name = name;
            copy.BaseId = id;
            copy.id = RelicRules.VariantId(id, roll);
            copy.Enchantment = roll;
            Array.Resize(ref copy.statModifiers, (copy.statModifiers?.Length ?? 0) + 1);
            copy.statModifiers[copy.statModifiers.Length - 1] = RelicRules.Enchantment(roll, rarity);
            return copy;
        }
        public string DisplayName => displayName;
        public string Description => description;
        public Sprite Icon => icon;
        [SerializeField] private string arsenalModel;
        [SerializeField] private int arsenalTile;
        public string ArsenalModel => arsenalModel;
        public bool IsArsenal => !string.IsNullOrEmpty(arsenalModel);
        [SerializeField] private ItemDefinition[] companionQuivers = Array.Empty<ItemDefinition>();
        public bool IsBow => weapon != null && weapon.Archetype == WeaponArchetype.Bow;
        public ItemDefinition QuiverAt(int tier) => companionQuivers != null && tier >= 0 &&
            tier < companionQuivers.Length ? companionQuivers[tier] : null;
        public string ArsenalAtlas => IsQuiver ? "Dragonland/ArsenalQuivers" :
            "Dragonland/Arsenal" + (equipmentSlot is EquipmentSlot.MainHand or EquipmentSlot.OffHand ? "Arms" : "Mail") + rarity;
        public int ArsenalOrder => arsenalTile / 7;
        public int IconColumns => IsQuiver ? 6 : 7;
        public int IconCell => IsQuiver ? ArsenalOrder * 6 + (int)rarity : arsenalTile;
        public bool Fits(EquipmentSlot slot) => slot == equipmentSlot ||
            (equipmentSlot == EquipmentSlot.Ring1 && slot == EquipmentSlot.Ring2);
        public bool TwoHanded => weapon != null && weapon.Archetype is WeaponArchetype.Greatsword
            or WeaponArchetype.Greataxe or WeaponArchetype.Staff;
        public ItemCategory Category => category;
        public ItemRarity Rarity => rarity;
        public EquipmentSlot EquipmentSlot => equipmentSlot;
        public int MaximumStackSize => maximumStackSize;
        public int Value => value;
        public IReadOnlyList<EquipmentRequirement> EquipmentRequirements
        {
            get
            {
                var merged = new List<EquipmentRequirement>(equipmentRequirements ?? Array.Empty<EquipmentRequirement>());
                if (weapon != null) foreach (var requirement in weapon.StatRequirements)
                {
                    int index = merged.FindIndex(value => value.Stat == requirement.Stat);
                    if (index < 0) merged.Add(requirement);
                    else if (requirement.MinimumValue > merged[index].MinimumValue) merged[index] = requirement;
                }
                return merged.AsReadOnly();
            }
        }
        public IReadOnlyList<ItemStatModifier> StatModifiers => Array.AsReadOnly(statModifiers ?? Array.Empty<ItemStatModifier>());

        public bool TryValidate(out string error)
        {
            if (!Guid.TryParseExact(id, "N", out _)) error = "ID must be a 32-character GUID.";
            else if (string.IsNullOrWhiteSpace(displayName)) error = "Display name is required.";
            else if (!Enum.IsDefined(typeof(ItemCategory), category)) error = "Unknown category.";
            else if (!Enum.IsDefined(typeof(ItemRarity), rarity)) error = "Unknown rarity.";
            else if (!Enum.IsDefined(typeof(EquipmentSlot), equipmentSlot)) error = "Unknown equipment slot.";
            else if (IsQuiver && (equipmentSlot != EquipmentSlot.OffHand || weapon != null))
                error = "Quivers belong in the off hand.";
            else if (IsBow && equipmentSlot != EquipmentSlot.MainHand) error = "Bows must be primary weapons.";
            else if (equipmentSlot != EquipmentSlot.None && category != ItemCategory.Weapon && category != ItemCategory.Armor)
                error = "Only weapons and armor can have equipment slots.";
            else if (category == ItemCategory.Weapon && (weapon == null || !weapon.TryValidate(out _)))
                error = "Weapon item requires a valid WeaponDefinition.";
            else if (category != ItemCategory.Weapon && weapon != null) error = "Only weapon items may reference a weapon definition.";
            else if (category == ItemCategory.Consumable && (consumable == null || !consumable.IsValid))
                error = "Consumable item requires a valid ConsumableDefinition.";
            else if (category != ItemCategory.Consumable && consumable != null) error = "Only consumable items may reference a consumable definition.";
            else if (category == ItemCategory.Deployable && (deployable == null || !deployable.IsValid))
                error = "Deployable item requires a valid DeployableDefinition.";
            else if (category != ItemCategory.Deployable && deployable != null)
                error = "Only deployable items may reference a deployable definition.";
            else if (float.IsNaN(weight) || float.IsInfinity(weight) || weight < 0) error = "Weight must be finite and nonnegative.";
            else if (maximumStackSize < 1 || value < 0) error = "Stack size must be positive and value nonnegative.";
            else
            {
                foreach (var requirement in equipmentRequirements ?? Array.Empty<EquipmentRequirement>())
                    if (!requirement.IsValid) { error = "Invalid equipment requirement."; return false; }
                foreach (var modifier in StatModifiers)
                    if (!modifier.IsValid) { error = "Invalid stat modifier."; return false; }
                error = null;
                return true;
            }
            return false;
        }
    }
}
