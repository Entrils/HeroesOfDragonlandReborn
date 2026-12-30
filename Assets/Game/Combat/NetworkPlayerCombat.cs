using Fusion;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Stats;
using HeroesOfDragonland.Teams;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Presentation;
using HeroesOfDragonland.Presentation.Vfx;
using HeroesOfDragonland.Targeting;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkCharacterStats), typeof(MeleeAttack), typeof(DamageReceiver))]
    [RequireComponent(typeof(TeamIdentity))]
    public sealed class NetworkPlayerCombat : NetworkBehaviour, IAfterTick, IDamagePolicy
    {
        [Networked] public int AttackSequence { get; private set; }
        [Networked] public int AttackStartTick { get; private set; }
        [Networked] public NetworkBool AttackBusy { get; private set; }
        [Networked] public float AttackSwingDuration { get; private set; }
        [Networked] public Vector3 AttackFacing { get; private set; }
        [Networked] public NetworkBool HeavyAttack { get; private set; }
        [Networked] public int AttackMoveIndex { get; private set; }
        [Networked] public NetworkString<_32> AttackWeaponId { get; private set; }
        [Networked] public NetworkString<_32> BowItemId { get; private set; }
        [Networked] public NetworkBool BowDrawing { get; private set; }
        [Networked] public float BowDrawProgress { get; private set; }
        [Networked] public float BowReleaseProgress { get; private set; }
        [Networked] public NetworkBool ArrowInFlight { get; private set; }
        [Networked] public Vector3 ArrowPosition { get; private set; }
        [Networked] public Vector3 ArrowDirection { get; private set; }
        [Networked] private TickTimer TrapRoot { get; set; }
        [Networked] private TickTimer TrapSlow { get; set; }
        [Networked] private float TrapSlowMultiplier { get; set; }
        [Networked] public NetworkBool Blocking { get; private set; }
        [Networked] public NetworkBool Staggered { get; private set; }
        [Networked] public int GuardBreakSequence { get; private set; }
        [Networked] public NetworkBool Parrying { get; private set; }
        [Networked] public NetworkBool ParryBusy { get; private set; }
        [Networked] public int ParrySequence { get; private set; }
        [Networked] public int ParrySuccessSequence { get; private set; }
        [Networked] public int ParryStartTick { get; private set; }
        [Networked] public float Poise { get; private set; }
        [Networked] public float MaxPoise { get; private set; }
        [Networked] public float PoiseRegenRemaining { get; private set; }
        [Networked] public float StaggerRemaining { get; private set; }
        [Networked] public float StaggerImmunityRemaining { get; private set; }
        [Networked] public int StaggerSequence { get; private set; }
        [Networked] public DefenseInterrupt LastDefenseInterrupt { get; private set; }
        private CombatDefense Defense => GetComponent<CombatDefense>();
        public bool ActionsBlocked => Defense != null && Defense.ActionsBlocked;
        private MeleeAttack melee;
        private CharacterStats stats;
        private NetworkTestPlayer player;
        private Equipment gear;
        private BowShot bow;
        private WeaponArts arts;
        private readonly AttackPressSequence artPresses = new();
        [Networked] public WeaponArt ActiveArt { get; private set; }
        [Networked] public ItemRarity ArtRarity { get; private set; }
        [Networked] public Vector3 ArtFacing { get; private set; }
        [Networked] public Vector3 ArtCenter { get; private set; }
        [Networked] public int ArtStartTick { get; private set; }
        [Networked] private TickTimer WeaponCooldown { get; set; }
        [Networked] private TickTimer ShieldCooldown { get; set; }

        internal float ArtRemaining(bool shield) => Object != null && Object.IsValid
            ? ((shield ? ShieldCooldown : WeaponCooldown).RemainingTime(Runner) ?? 0) : 0;

        internal void PublishArt(WeaponArts cast, ItemRarity rarity, bool shield)
        {
            ActiveArt = cast.Rules.Art;
            ArtRarity = rarity;
            ArtFacing = cast.Facing;
            ArtCenter = cast.Center;
            ArtStartTick = Runner.Tick.Raw;
            var timer = TickTimer.CreateFromSeconds(Runner, cast.Rules.Cooldown);
            if (shield) ShieldCooldown = timer;
            else WeaponCooldown = timer;
        }

        internal void EndArt()
        {
            if (Object != null && Object.IsValid && HasStateAuthority) ActiveArt = WeaponArt.None;
        }

        internal Vector3 ArtStep(float dt) => arts.Step(dt);
        internal bool AllowsArtDamage(NetworkRunner runner) => arts != null && arts.Resolving && CanApplyRelic(runner);
        private readonly AttackPressSequence presses = new AttackPressSequence();
        private readonly AttackPressSequence parryPresses = new AttackPressSequence();
        public bool CanDodgeCancel => melee != null && melee.CanDodgeCancel;
        internal float DodgeWait => melee != null && melee.IsBusy ? melee.DodgeWait : IsBusy ? float.PositiveInfinity : 0;
        internal void ReleaseGuard() => Defense?.SetBlockIntent(false, IsBusy);
        public bool ResolvingAttack { get; private set; }
        public MeleeAttackDefinition Definition => melee.Definition;
        public bool IsBusy => (arts != null && arts.Busy) || melee.IsBusy || (bow != null && (bow.Drawing || bow.ReleaseRemaining > 0));
        public Vector3 ActionFacing => arts.Busy ? arts.Facing : bow.Drawing && bow.Facing.sqrMagnitude > .01f ? bow.Facing
            : melee.IsBusy ? AttackFacing : transform.forward;
        public float MovementMultiplier => (arts.Busy ? arts.Movement : bow.Drawing ? .55f : melee.MovementMultiplier)
            * (Defense != null ? Defense.MovementMultiplier : 1f);
        public float DeployableMovementMultiplier => !TrapRoot.ExpiredOrNotRunning(Runner) ? 0
            : !TrapSlow.ExpiredOrNotRunning(Runner) ? TrapSlowMultiplier : 1;

        internal bool Slowed => !TrapSlow.ExpiredOrNotRunning(Runner);
        internal void ClearSlow() => TrapSlow = TickTimer.None;

        internal void ApplyDeployableMovement(float multiplier, float seconds)
        {
            if (!IsAdmitted() || stats.IsDead || !NetworkMatch.AllowsGameplay(Runner)) return;
            if (multiplier <= 0)
                TrapRoot = TickTimer.CreateFromSeconds(Runner, Mathf.Max(seconds, TrapRoot.RemainingTime(Runner) ?? 0));
            else if (multiplier < 1 && (TrapSlow.ExpiredOrNotRunning(Runner) || multiplier <= TrapSlowMultiplier))
            {
                float duration = multiplier == TrapSlowMultiplier ? Mathf.Max(seconds, TrapSlow.RemainingTime(Runner) ?? 0) : seconds;
                TrapSlow = TickTimer.CreateFromSeconds(Runner, duration);
                TrapSlowMultiplier = multiplier;
            }
        }
        private void Awake()
        {
            melee = GetComponent<MeleeAttack>();
            stats = GetComponent<CharacterStats>();
            player = GetComponent<NetworkTestPlayer>();
            gear = GetComponent<Equipment>();
            arts = WeaponArts.Attach(gameObject);
            bow = new BowShot(gameObject);
            bow.Impact += BroadcastArrowImpact;
            if (GetComponent<BowPresentation>() == null) gameObject.AddComponent<BowPresentation>();
            melee.AttackStarted += PublishAcceptedAttack;
        }
        private void OnDestroy() { if (melee != null) melee.AttackStarted -= PublishAcceptedAttack; }
        public override void Spawned()
        {
            GetComponent<TeamIdentity>().TryConfigure(player.Team, CombatantKind.Player, false);
        }
        internal bool IsAdmitted()
            => NetworkParticipant.IsAdmitted(Object);

        // Read each press once, including rejected presses; missing/repeated packets cannot replay it.
        internal void TickIntent(NetworkPlayerInput input, Vector3 facing, bool dodgeBusy, bool sampled = true)
        {
            if (!IsAdmitted()) return;
            AttackInputKind attack = AttackInputKind.Light;
            bool pressed = sampled && presses.TryRead(input.LightAttackPress, input.HeavyAttackPress, out attack);
            AttackInputKind hand = AttackInputKind.Light;
            bool artPressed = sampled && artPresses.TryRead(input.WeaponArtPress, input.ShieldArtPress, out hand);
            bool parryPressed = sampled && parryPresses.TryRead(input.ParryPress, 0, out _);
            if (!NetworkMatch.AllowsGameplay(Runner) || input.SuppressAttacks || stats.IsDead)
            {
                bow.CancelDraw();
                melee.DiscardBufferedAttack(); Defense?.SetBlockIntent(false, dodgeBusy || IsBusy);
                PublishDefense(); return;
            }
            bool bowEquipped = gear != null && gear.EquippedWeapon != null && gear.EquippedWeapon.Archetype == WeaponArchetype.Bow;
            if (parryPressed && !dodgeBusy && !bow.Drawing && GetComponent<ParryDefense>() is { } parry && parry.TryStart(facing))
                ParryStartTick = Runner.Tick.Raw;
            Defense?.SetBlockIntent(input.Block && !bowEquipped, dodgeBusy || IsBusy);
            if (input.Block && !bowEquipped) melee.DiscardBufferedAttack();
            PublishDefense();
            if (dodgeBusy || ActionsBlocked) { bow.CancelDraw(); melee.DiscardBufferedAttack(); return; }
            if (arts.Busy) return;
            if (artPressed && !IsBusy && !bow.InFlight && ValidBowIntent(input.BowAim))
            {
                Vector3 aim = input.BowAim;
                if (input.LockedOn && input.BowTarget != default && Runner.TryFindObject(input.BowTarget, out var locked)
                    && locked.GetComponentInChildren<Targetable>() is { IsValid: true } targetable
                    && !NetworkDeployable.BlocksSight(transform, targetable.AimPosition))
                {
                    var assisted = (targetable.AimPosition - BowShot.Origin(transform)).normalized;
                    if (Vector3.Dot(assisted, facing) > .5f) aim = assisted;
                }
                // The second counter uses the existing heavy-input priority for simultaneous taps.
                if (arts.TryStart(hand == AttackInputKind.Heavy, facing, aim))
                {
                    melee.DiscardBufferedAttack();
                    return;
                }
            }
            if (bowEquipped)
            {
                melee.DiscardBufferedAttack();
                Targetable target = null;
                if (input.LockedOn && input.BowTarget != default && Runner.TryFindObject(input.BowTarget, out var candidate)
                    && !NetworkDeployable.BlocksSight(transform, candidate.transform.position))
                    target = candidate.GetComponentInChildren<Targetable>();
                if (!sampled) return; // A missing tick may preserve a draw, but never retarget or release it.
                Vector3 aim = input.BowAim;
                if (!ValidBowIntent(aim))
                {
                    ServerActionAudit.Record(Runner, Object.InputAuthority, ServerRejection.BowAim);
                    return;
                }
                if (aim == Vector3.zero) aim = facing;
                bow.UpdateAim(aim, target);
                if (pressed && attack == AttackInputKind.Light && !melee.IsBusy && bow.TryStart(aim, target))
                    BowItemId = gear.GetItemId(EquipmentSlot.MainHand);
                return;
            }
            if (pressed && !input.Block)
            {
                if (player.IsBot) melee.RequestAttack(attack, facing);
                else melee.PlayerAttack(attack, facing);
            }
        }

        private void PublishAcceptedAttack()
        {
            if (!IsAdmitted()) return;
            HeavyAttack = melee.IsHeavy;
            PublishMoveset();
            AttackSwingDuration = melee.SwingDuration;
            AttackSequence++;
            AttackStartTick = Runner.Tick.Raw;
            AttackFacing = melee.FacingDirection ?? transform.forward;
            AttackBusy = true;
        }

        internal bool TryStartSkillStrike(float multiplier, float manaCost)
        {
            if (!IsAdmitted() || !NetworkMatch.AllowsGameplay(Runner) || !melee.TrySkillAttack(multiplier, manaCost)) return false;
            return true;
        }

        internal bool CancelAttackForDodge()
        {
            if (!IsAdmitted() || !NetworkMatch.AllowsGameplay(Runner) || !melee.TryCancelForDodge()) return false;
            AttackBusy = false; return true;
        }

        public void AfterTick()
        {
            if (!IsAdmitted()) return;
            if (!NetworkMatch.AllowsGameplay(Runner)) { arts.Cancel(); melee.Cancel(); ResetBow(); Defense?.ResetState(); PublishDefense(); AttackBusy = false; return; }
            // Every player's movement tick has completed before server hit geometry is sampled.
            Physics.SyncTransforms();
            ResolvingAttack = true;
            try { melee.TickAttack(Runner.DeltaTime); }
            finally { ResolvingAttack = false; }
            arts.Tick(Runner.DeltaTime);
            bow.Tick(Runner.DeltaTime, ActionsBlocked);
            PublishBow();
            AttackBusy = melee.IsBusy && !stats.IsDead;
            PublishDefense();
        }

        private void PublishBow()
        {
            BowDrawing = bow.Drawing;
            BowDrawProgress = bow.DrawProgress;
            BowReleaseProgress = bow.ReleaseRemaining > 0 ? bow.ReleaseRemaining / bow.ReleaseDuration : 0;
            ArrowInFlight = bow.InFlight;
            if (bow.InFlight) { ArrowPosition = bow.Position; ArrowDirection = bow.Direction; }
        }

        private void ResetBow() { bow.Cancel(); PublishBow(); }

        internal static bool ValidBowIntent(Vector3 aim)
            => float.IsFinite(aim.x) && float.IsFinite(aim.y) && float.IsFinite(aim.z) && aim.sqrMagnitude <= 1.001f;

        internal bool AllowsMeleeDamage(NetworkRunner runner) => Runner == runner && IsAdmitted()
            && NetworkMatch.AllowsGameplay(Runner) && ResolvingAttack && melee.IsResolvingMeleeHit && !stats.IsDead;

        public bool AllowsArrowDamage(NetworkRunner runner) => runner == Runner && Runner.IsServer && HasStateAuthority
            && IsAdmitted() && NetworkMatch.AllowsGameplay(Runner) && !stats.IsDead && bow.ResolvingHit;

        private void BroadcastArrowImpact(Vector3 point, bool confirmed)
        {
            if (Runner.IsForward) RPC_ArrowImpact(point, confirmed);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_ArrowImpact(Vector3 point, bool confirmed)
        {
            GetComponent<BowPresentation>()?.PresentImpact(point, Runner, player.Team, confirmed);
        }

        private void PublishMoveset()
        {
            AttackMoveIndex = melee.MoveIndex;
            AttackWeaponId = GetComponent<HeroesOfDragonland.EquipmentSystem.Equipment>()
                ?.GetItemId(HeroesOfDragonland.Items.EquipmentSlot.MainHand) ?? "";
        }

        internal void SuspendConnection()
        {
            if (!Runner.IsServer || !HasStateAuthority) return;
            arts.Cancel(); melee.Cancel(); ResetBow(); Defense?.ResetState(); PublishDefense(); AttackBusy = false;
            ResetConnectionInput();
        }
        internal void ResetConnectionInput()
        {
            presses.Reset(); parryPresses.Reset(); artPresses.Reset();
            melee?.DiscardBufferedAttack();
        }

        internal void CancelForRespawn()
        {
            if (!IsAdmitted()) return;
            TrapRoot = TrapSlow = TickTimer.None;
            arts.Cancel(); melee.Cancel(); ResetBow(); Defense?.ResetState(); PublishDefense(); AttackBusy = false;
        }

        private void PublishDefense()
        {
            Blocking = Defense != null && Defense.IsBlocking && !stats.IsDead;
            Staggered = Defense != null && Defense.IsStaggered && !stats.IsDead;
            GuardBreakSequence = Defense != null ? Defense.GuardBreakSequence : 0;
            var parry = GetComponent<ParryDefense>(); var poise = GetComponent<CharacterPoise>();
            Parrying = parry != null && parry.IsActive && !stats.IsDead;
            ParryBusy = parry != null && parry.IsBusy && !stats.IsDead;
            ParrySequence = parry != null ? parry.AttemptSequence : 0;
            ParrySuccessSequence = parry != null ? parry.SuccessSequence : 0;
            Poise = poise != null ? poise.Current : 0; MaxPoise = poise != null ? poise.Maximum : 0;
            PoiseRegenRemaining = poise != null ? poise.RegenDelayRemaining : 0;
            StaggerRemaining = Defense != null ? Defense.StaggerRemaining : 0;
            StaggerImmunityRemaining = Defense != null ? Defense.ImmunityRemaining : 0;
            StaggerSequence = Defense != null ? Defense.StaggerSequence : 0;
            LastDefenseInterrupt = Defense != null ? Defense.LastInterrupt : DefenseInterrupt.None;
        }

        internal bool CanApplyRelic(NetworkRunner runner) => Object != null && Object.IsValid
            && Runner == runner && Runner.IsServer && HasStateAuthority && IsAdmitted()
            && NetworkMatch.AllowsGameplay(Runner) && !stats.IsDead;

        internal bool AllowsRelic(GameObject source) => CanApplyRelic(Runner)
            && source.TryGetComponent<NetworkPlayerCombat>(out var attacker) && attacker.CanApplyRelic(Runner)
            && TeamIdentity.AreEnemies(TeamIdentity.Find(source), GetComponent<TeamIdentity>());

        public bool AllowsDamage(GameObject source)
        {
            if (!IsAdmitted() || !NetworkMatch.AllowsGameplay(Runner) || stats.IsDead || source == null || source == gameObject) return false;
            if (source.TryGetComponent<NetworkDeployable>(out var trap)) return trap.AllowsTrapDamage(Runner, gameObject);
            if (source.TryGetComponent<Watchtower>(out var tower)) return tower.AllowsArrowHit(player);
            var magic = source.GetComponent<HeroesOfDragonland.Abilities.NetworkAbilities>();
            if (magic != null && magic.AllowsProjectileDamage(Runner))
                return TeamIdentity.AreEnemies(TeamIdentity.Find(source), GetComponent<TeamIdentity>());
            var enemy = source.GetComponent<NetworkEnemy>();
            if (enemy != null)
            {
                var guard = enemy.GetComponent<NetworkFortressGuard>();
                return enemy.Runner == Runner && enemy.IsResolvingAttack && (guard == null || guard.IsEnemy(player));
            }
            var attacker = source.GetComponent<NetworkPlayerCombat>();
            if (attacker != null && (attacker.AllowsArrowDamage(Runner) || attacker.AllowsArtDamage(Runner)))
                return TeamIdentity.AreEnemies(TeamIdentity.Find(source), GetComponent<TeamIdentity>());
            return attacker != null && attacker.AllowsMeleeDamage(Runner)
                && player.Team != TeamId.Unassigned && attacker.player.Team != TeamId.Unassigned
                && player.Team != attacker.player.Team;
        }
    }
}
