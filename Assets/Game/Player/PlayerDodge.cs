using System;
using HeroesOfDragonland.Abilities;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Stats;
using UnityEngine;
using HeroesOfDragonland.Skills;
using HeroesOfDragonland.EquipmentSystem;

namespace HeroesOfDragonland.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerMovement), typeof(CharacterStats))]
    public sealed class PlayerDodge : MonoBehaviour, IInvulnerabilityProvider
    {
        [SerializeField] private DodgeDefinition definition;
        private WeightDodgeModifiers rollModifiers = WeightDodgeModifiers.Light;
        private float RollDuration => definition.Duration * Mathf.Max(0.01f, rollModifiers.duration);
        private float RollRecovery => definition.Recovery * Mathf.Max(0.01f, rollModifiers.recovery);
        private float RollDistance => definition.Distance * Mathf.Max(0.01f, rollModifiers.distance);
        private PlayerMovement movement;
        private CharacterStats stats;
        private MeleeAttack attack;
        private float elapsed;
        private CombatInputWindow roll;
        private Vector3 pendingDirection;
        public bool IsBusy { get; private set; }
        public bool IsRolling => IsBusy && elapsed < RollDuration;
        public float ActiveDuration => IsRolling ? RollDuration : 0;
        public Vector3 Direction { get; private set; }
        public float Progress => definition != null ? Mathf.Clamp01(elapsed / RollDuration) : 0f;
        public bool IsInvulnerable => isActiveAndEnabled && IsRolling && !stats.IsDead
            && elapsed >= (definition.InvulnerabilityStartTime / definition.Duration * RollDuration) && elapsed < (definition.InvulnerabilityEndTime / definition.Duration * RollDuration);
        // Animation adapters can subscribe without owning locomotion or damage policy.
        public event Action DodgeStarted;
        public event Action DodgeFinished;

        private void Awake()
        {
            movement = GetComponent<PlayerMovement>();
            stats = GetComponent<CharacterStats>();
            attack = GetComponent<MeleeAttack>();
        }

        internal void ClearIntent() => roll.Clear();

        internal void ReadIntent(bool pressed, Vector3 direction, Vector3? lockFacing, float step)
        {
            if (definition == null || !isActiveAndEnabled || !movement.IsGrounded || stats.IsDead ||
                GetComponent<CombatDefense>() is { ActionsBlocked: true })
            { roll.Clear(); return; }
            if (pressed) pendingDirection = direction.sqrMagnitude > .0001f ? direction :
                lockFacing.HasValue ? -lockFacing.Value : transform.forward;
            float wait = IsBusy ? RollDuration + RollRecovery - elapsed : attack != null ? attack.DodgeWait : 0;
            if (roll.Tick(pressed, wait, step)) TryDodge(pendingDirection, lockFacing);
        }

        public bool TryDodge(Vector3 movementDirection, Vector3? lockFacing = null)
        {
            if (!isActiveAndEnabled || IsBusy || definition == null || stats.IsDead
                || !movement.isActiveAndEnabled || !movement.IsGrounded || (attack != null && attack.IsBusy && !attack.CanDodgeCancel)) return false;
            if (GetComponent<CombatDefense>() is { ActionsBlocked: true }) return false;
            movementDirection.y = 0f;
            Vector3 fallback = lockFacing.HasValue ? -lockFacing.Value : transform.forward;
            fallback.y = 0f;
            Vector3 direction = movementDirection.sqrMagnitude > 0.0001f ? movementDirection : fallback;
            rollModifiers = GetComponent<Equipment>()?.DodgeModifiers ?? WeightDodgeModifiers.Light;
            if (!stats.TrySpendStamina(definition.StaminaCost * Mathf.Max(0.01f, rollModifiers.stamina)
                * stats.SkillCostMultiplier(SkillEffect.DodgeEfficiency))) return false;
            if (attack != null && attack.IsBusy && !attack.TryCancelForDodge()) return false;
            Direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward;
            roll.Clear();
            attack?.DiscardBufferedAttack();
            elapsed = 0f;
            IsBusy = true;
            GetComponent<AbilityCaster>()?.InterruptIf(CastInterruption.Dodge);
            DodgeStarted?.Invoke();
            return true;
        }

        // Coordinator calls this instead of normal locomotion while busy. Gravity and
        // collision stay in PlayerMovement; the committed roll direction never steers.
        public void TickDodge(float deltaTime, Vector3? lockFacing = null)
        {
            if (!IsBusy || deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;
            if (stats.IsDead || !movement.isActiveAndEnabled) { Cancel(); return; }
            float rollTime = Mathf.Min(deltaTime, Mathf.Max(0f, RollDuration - elapsed));
            Vector3 velocity = Direction * (RollDistance / RollDuration) * (rollTime / deltaTime);
            movement.Tick(Vector3.zero, false, deltaTime, lockFacing ?? Direction, velocity);
            elapsed += deltaTime;
            if (elapsed >= RollDuration + RollRecovery) Finish();
        }

        public void Cancel()
        {
            roll.Clear();
            Finish();
        }

        private void Finish()
        {
            if (!IsBusy) return;
            IsBusy = false;
            DodgeFinished?.Invoke();
        }

        private void OnDisable() => Cancel();
    }
}
