using System;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.Skills;
using HeroesOfDragonland.Stats;
using UnityEngine;

namespace HeroesOfDragonland.InventorySystem
{
    // Local simulation only. Network avatars retain their server-owned timers.
    [DisallowMultipleComponent]
    public sealed class LocalConsumables : MonoBehaviour
    {
        private readonly float[] cooldowns = new float[(int)ConsumableEffect.TowerScroll + 1];
        private readonly float[] until = new float[(int)ConsumableEffect.TowerScroll + 1];
        private readonly float[] bonus = new float[(int)ConsumableEffect.TowerScroll + 1];
        private float global, previousHealth;
        private TimedRestoration bandage, regen;
        private CharacterStats stats;
        private Inventory bag;
        internal LocalTactics Tactics { get; private set; }
        private float Active(ConsumableEffect effect) => Time.time < until[(int)effect] ? bonus[(int)effect] : 0;
        internal float Incoming => 1 - Active(ConsumableEffect.Defense);
        internal float Outgoing => 1 + Active(ConsumableEffect.Damage) + Tactics.Banner;
        internal float Run => 1 + Active(ConsumableEffect.Haste);
        internal float Fury => Active(ConsumableEffect.Fury);
        internal float Poise => 1 - Active(ConsumableEffect.StoneSkin);

        private void Awake()
        {
            bag = GetComponent<Inventory>();
            stats = GetComponent<CharacterStats>();
            Tactics = new LocalTactics(bag, stats);
            stats.HealthChanged += OnHealth;
        }

        private void OnDestroy() { if (stats) stats.HealthChanged -= OnHealth; Tactics?.Clear(); }
        private void OnHealth(float current, float maximum)
        {
            if (current < previousHealth) bandage = default;
            previousHealth = current;
        }

        private void Update()
        {
            Tactics.Tick();
            if ((!regen.Active && !bandage.Active) || stats.IsDead) return;
            float amount = regen.Advance(Time.deltaTime);
            if (amount > 0) { stats.RestoreMana(amount); stats.RestoreStamina(amount); }
            stats.Heal(amount + bandage.Advance(Time.deltaTime));
        }

        internal float Remaining(ConsumableDefinition potion) => potion ?
            Mathf.Max(0, Mathf.Max(global, cooldowns[(int)potion.Effect]) - Time.time) : 0;

        internal void Read(QuickItemSlots slots, Action<string> show)
        {
            if (PlayerBindings.Pressed(PlayerControl.UseSlot))
            {
                if (slots.TryFindSelectedInventoryIndex(out int slot)) Use(slot, show);
                return;
            }
            ConsumableEffect? wanted = PlayerBindings.Pressed(PlayerControl.Health) ? ConsumableEffect.Health :
                PlayerBindings.Pressed(PlayerControl.Stamina) ? ConsumableEffect.Stamina :
                PlayerBindings.Pressed(PlayerControl.Mana) ? ConsumableEffect.Mana :
                PlayerBindings.Pressed(PlayerControl.Defense) ? ConsumableEffect.Defense :
                PlayerBindings.Pressed(PlayerControl.Damage) ? ConsumableEffect.Damage : null;
            if (!wanted.HasValue) return;
            for (int i = 0; i < bag.SlotCount; i++)
                if (bag.TryResolveItem(bag.GetSlot(i).ItemId, out var item) && item.Consumable?.Effect == wanted)
                { Use(i, show); return; }
        }

        internal void Use(int index, Action<string> show)
        {
            if (stats.IsDead || !bag.HasAuthority || !bag.TryResolveItem(bag.GetSlot(index).ItemId, out var item)) return;
            if (item.Deployable is { IsValid: true } deployable) { Tactics.Aim(index, deployable, show); return; }
            if (item.Consumable is not { IsValid: true } potion) return;
            if (Remaining(potion) > 0) { show("Item is on cooldown."); return; }
            var effect = potion.Effect;
            bool available = effect switch
            {
                ConsumableEffect.Health => stats.CurrentHealth < stats.MaxHealth,
                ConsumableEffect.Stamina => stats.CurrentStamina < stats.MaxStamina,
                ConsumableEffect.Mana => stats.CurrentMana < stats.MaxMana,
                ConsumableEffect.Bandage => !bandage.Active && stats.CurrentHealth < stats.MaxHealth,
                ConsumableEffect.Regeneration => !regen.Active && (stats.CurrentHealth < stats.MaxHealth ||
                    stats.CurrentMana < stats.MaxMana || stats.CurrentStamina < stats.MaxStamina),
                ConsumableEffect.Cleanse => (GetComponent<DamageReceiver>().ActiveStatus & (CombatStatus.Burning | CombatStatus.Bleeding)) != 0,
                _ => potion.IsBuff && Active(effect) == 0
            };
            if (!available) return;
            bag.TryConsumeAt(index, () =>
            {
                cooldowns[(int)effect] = Time.time + potion.Cooldown;
                global = Time.time + bag.Catalog.GlobalPotionCooldown;
                float amount = potion.Amount * (1 + stats.SkillBonus(SkillEffect.PotionEfficiency));
                switch (effect)
                {
                    case ConsumableEffect.Health: stats.Heal(amount); break;
                    case ConsumableEffect.Mana: stats.RestoreMana(amount); break;
                    case ConsumableEffect.Stamina: stats.RestoreStamina(amount); break;
                    case ConsumableEffect.Bandage:
                        previousHealth = stats.CurrentHealth;
                        bandage = new TimedRestoration(amount, potion.Duration);
                        break;
                    case ConsumableEffect.Regeneration: regen = new TimedRestoration(amount, potion.Duration); break;
                    case ConsumableEffect.Cleanse: GetComponent<DamageReceiver>().CleanseWounds(); break;
                    default:
                        until[(int)effect] = Time.time + potion.Duration;
                        bonus[(int)effect] = potion.Amount;
                        break;
                }
            });
        }
    }
}
