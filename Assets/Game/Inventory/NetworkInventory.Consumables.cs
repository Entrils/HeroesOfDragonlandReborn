using Fusion;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Player;
using UnityEngine;
using HeroesOfDragonland.Skills;
using UnityEngine.InputSystem;

namespace HeroesOfDragonland.Multiplayer
{
    public sealed partial class NetworkInventory
    {
        // NetworkInventory replicates only to the owner, including these HUD timers.
        private const int EffectCount = (int)ConsumableEffect.Regeneration + 1;
        [Networked, Capacity(EffectCount)] private NetworkArray<TickTimer> PotionCooldowns => default;
        [Networked] private TickTimer GlobalPotionCooldown { get; set; }
        private TickTimer defensePotion, damagePotion;
        private float defenseAmount, damageAmount;
        private bool usingConsumable;
        private LocalGameplayInputGate potionInputGate;
        [SerializeField, Range(1, QuickItemSlots.MaximumSlots)] private int quickSlotCount = 4;
        private QuickItemSlots quickSlots;
        public QuickItemSlots QuickSlots => CanRequest
            ? quickSlots ??= new QuickItemSlots(inventory, Mathf.Clamp(quickSlotCount, 1, QuickItemSlots.MaximumSlots))
            : null;

        public bool RequestUseSelectedQuickItem()
        {
            if (QuickSlots is not { } slots || !slots.TryFindSelectedInventoryIndex(out int index)) return false;
            var item = slots.Selected.Item;
            return item?.Deployable != null ? RequestPlaceSelectedDeployable(index, item) : RequestUseConsumable(index);
        }

        internal float IncomingPotionMultiplier => PotionActive(defensePotion) ? 1f - defenseAmount : 1f;
        internal float OutgoingPotionMultiplier => 1f + (PotionActive(damagePotion) ? damageAmount : 0f)
            + (PotionActive(banner) ? .12f : 0f);

        private bool PotionActive(TickTimer timer)
            => Object != null && Object.IsValid && Runner.IsServer && HasStateAuthority
                && !stats.IsDead && NetworkMatch.AllowsGameplay(Runner) && timer.IsRunning && !timer.Expired(Runner);

        private void ClearPotionBuffs()
        {
            defensePotion = TickTimer.None;
            damagePotion = TickTimer.None;
            ClearTacticalEffects();
        }

        // Accepts a slot from the owner's current inventory snapshot. A successful use
        // changes the revision, making repeats of the same request stale.
        public bool RequestUseConsumable(int index)
        {
            if (!CanRequest || index < 0 || index >= inventory.SlotCount) return false;
            RPC_UseConsumable(index, HasStateAuthority ? SnapshotRevision : inventory.Revision);
            return true;
        }

        public bool RequestQuickUse(ConsumableEffect effect)
        {
            if (!CanRequest) return false;
            for (int i = 0; i < inventory.SlotCount; i++)
                if (inventory.TryResolveItem(inventory.GetSlot(i).ItemId, out var item)
                    && item.Consumable != null && item.Consumable.Effect == effect)
                    return RequestUseConsumable(i);
            return false;
        }

        private void Update()
        {
            if (!CanRequest || !Application.isFocused || Cursor.lockState != CursorLockMode.Locked
                || (potionInputGate != null && potionInputGate.IsBlocked)
                || !NetworkMatch.AllowsGameplay(Runner)) return;

            if (PlayerBindings.Pressed(PlayerControl.PreviousSlot)) QuickSlots.SelectPrevious();
            else if (PlayerBindings.Pressed(PlayerControl.NextSlot)) QuickSlots.SelectNext();

            if (PlayerBindings.Pressed(PlayerControl.UseSlot)) RequestUseSelectedQuickItem();
            else if (PlayerBindings.Pressed(PlayerControl.Health)) RequestQuickUse(ConsumableEffect.Health);
            else if (PlayerBindings.Pressed(PlayerControl.Stamina)) RequestQuickUse(ConsumableEffect.Stamina);
            else if (PlayerBindings.Pressed(PlayerControl.Mana)) RequestQuickUse(ConsumableEffect.Mana);
            else if (PlayerBindings.Pressed(PlayerControl.Defense)) RequestQuickUse(ConsumableEffect.Defense);
            else if (PlayerBindings.Pressed(PlayerControl.Damage)) RequestQuickUse(ConsumableEffect.Damage);
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        private void RPC_UseConsumable(int index, long expectedRevision, RpcInfo info = default)
        {
            if (!AdmitRequest(info.Source)) return;
            if (!ValidInventoryIndex(index))
            {
                ServerActionAudit.Record(Runner, info.Source, ServerRejection.InventorySlot);
                return;
            }
            TryUseConsumableAt(index, expectedRevision);
        }

#if UNITY_EDITOR || DEBUG
        internal bool TryUseBotConsumable(ConsumableEffect effect)
        {
            if (GetComponent<NetworkTestPlayer>() is not { } bot || !bot.IsBot || !CanMutateInventory) return false;
            for (int i = 0; i < inventory.SlotCount; i++)
                if (inventory.TryResolveItem(inventory.GetSlot(i).ItemId, out var item) && item.Consumable?.Effect == effect)
                    return TryUseConsumableAt(i, SnapshotRevision);
            return false;
        }
#endif

        private bool TryUseConsumableAt(int index, long expectedRevision)
        {
            if (!CanMutateInventory || !stats.CanMutate || usingConsumable || expectedRevision != SnapshotRevision
                || !ValidInventoryIndex(index)) return false;
            if (!inventory.TryResolveItem(inventory.GetSlot(index).ItemId, out var item)
                || item.Category != ItemCategory.Consumable || item.Consumable is not { IsValid: true } potion
                || !GlobalPotionCooldown.ExpiredOrNotRunning(Runner)
                || !PotionCooldowns[(int)potion.Effect].ExpiredOrNotRunning(Runner)) return false;

            bool canApply = potion.Effect switch
            {
                ConsumableEffect.Health => stats.CurrentHealth < stats.MaxHealth,
                ConsumableEffect.Stamina => stats.CurrentStamina < stats.MaxStamina,
                ConsumableEffect.Mana => stats.CurrentMana < stats.MaxMana,
                ConsumableEffect.Defense => defensePotion.ExpiredOrNotRunning(Runner),
                ConsumableEffect.Damage => damagePotion.ExpiredOrNotRunning(Runner),
                _ => CanUseTonic(potion.Effect)
            };
            if (!canApply) return false;

            usingConsumable = true;
            try
            {
                if (!inventory.TryConsumeAt(index, () => ApplyPotion(potion))) return false;
                NetworkMatch.TrackFrequency(this, TelemetryFrequency.ConsumableUsed, item.Id);
                return true;
            }
            finally { usingConsumable = false; }
        }

        private void ApplyPotion(ConsumableDefinition potion)
        {
            PotionCooldowns.Set((int)potion.Effect, PotionTimer(potion.Cooldown));
            GlobalPotionCooldown = PotionTimer(inventory.Catalog.GlobalPotionCooldown);
            float restoration = potion.Amount * (1f + stats.SkillBonus(SkillEffect.PotionEfficiency));
            switch (potion.Effect)
            {
                case ConsumableEffect.Health:
                    float healed = stats.Heal(restoration);
                    if (healed > 0f) MatchSessionData.Credit(Object, new MatchStatistics { Healing = healed });
                    break;
                case ConsumableEffect.Stamina: stats.RestoreStamina(restoration); break;
                case ConsumableEffect.Mana: stats.RestoreMana(restoration); break;
                case ConsumableEffect.Defense:
                    defenseAmount = potion.Amount;
                    defensePotion = PotionTimer(potion.Duration);
                    break;
                case ConsumableEffect.Damage:
                    damageAmount = potion.Amount;
                    damagePotion = PotionTimer(potion.Duration);
                    break;
                default: ApplyTonic(potion, restoration); break;
            }
        }

        private TickTimer PotionTimer(float seconds)
            => seconds > 0 ? TickTimer.CreateFromTicks(Runner, Mathf.Max(1, Mathf.CeilToInt(seconds / Runner.DeltaTime))) : TickTimer.None;
    }
}
