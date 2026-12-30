using Fusion;
using HeroesOfDragonland.AI;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Stats;
using HeroesOfDragonland.Items;
using UnityEngine;
using UnityEngine.AI;

namespace HeroesOfDragonland.Multiplayer
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyBrain), typeof(NetworkCharacterStats), typeof(NetworkTransform))]
    public sealed class NetworkEnemy : NetworkBehaviour, IAfterTick, IEnemyAuthority, IEnemyTargetPolicy, IDamagePolicy
    {
        [Networked] public NetworkBool Blocking { get; private set; }
        [Networked] public NetworkBool Staggered { get; private set; }
        [Networked] public float Poise { get; private set; }
        [Networked] public float MaxPoise { get; private set; }
        [Networked] public float PoiseRegenRemaining { get; private set; }
        [Networked] public float StaggerRemaining { get; private set; }
        [Networked] public float StaggerImmunityRemaining { get; private set; }
        [Networked] public EnemyState State { get; private set; }
        [Networked] public NetworkId TargetId { get; private set; }
        [Networked] public int AttackSequence { get; private set; }
        [Networked] public int AttackStartTick { get; private set; }
        [Networked] public int AttackIndex { get; private set; }
        [Networked] public Vector3 AttackOrigin { get; private set; }
        [Networked] public Vector3 AttackForward { get; private set; }
        [Networked] public Vector3 RushOffset { get; private set; }
        [Networked] public BossPhase BossPhase { get; private set; }
        [Networked] public BossPhase AttackPhase { get; private set; }
        [Networked] public float BossTransitionRemaining { get; private set; }
        public EnemyAttackSet PresentedAttackSet => AttackPhase == HeroesOfDragonland.AI.BossPhase.FinalStand && Definition.Boss != null
            ? Definition.Boss.FinalAttacks : AttackPhase == HeroesOfDragonland.AI.BossPhase.PhaseTwo && Definition.Boss != null
            ? Definition.Boss.PhaseTwoAttacks : Definition.AttackSet;
        public float AttackWindup => PresentedAttackSet != null && PresentedAttackSet.Count > 0
            ? PresentedAttackSet.Get(AttackIndex).Windup : Definition.AttackWindup;
        [Networked] public int AttackEndTick { get; private set; }
        [Networked] public NetworkBool AttackBusy { get; private set; }
        [Networked] public NetworkBool ProjectileInFlight { get; private set; }
        [Networked] public Vector3 ProjectilePosition { get; private set; }
        [Networked] public int SpawnIndex { get; private set; }
        private EnemyBrain brain;
        private EnemyMeleeAttack attack;
        private CharacterStats stats;
        private NavMeshAgent agent;
        private Collider[] colliders;
        private bool replicaDeathApplied;
        private bool initializing;
        public int SimulationTicks { get; private set; }
        public EnemyDefinition Definition => brain.Definition;
        private bool IsServerOwner => isActiveAndEnabled && Object != null && Object.IsValid
            && Runner.IsServer && HasStateAuthority && Object.InputAuthority == PlayerRef.None;
        public bool CanSimulateEnemy => IsServerOwner && (initializing || NetworkMatch.AllowsGameplay(Runner));
        public bool IsResolvingAttack => CanSimulateEnemy && !stats.IsDead && attack.ResolvingHit;

        private void Awake()
        {
            brain = GetComponent<EnemyBrain>();
            attack = GetComponent<EnemyMeleeAttack>();
            stats = GetComponent<CharacterStats>();
            agent = GetComponent<NavMeshAgent>();
            colliders = GetComponentsInChildren<Collider>();
            // Saved prefabs also have the agent disabled, before any spawn/authority callbacks.
            agent.enabled = false;
        }
        private float spawnHealthScale = 1;
        internal void Initialize(int index, float healthScale = 1)
        {
            if (!Runner.IsServer) return;
            SpawnIndex = index;
            spawnHealthScale = healthScale;
        }
        public override void Spawned()
        {
            Object.ForceRemoteRenderTimeframe = !HasStateAuthority;
            if (!IsServerOwner)
            {
                brain.enabled = false;
                attack.enabled = false;
                GetComponent<EnemyPerception>().enabled = false;
                GetComponent<EnemyNavigation>().enabled = false;
                agent.enabled = false;
                return;
            }
            // Authoring initialization is allowed during Starting; gameplay remains gated.
            initializing = true;
            try
            {
                GetComponent<NetworkCharacterStats>().InitializeForSpawn(brain.Definition.Stats, spawnHealthScale);
                brain.InitializeNetworkSpawn();
            }
            finally { initializing = false; }
            attack.AttackStarted += OnAttackStarted;
            attack.AttackFinished += OnAttackFinished;
            stats.Died += OnDeath;
            brain.StateChanged += OnBrainStateChanged;
            // Keep NavMesh simulation separate from Fusion's render/restoration writes.
            agent.updatePosition = false;
            agent.updateRotation = false;
            agent.enabled = true;
            if (!agent.isOnNavMesh)
            {
                Debug.LogError("Network enemy spawn is not on its NavMesh.", this);
                enabled = false;
            }
            Publish();
        }
        public override void FixedUpdateNetwork()
        {
            if (IsServerOwner && !NetworkMatch.AllowsGameplay(Runner))
            {
                GetComponent<EnemyNavigation>().Stop();
                attack.Cancel();
                AttackBusy = false;
                ProjectileInFlight = false;
                RushOffset = Vector3.zero;
                TargetId = default;
                return;
            }
            if (!CanSimulateEnemy || stats.IsDead || !brain.enabled || !agent.enabled || !agent.isOnNavMesh) return;
            transform.position = agent.nextPosition;
            if (!attack.IsBusy && !(Definition.IsRanged && brain.AggroTarget != null) && agent.velocity.sqrMagnitude > 0.0001f)
                GetComponent<EnemyNavigation>().Face(transform.position + agent.velocity, Runner.DeltaTime);
        }
        private TickTimer frost, flash;

        internal void ApplyBombControl(DeployableDefinition bomb)
        {
            if (!CanSimulateEnemy || stats.IsDead || !brain.enabled || Definition.Boss != null) return;
            foreach (var immunity in GetComponents<IInvulnerabilityProvider>())
                if (immunity.IsInvulnerable) return;
            if (bomb.Kind == TacticalKind.FrostBomb)
            {
                frost = TickTimer.CreateFromSeconds(Runner, bomb.MovementSeconds);
                GetComponent<EnemyNavigation>().SetSpeedScale(bomb.MovementMultiplier);
            }
            if (bomb.Kind == TacticalKind.FlashBomb)
            {
                flash = TickTimer.CreateFromSeconds(Runner, 2);
                GetComponent<EnemyPerception>().Blinded = true;
            }
        }

        public void AfterTick()
        {
            if (!CanSimulateEnemy || stats.IsDead || !brain.enabled) return;
            if (frost.Expired(Runner)) { frost = TickTimer.None; GetComponent<EnemyNavigation>().SetSpeedScale(1); }
            if (flash.Expired(Runner)) { flash = TickTimer.None; GetComponent<EnemyPerception>().Blinded = false; }
            // Server navigation pose was committed in FixedUpdateNetwork. Only the
            // server chooses targets and advances combat after player movement ticks.
            Physics.SyncTransforms();
            SimulationTicks++;
            brain.Tick(Runner.DeltaTime);
            Publish();
        }
        private void Publish()
        {
            var defense = GetComponent<CombatDefense>(); var poise = GetComponent<CharacterPoise>();
            Blocking = defense != null && defense.IsBlocking;
            RushOffset = brain.RushOffset;
            Staggered = defense != null && defense.IsStaggered;
            Poise = poise != null ? poise.Current : 0; MaxPoise = poise != null ? poise.Maximum : 0;
            PoiseRegenRemaining = poise != null ? poise.RegenDelayRemaining : 0;
            StaggerRemaining = defense != null ? defense.StaggerRemaining : 0;
            StaggerImmunityRemaining = defense != null ? defense.ImmunityRemaining : 0;
            var boss = GetComponent<BossEncounter>();
            BossPhase = boss != null ? boss.Phase : HeroesOfDragonland.AI.BossPhase.Dormant;
            BossTransitionRemaining = boss != null ? boss.TransitionRemaining : 0;
            State = brain.State;
            var target = brain.AggroTarget != null ? brain.AggroTarget.GetComponent<NetworkObject>() : null;
            TargetId = target != null && target.IsValid ? target.Id : default;
            AttackBusy = attack.IsBusy && !stats.IsDead;
            ProjectileInFlight = attack.ProjectileInFlight && !stats.IsDead;
            if (ProjectileInFlight) ProjectilePosition = attack.ProjectilePosition;
        }
        private void OnAttackStarted()
        {
            AttackPhase = GetComponent<BossEncounter>()?.Phase ?? HeroesOfDragonland.AI.BossPhase.Dormant;
            AttackIndex = attack.AttackIndex;
            AttackOrigin = attack.AttackOrigin;
            AttackForward = attack.AttackForward;
            AttackSequence++;
            AttackStartTick = Runner.Tick.Raw;
            AttackEndTick = 0;
            AttackBusy = true;
        }
        private void OnAttackFinished()
        {
            AttackEndTick = Runner.Tick.Raw;
            AttackBusy = false;
            ProjectileInFlight = false;
        }
        private void OnBrainStateChanged(EnemyState state)
        {
            if (state == EnemyState.Return && Object != null && Object.IsValid && HasStateAuthority)
                NetworkMatchPacing.MatchFor(Runner)?.ForgetCombatTarget(Object.Id);
        }

        private void OnDeath()
        {
            if (Definition.Boss != null) BossPhase = HeroesOfDragonland.AI.BossPhase.Defeated;
            State = EnemyState.Dead; TargetId = default; AttackBusy = false;
            RushOffset = Vector3.zero;
            ProjectileInFlight = false;
            attack.Cancel();
            agent.enabled = false;
            foreach (var collider in colliders) if (collider != null) collider.enabled = false;
        }

        public bool AllowsTarget(EnemyThreatTarget target)
        {
            if (!CanSimulateEnemy || target == null) return false;
            var player = target.GetComponent<NetworkPlayerCombat>();
            return player != null && player.Runner == Runner && player.IsAdmitted() && target.IsAlive;
        }
        internal bool AllowsRelic(GameObject source) => CanSimulateEnemy && !stats.IsDead
            && source.TryGetComponent<NetworkPlayerCombat>(out var attacker) && attacker.CanApplyRelic(Runner)
            && HeroesOfDragonland.Teams.TeamIdentity.CanDamage(source, gameObject);

        public bool AllowsDamage(GameObject source)
        {
            if (!CanSimulateEnemy || stats.IsDead || source == null) return false;
            if (source.TryGetComponent<NetworkDeployable>(out var bomb))
                return bomb.Definition.Kind == TacticalKind.FireBomb && bomb.AllowsTrapDamage(Runner, gameObject);
            var magic = source.GetComponent<HeroesOfDragonland.Abilities.NetworkAbilities>();
            if (magic != null && magic.AllowsProjectileDamage(Runner)) return HeroesOfDragonland.Teams.TeamIdentity.CanDamage(source, gameObject);
            var player = source.GetComponent<NetworkPlayerCombat>();
            if (player != null && (player.AllowsArrowDamage(Runner) || player.AllowsArtDamage(Runner)))
                return HeroesOfDragonland.Teams.TeamIdentity.CanDamage(source, gameObject);
            return player != null && player.AllowsMeleeDamage(Runner)
                && HeroesOfDragonland.Teams.TeamIdentity.CanDamage(source, gameObject);
        }
        public override void Render()
        {
            if (HasStateAuthority || replicaDeathApplied || !GetComponent<NetworkCharacterStats>().Dead) return;
            replicaDeathApplied = true;
            foreach (var collider in colliders) if (collider != null) collider.enabled = false;
        }
        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            attack.AttackStarted -= OnAttackStarted;
            attack.AttackFinished -= OnAttackFinished;
            stats.Died -= OnDeath;
            brain.StateChanged -= OnBrainStateChanged;
            if (hasState) NetworkMatchPacing.MatchFor(runner)?.ForgetCombatTarget(Object.Id);
            agent.enabled = false;
        }
        private void OnDisable()
        {
            if (agent != null) agent.enabled = false;
            if (attack != null) attack.Cancel();
        }
    }
}
