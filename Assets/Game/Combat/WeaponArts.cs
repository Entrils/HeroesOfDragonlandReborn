using System.Collections.Generic;
using HeroesOfDragonland.Abilities;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Stats;
using UnityEngine;

namespace HeroesOfDragonland.Combat
{
    // Advanced by the server's AfterTick or by the training controller, never by a replica.
    [DisallowMultipleComponent]
    internal sealed class WeaponArts : MonoBehaviour, IMeleeImpactSource
    {
        private Equipment gear;
        private CharacterStats stats;
        private NetworkPlayerCombat network;
        private readonly WeaponArtArea area = new();
        private readonly HashSet<DamageReceiver> hit = new();
        private ItemDefinition item;
        private int pulse;
        private bool rimeRecovered;
        private float power, damage, mainCooldown, shieldCooldown;
        internal WeaponArtRules Rules { get; private set; }
        internal Vector3 Center { get; private set; }
        internal Vector3 Facing { get; private set; }
        internal float Elapsed { get; private set; }
        internal bool Busy => Rules.Art != WeaponArt.None;
        internal bool Resolving { get; private set; }
        internal float Movement => Rules.Art == WeaponArt.Whirlwind ? .38f : Busy ? 0 : 1;
        internal Vector3 Step(float dt) => Facing * (Rules.Dash(Elapsed + dt) - Rules.Dash(Elapsed));
        public bool IsResolvingMeleeHit => Resolving && Busy && !Rules.Ranged;
        public float PoiseDamage => Rules.Art == WeaponArt.Bastion ? 0 : Rules.Art == WeaponArt.Earthsplitter ? 40 : 14;
        public Vector3 ImpactOrigin => BowShot.Origin(transform);

        internal static WeaponArts Attach(GameObject actor)
        {
            if (!actor.TryGetComponent<WeaponArts>(out var arts)) arts = actor.AddComponent<WeaponArts>();
            if (!actor.TryGetComponent<Presentation.WeaponArtPresentation>(out _))
                actor.AddComponent<Presentation.WeaponArtPresentation>();
            return arts;
        }

        private void Awake()
        {
            gear = GetComponent<Equipment>();
            stats = GetComponent<CharacterStats>();
            network = GetComponent<NetworkPlayerCombat>();
        }

        private void OnEnable() { if (stats) stats.Died += Cancel; }
        private void OnDisable()
        {
            if (stats) stats.Died -= Cancel;
            Cancel();
        }

        internal static WeaponArtRules Describe(ItemDefinition source)
        {
            if (!source || source.IsQuiver) return default;
            var art = source.EquipmentSlot == EquipmentSlot.OffHand ? WeaponArt.Bastion : source.Weapon?.Archetype switch
            {
                WeaponArchetype.Sword => WeaponArt.BladeDance,
                WeaponArchetype.Spear => WeaponArt.Impale,
                WeaponArchetype.Greatsword => WeaponArt.Earthsplitter,
                WeaponArchetype.Greataxe => WeaponArt.Whirlwind,
                WeaponArchetype.Bow => WeaponArt.ArrowRain,
                WeaponArchetype.Staff => WeaponArt.Abyss,
                _ => WeaponArt.None
            };
            return WeaponArtRules.For(art, source.Rarity);
        }

        private ItemDefinition Held(bool shield) => gear == null || (shield && gear.EquippedWeapon != null
            && gear.EquippedWeapon.Archetype == WeaponArchetype.Bow) ? null :
            gear.GetItem(shield ? EquipmentSlot.OffHand : EquipmentSlot.MainHand);

        internal WeaponArtRules Equipped(bool shield) => Describe(Held(shield));
        internal bool Affordable(WeaponArtRules rules) => stats && !stats.IsDead &&
            (rules.Mana ? stats.CurrentMana : stats.CurrentStamina) >= rules.Cost;

        internal float Remaining(bool shield) => network != null ? network.ArtRemaining(shield)
            : shield ? shieldCooldown : mainCooldown;

        internal bool TryStart(bool shield, Vector3 facing, Vector3 aim)
        {
            if (!isActiveAndEnabled || Busy || !stats || !stats.CanMutate || stats.IsDead || !gear
                || Remaining(shield) > 0 || !gear.CanUseEquippedWeapon(out _)
                || GetComponent<CombatDefense>() is { ActionsBlocked: true }
                || GetComponent<MeleeAttack>() is { IsBusy: true }
                || GetComponent<AbilityCaster>() is { IsCasting: true }) return false;
            var source = Held(shield);
            var rules = Describe(source);
            if (rules.Art == WeaponArt.None || !Affordable(rules)) return false;
            Vector3 origin = ImpactOrigin;
            facing = Vector3.ProjectOnPlane(facing, Vector3.up).normalized;
            if (facing == Vector3.zero) facing = transform.forward;
            Vector3 center = origin;
            if (rules.Ranged)
            {
                if (!NetworkPlayerCombat.ValidBowIntent(aim)) return false;
                if (aim == Vector3.zero) aim = facing;
                center = area.Aim(transform, origin, aim.normalized, rules.Range);
                var flat = Vector3.ProjectOnPlane(center - origin, Vector3.up);
                if (flat.sqrMagnitude > .01f) facing = flat.normalized;
            }
            if (!(rules.Mana ? stats.TrySpendMana(rules.Cost) : stats.TrySpendStamina(rules.Cost))) return false;
            item = source;
            Facing = facing;
            Center = center;
            Rules = rules;
            Elapsed = 0;
            pulse = 0;
            rimeRecovered = false;
            power = shield ? 12 + gear.PhysicalDefense * .35f :
                gear.GetModifiedStat(ItemStat.AttackDamage, source.Weapon.BaseDamage);
            if (rules.Art == WeaponArt.ArrowRain) power += gear.GetModifiedStat(ItemStat.ArrowDamage, 0);
            damage = Mathf.Max(1, power * rules.Damage);
            if (network != null) network.PublishArt(this, source.Rarity, shield);
            else if (shield) shieldCooldown = rules.Cooldown;
            else mainCooldown = rules.Cooldown;
            return true;
        }

        internal void Tick(float dt)
        {
            mainCooldown = Mathf.Max(0, mainCooldown - dt);
            shieldCooldown = Mathf.Max(0, shieldCooldown - dt);
            if (!Busy) return;
            if (stats.IsDead || !stats.CanMutate || item != Held(Rules.Art == WeaponArt.Bastion))
            { Cancel(); return; }
            Elapsed += dt;
            while (Busy && pulse < Rules.Pulses && Elapsed >= Rules.At(pulse))
            {
                // Earthsplitter is one expanding front. Each other pulse can hit again.
                if (Rules.Art != WeaponArt.Earthsplitter) hit.Clear();
                area.Resolve(this, ++pulse, hit);
            }
            if (Busy && Elapsed >= Rules.Duration) Cancel();
        }

        // Called only for direct, unblocked damage. All victims and pulses share one refund.
        internal bool TryClaimRimeRecovery()
        {
            if (!Resolving) return true;
            if (rimeRecovered) return false;
            rimeRecovered = true;
            return true;
        }

        internal void Strike(DamageReceiver victim, Vector3 point)
        {
            var rules = Rules;
            ImpactWeapon kind = rules.Art switch
            {
                WeaponArt.ArrowRain => ImpactWeapon.Bow,
                WeaponArt.Abyss => ImpactWeapon.Magic,
                WeaponArt.Impale => ImpactWeapon.Spear,
                WeaponArt.Whirlwind or WeaponArt.Earthsplitter => ImpactWeapon.Greatsword,
                WeaponArt.Bastion => ImpactWeapon.Unarmed,
                _ => ImpactWeapon.Sword
            };
            var defense = victim.GetComponent<CombatDefense>();
            bool blocked = defense && defense.IsBlocking;
            var direction = rules.Art == WeaponArt.ArrowRain ? Vector3.down :
                (point - (rules.Ranged ? Center : ImpactOrigin)).normalized;
            var contact = new DamageImpact(kind, point, direction, rules.Art is WeaponArt.Earthsplitter or WeaponArt.Bastion,
                pulse == 1 || rules.Art == WeaponArt.Earthsplitter ? item : null,
                rules.Art == WeaponArt.Whirlwind ? ContactFlags.Greataxe : ContactFlags.None, power);
            float applied;
            Resolving = true;
            try { applied = victim.TakeDamage(damage, gameObject, rules.Art.ToString(), contact); }
            finally { Resolving = false; }
            if (blocked || !Busy || applied <= 0 || !victim || !victim.IsAlive || stats.IsDead) return;
            if (rules.Art == WeaponArt.Whirlwind) victim.Bleed(gameObject, damage * .17f);
            if (victim.GetComponent<AI.BossEncounter>() != null) return;
            if (rules.Art == WeaponArt.Bastion) defense?.Stun(.85f + rules.Rank * .2f);
            if (rules.Art == WeaponArt.Abyss) WeaponArtArea.Pull(victim, Center, .72f + rules.Rank * .12f);
        }

        public void InterruptByParry(float duration)
        {
            if (IsResolvingMeleeHit && stats.CanMutate) GetComponent<CombatDefense>()?.OnParried(duration);
        }

        internal void Cancel()
        {
            if (!Busy) return;
            Rules = default;
            hit.Clear();
            item = null;
            if (network != null) network.EndArt();
        }
    }
}
