using Fusion;
using HeroesOfDragonland.Teams;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    // Server arena motor. Action components own costs and action state.
    [RequireComponent(typeof(NetworkObject), typeof(NetworkTransform))]
    public sealed partial class NetworkTestPlayer : NetworkBehaviour
    {
        [SerializeField, Min(0.1f)] private float movementSpeed = 5f;
        [SerializeField, Min(1f)] private float arenaHalfExtent = 18f;
        [Networked] public TeamId Team { get; private set; }
        [Networked] public int ParticipantNumber { get; private set; }
        [Networked] public int MatchGold { get; private set; }
        [Networked] public int SpawnLane { get; private set; }
        [Networked] public NetworkBool Suspended { get; private set; }
        public bool IsSuspended => Suspended;
        private bool appliedSuspended;
        private Collider[] suspendedColliders;
        private Renderer[] suspendedRenderers;
        private bool[] colliderStates, rendererStates;
        [Networked] public NetworkBool IsBot { get; private set; }
        private DeveloperBotBrain botBrain;
        public DeveloperBotBrain BotBrain => botBrain;
        private NetworkCharacterStats networkStats;
        private NetworkPlayerCombat combat;
        private NetworkPlayerDodge dodge;
        private readonly ArenaJump jump = new();
        private Vector3 pullRemaining;

        internal void RequestPull(Vector3 offset)
        {
            if (HasStateAuthority && Runner.IsServer) pullRemaining = offset;
        }
        private readonly ServerInputContinuity inputContinuity = new();
        private void Awake()
        {
            networkStats = GetComponent<NetworkCharacterStats>();
            combat = GetComponent<NetworkPlayerCombat>();
            dodge = GetComponent<NetworkPlayerDodge>();
        }

        internal void Initialize(TeamId team, int number, int lane, bool bot = false)
        {
            if (!Runner.IsServer) return;
            Team = team;
            ParticipantNumber = number;
            SpawnLane = lane;
            IsBot = bot;
            PingMilliseconds = -1;
            // A new round creates a new avatar. Respawn and reconnect reuse this one.
            MatchGold = NetworkMatchPacing.BalanceFor(Runner)?.Gold.Starting ?? 0;
        }

        internal void AwardGold(int amount, string source)
        {
            if (!HasStateAuthority || !Runner.IsServer || NetworkMatchPacing.MatchFor(Runner) is not { CanPlay: true }) return;
            int before = MatchGold;
            MatchGold = MatchGoldRules.Credit(before, amount);
            NetworkMatch.TrackFrequency(this, TelemetryFrequency.GoldEarned, source, MatchGold - before);
        }

        public override void Spawned()
        {
            sentAppearance = false;
            Object.ForceRemoteRenderTimeframe = !HasStateAuthority;
            name = (IsBot ? "Bot " : "Player ") + ParticipantNumber + " (" + Team + ")";
            if (Runner.IsServer && IsBot) botBrain = new DeveloperBotBrain(this);
            Debug.Log("[Multiplayer] spawned participant=" + ParticipantNumber
                + " object=" + Object.Id + " inputOwner=" + Object.InputAuthority
                + " team=" + Team + " local=" + HasInputAuthority, this);
        }

        public override void FixedUpdateNetwork()
        {
            // Foundation only: server motion, interpolated clients. Prediction is a later milestone.
            if (!Runner.IsServer || !HasStateAuthority || combat == null || !combat.IsAdmitted()) return;
            if (!GetInput(out NetworkPlayerInput input)) input = default;
            if (IsBot)
            {
                input = botBrain != null ? botBrain.Tick(Runner.DeltaTime) : default;
                input.HasSample = true;
            }
            else
            {
                if (input.HasSample && (!ValidDirection(input.Move) || !ValidDirection(input.Facing)))
                {
                    ServerActionAudit.Record(Runner, Object.InputAuthority, ServerRejection.MovementVector);
                    // Consume the counters without starting an action from malformed movement.
                    input.SuppressAttacks = true;
                }
                input = inputContinuity.Resolve(input, Runner.DeltaTime, out bool rebaseline);
                if (rebaseline)
                {
                    jump.ResetInput();
                    combat.ResetConnectionInput();
                    dodge?.ResetConnectionInput();
                }
            }
            Vector2 move = Sanitize(input.Move);
            input.Facing = Sanitize(input.Facing);
            Vector3 direction = new Vector3(move.x, 0, move.y);
            Vector3 facing = input.Facing.sqrMagnitude > 0.0001f
                ? new Vector3(input.Facing.x, 0, input.Facing.y).normalized
                : direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward;
            // A guard release and a roll can arrive in the same input sample.
            if (input.HasSample && !input.Block && combat.Blocking) combat.ReleaseGuard();
            if (dodge != null) dodge.TickIntent(input, direction, facing, input.HasSample, jump.Airborne);
            // Consume attack press counters even while dead/paused, so rejected input cannot replay after revival.
            combat.TickIntent(input, facing, dodge != null && dodge.Busy, input.HasSample);
            bool jumpRequested = jump.ReadPress(input.JumpPress, input.HasSample, input.SuppressAttacks);
            if (!NetworkMatch.AllowsGameplay(Runner) || (networkStats != null && networkStats.Dead))
            {
                pullRemaining = default;
                CancelJump();
                return;
            }
            bool dodging = dodge != null && dodge.Busy;
            Vector3 offset = dodging ? dodge.StepDisplacement()
                : direction * (movementSpeed * combat.MovementMultiplier * (GetComponent<NetworkInventory>()?.RunMultiplier ?? 1f) * Runner.DeltaTime);
            if (dodging) pullRemaining = default;
            else
            {
                Vector3 pull = Vector3.ClampMagnitude(pullRemaining, 6 * Runner.DeltaTime);
                pullRemaining -= pull;
                offset += combat.ArtStep(Runner.DeltaTime) + pull;
            }
            Vector3 position = transform.position + Sweep(offset * combat.DeployableMovementMultiplier, !dodging);
            position.x = Mathf.Clamp(position.x, -arenaHalfExtent, arenaHalfExtent);
            position.z = Mathf.Clamp(position.z, -arenaHalfExtent, arenaHalfExtent);
            var spawnService = Runner.GetComponentInParent<TeamSpawnService>();
            if (spawnService != null) position = spawnService.ConstrainPlayerMovement(Team, transform.position, position);
            if (jumpRequested && !dodging && !combat.IsBusy && !combat.ActionsBlocked
                && combat.DeployableMovementMultiplier > 0 && GetComponent<HeroesOfDragonland.Abilities.AbilityCaster>()?.IsCasting != true
                && HasGround(position))
                jump.Start(position.y);
            if (jump.Airborne)
            {
                float nextY = jump.Advance(position.y, Runner.DeltaTime);
                if (nextY > position.y)
                {
                    Physics.SyncTransforms();
                    var rise = SweepSegment(position, Vector3.up * (nextY - position.y), out var ceiling);
                    if (ceiling.collider != null) { jump.HitCeiling(); nextY = position.y + rise.y; }
                }
                position.y = nextY;
            }
            transform.position = position;
            facing = dodge != null && dodge.Busy ? dodge.Facing : combat.IsBusy ? combat.ActionFacing : facing;
            if (GetComponent<HeroesOfDragonland.Combat.ParryDefense>() is { IsBusy: true } parry) facing = parry.Facing;
            transform.rotation = Quaternion.LookRotation(facing);
        }

        internal bool CanTravelTo(Watchtower tower)
        {
            if (!Runner.IsServer || !HasStateAuthority || !NetworkParticipant.IsAdmitted(Object) ||
                !tower || !combat || !NetworkMatch.AllowsGameplay(Runner) || networkStats.Dead) return false;
            bool busy = combat.IsBusy || combat.ActionsBlocked || (dodge != null && dodge.Busy) ||
                combat.DeployableMovementMultiplier <= 0 || GetComponent<HeroesOfDragonland.Abilities.AbilityCaster>()?.IsCasting == true ||
                GetComponent<NetworkPlayerRespawn>() is { IsSpawnProtected: true };
            return WatchtowerRules.CanTravel(tower.Team, Team, WatchtowerRules.Durability - tower.Health,
                !jump.Airborne && HasGround(transform.position), busy);
        }

        internal void TravelToTower(Vector3 destination)
        {
            ResetConnectionInput();
            GetComponent<NetworkTransform>().Teleport(destination,
                Quaternion.LookRotation(Team == TeamId.TeamA ? Vector3.back : Vector3.forward));
            Physics.SyncTransforms();
        }

        internal void ResetConnectionInput()
        {
            pullRemaining = default;
            jump.ResetInput();
            inputContinuity.Reset();
            combat?.ResetConnectionInput();
            dodge?.ResetConnectionInput();
        }

        internal void SetSuspended(bool value)
        {
            if (!Runner.IsServer || !HasStateAuthority) return;
            if (value) CancelJump();
            ResetConnectionInput();
            Suspended = value;
            ApplySuspension();
        }
        private void CancelJump()
        {
            if (!jump.Airborne) return;
            var position = transform.position;
            position.y = jump.GroundY;
            transform.position = position;
            jump.Land();
        }

        private RaycastHit[] groundHits = new RaycastHit[8];
        private RaycastHit[] movementHits = new RaycastHit[12];

        internal bool HasGround(Vector3 position)
        {
            var origin = position - Vector3.up * .85f;
            int count;
            while ((count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, .4f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == groundHits.Length)
                System.Array.Resize(ref groundHits, groundHits.Length * 2);
            for (int i = 0; i < count; ++i)
            {
                var hit = groundHits[i];
                if (hit.normal.y > .5f && hit.transform != transform && !hit.transform.IsChildOf(transform)) return true;
            }
            return false;
        }

        private void ApplySuspension()
        {
            if (appliedSuspended == (bool)Suspended) return;
            appliedSuspended = Suspended;
            if (Suspended)
            {
                suspendedColliders = GetComponentsInChildren<Collider>(true);
                suspendedRenderers = GetComponentsInChildren<Renderer>(true);
                colliderStates = new bool[suspendedColliders.Length]; rendererStates = new bool[suspendedRenderers.Length];
                for (int i = 0; i < suspendedColliders.Length; i++) { colliderStates[i] = suspendedColliders[i].enabled; suspendedColliders[i].enabled = false; }
                for (int i = 0; i < suspendedRenderers.Length; i++) { rendererStates[i] = suspendedRenderers[i].enabled; suspendedRenderers[i].enabled = false; }
            }
            else
            {
                if (suspendedColliders != null) for (int i = 0; i < suspendedColliders.Length; i++) if (suspendedColliders[i] != null) suspendedColliders[i].enabled = colliderStates[i];
                if (suspendedRenderers != null) for (int i = 0; i < suspendedRenderers.Length; i++) if (suspendedRenderers[i] != null) suspendedRenderers[i].enabled = rendererStates[i];
            }
        }
        public override void Render()
        {
            ApplySuspension();
            SubmitLocalAppearance();
        }

        internal static bool ValidDirection(Vector2 value) => float.IsFinite(value.x) && float.IsFinite(value.y)
            && value.sqrMagnitude <= 1.001f;

        private static Vector2 Sanitize(Vector2 value)
            => ValidDirection(value) ? Vector2.ClampMagnitude(value, 1f) : Vector2.zero;

        // Matches the test capsule. Sweep prevents a roll tunnelling through a wall
        // or another avatar; no client transform or collision report is accepted.
        private Vector3 Sweep(Vector3 offset, bool allowSlide)
        {
            if (offset.sqrMagnitude == 0) return Vector3.zero;
            Physics.SyncTransforms();
            var origin = transform.position;
            Vector3 travelled = SweepSegment(origin, offset, out var contact);
            if (!allowSlide || contact.collider == null || contact.collider.attachedRigidbody != null)
                return travelled;

            var normal = new Vector3(contact.normal.x, 0, contact.normal.z).normalized;
            Vector3 remainder = offset - travelled;
            float inward = Vector3.Dot(remainder, normal);
            if (inward >= 0) return travelled;
            Vector3 alongWall = remainder - normal * inward;
            return travelled + SweepSegment(origin + travelled, alongWall, out _);
        }

        // A camp reward can spawn around an avatar. Only the already overlapping chest
        // may be crossed while leaving it. A cast from outside still stops at the box.
        internal static bool OverlapsSpawnedChest(RaycastHit hit, Vector3 origin)
        {
            if (hit.distance > 0 || !hit.collider.TryGetComponent<NetworkLootChest>(out _)) return false;
            var lower = origin - Vector3.up * .5f;
            return (hit.collider.ClosestPoint(lower) - lower).sqrMagnitude < .48f * .48f;
        }

        private Vector3 SweepSegment(Vector3 origin, Vector3 offset, out RaycastHit contact)
        {
            contact = default;
            float distance = offset.magnitude;
            if (distance < .00001f) return Vector3.zero;
            float allowed = distance;
            // Keep the landing footprint clear on the flat battlefield, including low cover and gates.
            Vector3 lower = origin - Vector3.up * .5f;
            if (jump.Airborne && offset.y == 0) lower.y = jump.GroundY - .5f;
            int count;
            while ((count = Physics.CapsuleCastNonAlloc(origin + Vector3.up * .5f, lower, .48f,
                offset / distance, movementHits, distance + .02f, ~0, QueryTriggerInteraction.Ignore)) == movementHits.Length)
                System.Array.Resize(ref movementHits, movementHits.Length * 2);
            for (int i = 0; i < count; ++i)
            {
                var hit = movementHits[i];
                if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
                if (OverlapsSpawnedChest(hit, origin)) continue;
                if (hit.collider.TryGetComponent<FortressPassage>(out var passage) && passage.Admits(Team)) continue;
                float clearance = Mathf.Max(0, hit.distance - 0.02f);
                if (clearance >= allowed) continue;
                allowed = clearance;
                contact = hit;
            }
            return offset / distance * allowed;
        }
    }
}
