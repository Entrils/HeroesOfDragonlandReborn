using System;
using UnityEngine;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Skills;

namespace HeroesOfDragonland.Stats
{
    [DisallowMultipleComponent]
    public sealed class CharacterStats : MonoBehaviour
    {
        [SerializeField] private CharacterStatsConfig configuration;
        private ResourcePool health;
        private ResourcePool stamina;
        private ResourcePool mana;
        private CharacterAttributes attributes;
        private Equipment standaloneGear;
        private SessionSkills skills;
        public bool CanMutate => GetComponent<ICharacterStatsAuthority>()?.CanMutateStats ?? true;
        public bool UsesNetworkClock => GetComponent<ICharacterStatsAuthority>() != null;

        // Changed events provide (current, maximum). Read properties for initial UI state.
        public event Action<float, float> HealthChanged;
        public event Action<float, float> StaminaChanged;
        public event Action<float, float> ManaChanged;
        public event Action Died;
        internal GameObject FatalSource { get; private set; }

        public float CurrentHealth { get { EnsureInitialized(); return health.Current; } }
        public float MaxHealth { get { EnsureInitialized(); return health.Maximum; } }
        public float CurrentStamina { get { EnsureInitialized(); return stamina.Current; } }
        public float MaxStamina { get { EnsureInitialized(); return stamina.Maximum; } }
        public float CurrentMana { get { EnsureInitialized(); return mana.Current; } }
        public float MaxMana { get { EnsureInitialized(); return mana.Maximum; } }
        public float StaggerResistance => configuration != null ? configuration.StaggerResistance : 50f;
        public float MaxPoise => (configuration != null ? configuration.Poise : 50f) + SkillBonus(SkillEffect.Poise);
        public float PoiseRegenDelay => configuration != null ? configuration.PoiseRegenDelay : 2f;
        public float PoiseRegenPerSecond => configuration != null ? configuration.PoiseRegenPerSecond : 20f;
        public bool IsDead => CurrentHealth <= 0f;

        private void Awake() => EnsureInitialized();

        private void OnEnable()
        {
            attributes = GetComponent<CharacterAttributes>();
            skills = GetComponent<SessionSkills>();
            if (skills != null) skills.RanksChanged += RefreshMaximums;
            if (attributes != null) attributes.Changed += RefreshMaximums;
            standaloneGear = attributes == null ? GetComponent<Equipment>() : null;
            if (standaloneGear != null) standaloneGear.Changed += GearChanged;
            RefreshMaximums();
        }
        private void OnDisable()
        {
            if (attributes != null) attributes.Changed -= RefreshMaximums;
            if (standaloneGear != null) standaloneGear.Changed -= GearChanged;
            if (skills != null) skills.RanksChanged -= RefreshMaximums;
        }
        private void GearChanged(EquipmentSlot slot, string previous, string current) => RefreshMaximums();

        private float CalculateMaximum(ItemStat stat, float baseline)
        {
            var source = GetComponent<CharacterAttributes>();
            float maximum = source != null ? source.CalculateResourceMaximum(stat, baseline)
                : GetComponent<Equipment>()?.GetModifiedStat(stat, baseline) ?? baseline;
            return maximum + (stat switch
            {
                ItemStat.MaxHealth => SkillBonus(SkillEffect.Health),
                ItemStat.MaxStamina => SkillBonus(SkillEffect.Stamina),
                ItemStat.MaxMana => SkillBonus(SkillEffect.Mana),
                _ => 0f
            });
        }
        internal float SkillBonus(SkillEffect effect) => skills != null ? skills.GetBonus(effect) : 0f;
        internal float SkillCostMultiplier(SkillEffect effect) => skills != null ? skills.CostMultiplier(effect) : 1f;

        private float spawnHealthScale = 1;
        private float BaseHealth => Mathf.Max(1f, (configuration != null ? configuration.MaxHealth : 100f) * spawnHealthScale);

        private void RefreshMaximums()
        {
            if (!CanMutate) return;
            EnsureInitialized();
            float hp = CalculateMaximum(ItemStat.MaxHealth, BaseHealth);
            float sp = CalculateMaximum(ItemStat.MaxStamina, configuration != null ? configuration.MaxStamina : 100f);
            float mp = CalculateMaximum(ItemStat.MaxMana, configuration != null ? configuration.MaxMana : 100f);
            bool h = health.Maximum != hp, s = stamina.Maximum != sp, m = mana.Maximum != mp;
            health.SetMaximum(hp); stamina.SetMaximum(sp); mana.SetMaximum(mp);
            if (h) HealthChanged?.Invoke(health.Current, health.Maximum);
            if (s) StaminaChanged?.Invoke(stamina.Current, stamina.Maximum);
            if (m) ManaChanged?.Invoke(mana.Current, mana.Maximum);
        }

        // Explicit spawn initialization for data-driven actors. This resets resources;
        // never call it for an ordinary equipment change or during combat.
        public void ConfigureForSpawn(CharacterStatsConfig config) => ConfigureForSpawn(config, 1);

        internal void ConfigureForSpawn(CharacterStatsConfig config, float healthScale)
        {
            if (!CanMutate) return;
            configuration = config;
            spawnHealthScale = healthScale;
            health = null;
            stamina = null;
            mana = null;
            ResetToFull();
        }

        private void EnsureInitialized()
        {
            if (health != null) return;
            // Defaults allow the component to work on any actor without a required asset.
            health = new ResourcePool(CalculateMaximum(ItemStat.MaxHealth, BaseHealth));
            stamina = new ResourcePool(CalculateMaximum(ItemStat.MaxStamina, configuration != null ? configuration.MaxStamina : 100f),
                configuration != null ? configuration.StaminaRegenPerSecond : 20f,
                configuration != null ? configuration.StaminaRegenDelay : 1f);
            mana = new ResourcePool(CalculateMaximum(ItemStat.MaxMana, configuration != null ? configuration.MaxMana : 100f),
                configuration != null ? configuration.ManaRegenPerSecond : 5f,
                configuration != null ? configuration.ManaRegenDelay : 2f);
        }

        public float ApplyDamage(float amount) => ApplyDamage(amount, null, null);

        internal float ApplyDamage(float amount, GameObject source, string action,
            HeroesOfDragonland.Combat.ImpactWeapon weapon = HeroesOfDragonland.Combat.ImpactWeapon.Unarmed, bool execute = false)
        {
            if (!CanMutate || IsDead) return 0f;
            foreach (var provider in GetComponents<HeroesOfDragonland.Combat.IInvulnerabilityProvider>())
                if (provider.IsInvulnerable) return 0f;
            if (amount <= 0 || float.IsNaN(amount) || float.IsInfinity(amount)) return 0f;
            var gear = GetComponent<Equipment>();
            if (gear != null) amount = weapon == HeroesOfDragonland.Combat.ImpactWeapon.Magic
                ? amount * 100f / (100f + gear.MagicalDefense) : gear.ReducePhysicalDamage(amount);
            amount *= SkillCostMultiplier(SkillEffect.Defense);
            amount = GetComponent<HeroesOfDragonland.Abilities.AbilityCaster>()?.Absorb(amount) ?? amount;
            // A confirmed execution consumes only remaining health. Fully absorbed hits still do nothing.
            if (execute && amount > 0 && float.IsFinite(amount)) amount = health.Current;
            float removed = health.Remove(amount);
            if (removed <= 0f) return 0f;
            if (TryGetComponent<NetworkTestPlayer>(out var participant))
                MatchSessionData.Credit(participant.Object, new MatchStatistics { DamageTaken = removed });
            bool died = health.Current == 0f;
            if (died) FatalSource = source;
            if (TryGetComponent<Fusion.NetworkObject>(out var victim) && victim.IsValid && victim.HasStateAuthority)
                NetworkMatchPacing.MatchFor(victim.Runner)?.RecordCombatDamage(victim, source, action, removed, died, weapon);
            // Commit death before health/UI observers can issue another combat action.
            // One failing listener must not prevent objective/death listeners running.
            if (died && Died != null)
                foreach (Action handler in Died.GetInvocationList())
                    try { handler(); } catch (Exception exception) { Debug.LogException(exception, this); }
            HealthChanged?.Invoke(health.Current, health.Maximum);
            return removed;
        }

        // Healing does not revive. ResetToFull is the explicit spawn/reset operation.
        public float Heal(float amount)
        {
            if (!CanMutate || IsDead) return 0f;
            float restored = health.Restore(amount);
            if (restored > 0f) HealthChanged?.Invoke(health.Current, health.Maximum);
            return restored;
        }

        public bool TrySpendStamina(float amount)
        {
            if (!CanMutate || IsDead) return false;
            float before = stamina.Current;
            bool success = stamina.TrySpend(amount);
            if (stamina.Current != before) StaminaChanged?.Invoke(stamina.Current, stamina.Maximum);
            return success;
        }

        public bool TrySpendMana(float amount)
        {
            if (!CanMutate || IsDead) return false;
            float before = mana.Current;
            bool success = mana.TrySpend(amount);
            if (mana.Current != before) ManaChanged?.Invoke(mana.Current, mana.Maximum);
            return success;
        }

        public float RestoreStamina(float amount)
        {
            EnsureInitialized();
            return RestoreResource(stamina, amount, StaminaChanged);
        }

        public float RestoreMana(float amount)
        {
            EnsureInitialized();
            return RestoreResource(mana, amount, ManaChanged);
        }

        private float RestoreResource(ResourcePool pool, float amount, Action<float, float> changed)
        {
            if (!CanMutate || IsDead) return 0f;
            float restored = pool.Restore(amount);
            if (restored > 0f) changed?.Invoke(pool.Current, pool.Maximum);
            return restored;
        }

        private void Update() { if (!UsesNetworkClock) TickRegeneration(Time.deltaTime); }

        // Uses scaled game time. Do not call manually while automatic Update is running.
        public void TickRegeneration(float deltaTime)
        {
            if (!CanMutate || IsDead || deltaTime <= 0 || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;
            float oldStamina = stamina.Current;
            float oldMana = mana.Current;
            GetComponent<HeroesOfDragonland.Combat.CombatDefense>()?.Tick(deltaTime);
            GetComponent<HeroesOfDragonland.Combat.DamageReceiver>()?.TickRelics(deltaTime);
            if (IsDead) return;
            stamina.Tick(deltaTime);
            mana.Tick(deltaTime);
            if (stamina.Current != oldStamina) StaminaChanged?.Invoke(stamina.Current, stamina.Maximum);
            if (mana.Current != oldMana) ManaChanged?.Invoke(mana.Current, mana.Maximum);
        }

        public void ResetToFull()
        {
            if (!CanMutate) return;
            EnsureInitialized();
            health.ResetToFull();
            FatalSource = null;
            stamina.ResetToFull();
            mana.ResetToFull();
            GetComponent<HeroesOfDragonland.Combat.DamageReceiver>()?.ResetRelics();
            GetComponent<HeroesOfDragonland.Combat.CharacterPoise>()?.ResetForSpawn();
            HealthChanged?.Invoke(health.Current, health.Maximum);
            StaminaChanged?.Invoke(stamina.Current, stamina.Maximum);
            ManaChanged?.Invoke(mana.Current, mana.Maximum);
        }

        public void RestoreForRespawn(HeroesOfDragonland.Multiplayer.RespawnResourcePolicy manaPolicy,
            HeroesOfDragonland.Multiplayer.RespawnResourcePolicy staminaPolicy)
        {
            if (!CanMutate || !IsDead) return;
            RestoreResource(mana, manaPolicy);
            RestoreResource(stamina, staminaPolicy);
            health.ResetToFull();
            FatalSource = null;
            GetComponent<HeroesOfDragonland.Combat.DamageReceiver>()?.ResetRelics();
            GetComponent<HeroesOfDragonland.Combat.CharacterPoise>()?.ResetForSpawn();
            HealthChanged?.Invoke(health.Current, health.Maximum);
            StaminaChanged?.Invoke(stamina.Current, stamina.Maximum);
            ManaChanged?.Invoke(mana.Current, mana.Maximum);
        }
        private static void RestoreResource(ResourcePool pool, HeroesOfDragonland.Multiplayer.RespawnResourcePolicy policy)
        {
            if (policy == HeroesOfDragonland.Multiplayer.RespawnResourcePolicy.Preserve) return;
            pool.ResetToFull();
            if (policy == HeroesOfDragonland.Multiplayer.RespawnResourcePolicy.Empty) pool.Remove(pool.Maximum);
        }

        // Passive replica hydration never emits Died or executes damage/reward logic.
        // The authoritative instance rejects this path, even if called locally.
        internal void ApplyReplicatedHealth(float current, float maximum)
        {
            if (!UsesNetworkClock || CanMutate) return;
            EnsureInitialized();
            if (health.ApplySnapshot(current, maximum)) HealthChanged?.Invoke(current, maximum);
        }

        internal void ApplyReplicatedResources(float sp, float maxSp, float mp, float maxMp)
        {
            if (!UsesNetworkClock || CanMutate) return;
            EnsureInitialized();
            if (stamina.ApplySnapshot(sp, maxSp)) StaminaChanged?.Invoke(sp, maxSp);
            if (mana.ApplySnapshot(mp, maxMp)) ManaChanged?.Invoke(mp, maxMp);
        }
    }
}
