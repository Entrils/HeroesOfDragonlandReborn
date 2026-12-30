using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.Stats;
using UnityEngine;

namespace HeroesOfDragonland.Presentation
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController), typeof(MeleeAttack), typeof(CharacterStats))]
    public sealed class LocalCharacterVisual : MonoBehaviour
    {
        [SerializeField] private CharacterVisual visual;
        private CharacterController movement;
        private MeleeAttack attack;
        private CharacterStats stats;
        private CombatDefense defense;
        private PlayerDodge dodge;
        private TargetLock targetLock;
        private ParryDefense parry;
        private DamageReceiver receiver;
        private int attackSequence, hitSequence;
        private float hitStart = float.NegativeInfinity;

        private void Awake()
        {
            movement = GetComponent<CharacterController>();
            attack = GetComponent<MeleeAttack>();
            stats = GetComponent<CharacterStats>();
            defense = GetComponent<CombatDefense>();
            dodge = GetComponent<PlayerDodge>();
            targetLock = GetComponent<TargetLock>();
            parry = GetComponent<ParryDefense>();
            receiver = GetComponent<DamageReceiver>();
        }

        private void OnEnable()
        {
            attack.AttackStarted += StartAttack;
            if (receiver != null) receiver.DamageTaken += Hit;
        }

        private void OnDisable()
        {
            attack.AttackStarted -= StartAttack;
            if (receiver != null) receiver.DamageTaken -= Hit;
            hitStart = float.NegativeInfinity;
        }

        private void Hit(float amount, GameObject source)
        {
            if (stats.IsDead || defense != null && defense.IsBlocking) return;
            hitStart = Time.time;
            hitSequence++;
        }

        private void StartAttack() => attackSequence++;

        private void LateUpdate()
        {
            var local = transform.InverseTransformDirection(movement.velocity);
            var planar = new Vector2(local.x, local.z);
            visual.SetWeaponPresentation(attack.CurrentWeapon, attack.IsHeavy, attack.MoveIndex);
            var state = new CharacterVisualState
            {
                Speed = planar.magnitude,
                LocalVelocity = planar,
                Dead = stats.IsDead,
                Attacking = attack.IsSwinging,
                Blocking = defense != null && defense.IsBlocking || parry != null && parry.IsBusy,
                LockedOn = targetLock != null && targetLock.CurrentTarget != null,
                Dodging = dodge != null && dodge.IsRolling,
                HitReacting = Time.time - hitStart < .25f,
                Staggered = defense != null && defense.IsStaggered,
                Airborne = !movement.isGrounded,
                VerticalSpeed = local.y,
                HeavyAttack = attack.IsHeavy
            };
            switch (CharacterAnimationModel.Action(state))
            {
                case CharacterAction.LightAttack:
                case CharacterAction.HeavyAttack:
                    state.ActionAge = attack.AttackElapsed;
                    state.ActionDuration = attack.SwingDuration;
                    state.ActionSequence = attackSequence;
                    break;
                case CharacterAction.Dodge:
                    state.DodgeDirection = dodge.Direction;
                    state.ActionDuration = dodge.ActiveDuration;
                    state.ActionAge = dodge.Progress * state.ActionDuration;
                    break;
                case CharacterAction.HitReaction:
                    state.ActionAge = Time.time - hitStart;
                    state.ActionDuration = .25f;
                    state.ActionSequence = hitSequence;
                    break;
                case CharacterAction.Stagger:
                    state.ActionSequence = defense.StaggerSequence;
                    break;
            }
            visual.Apply(state, Time.deltaTime);
        }
    }
}
