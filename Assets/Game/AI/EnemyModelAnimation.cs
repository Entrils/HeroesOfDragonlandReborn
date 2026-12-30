using System;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Stats;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HeroesOfDragonland.AI
{
    [DisallowMultipleComponent]
    public sealed class EnemyModelAnimation : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private AnimationClip idle;
        [SerializeField] private AnimationClip move;
        [SerializeField] private AnimationClip walk, trot, alert;
        [SerializeField] private AnimationClip hit, death, release;
        [SerializeField] private AnimationClip block;
        [SerializeField] private AnimationClip[] attacks = Array.Empty<AnimationClip>();
        [SerializeField] private AnimationClip[] phaseTwo = Array.Empty<AnimationClip>();
        [SerializeField] private float[] contacts = Array.Empty<float>();
        [SerializeField] private float[] phaseTwoContacts = Array.Empty<float>();
        [SerializeField] private bool useAttackReadyPose;
        [SerializeField] private bool faceAttackDirection;
        [SerializeField, Min(0)] private float poseBlendSeconds;

        private EnemyMeleeAttack attack;
        private EnemyBrain brain;
        private float hitStart = float.NegativeInfinity;
        private float deathStart, alertStart;
        private bool alerting;
        private NetworkEnemy network;
        private Combat.CombatDefense defense;
        private Combat.DamageReceiver receiver;
        private CharacterStats stats;
        private SkinnedMeshRenderer bow;
        private int bowDraw = -1;
        private SkinnedMeshRenderer bowLeather;
        private int drawClearance = -1;
        private PlayableGraph graph;
        private AnimationPlayableOutput output;
        private AnimationClipPlayable playable;
        private AnimationClipPlayable outgoingPose;
        private AnimationMixerPlayable poseMixer;
        private float transitionStarted;
        private AnimationClip currentClip;
        private AnimationClip attackClip;
        private float contact;
        private float windup;
        private float lastAge;
        private float recoveryTime = -1;
        private float castPoseRemaining;
        private bool wasInFlight;
        private bool wasWindingUp;
        private bool wasPreparingRush;
        private float rushStart;
        private Vector3 previousPosition;
        private Vector3 restPosition;
        private Quaternion restRotation;
        private bool presentedDeath;
        private EnemyFallPose fall;
        private Vector3 deathDirection;
        private bool execution;
        private float deathSignal = -1;

        internal void PresentFall(Vector3 direction, bool finisher)
        {
            if (!isActiveAndEnabled || !canRecoil) return;
            deathDirection = direction;
            deathSignal = Time.time;
            execution = finisher;
            fall?.Direct(direction, finisher);
        }

        private void RestoreFall()
        {
            fall?.Restore();
            if (presentedDeath && canRecoil && animator)
                animator.transform.SetLocalPositionAndRotation(restPosition, restRotation);
            fall = null;
            presentedDeath = execution = false;
            deathSignal = -1;
        }

        private bool canRecoil;
        private Vector3 recoil, appliedRecoil;
        private double recoilUntil, freezeUntil, nextFreeze;
        private const float RecoilDuration = .19f;

        internal void PresentContact(Vector3 direction, float distance, float pause, bool blocked)
        {
            if (!isActiveAndEnabled || !canRecoil || presentedDeath) return;
            double now = Time.unscaledTimeAsDouble;
            var definition = brain?.Definition;
            float response = definition?.Boss != null ? .36f : definition?.Archetype == EnemyArchetype.Bear ? .58f : 1;
            recoil = animator.transform.parent.InverseTransformDirection(direction.normalized) * (Mathf.Min(distance, .08f) * response);
            recoilUntil = now + RecoilDuration;
            if (pause > 0 && now >= nextFreeze)
            {
                freezeUntil = now + Mathf.Min(pause, .085f) * response;
                nextFreeze = now + .13;
            }
            if (!blocked) hitStart = Time.time + Mathf.Max(0, (float)(freezeUntil - now)) * Time.timeScale;
        }

        private void ApplyRecoil()
        {
            if (!canRecoil) return;
            float t = 1 - Mathf.Clamp01((float)(recoilUntil - Time.unscaledTimeAsDouble) / RecoilDuration);
            float weight = t < .18f ? Mathf.SmoothStep(0, 1, t / .18f) : Mathf.SmoothStep(1, 0, (t - .18f) / .82f);
            appliedRecoil = recoil * weight;
            animator.transform.localPosition += appliedRecoil;
        }

        private void Awake()
        {
            attack = GetComponent<EnemyMeleeAttack>();
            brain = GetComponent<EnemyBrain>();
            network = GetComponent<NetworkEnemy>();
            defense = GetComponent<Combat.CombatDefense>();
            receiver = GetComponent<Combat.DamageReceiver>();
            stats = GetComponent<CharacterStats>();
            if (animator == null)
            {
                enabled = false;
                return;
            }
            canRecoil = animator.transform != transform && animator.transform.IsChildOf(transform)
                && animator.GetComponentInChildren<Collider>(true) == null;
            restPosition = animator.transform.localPosition;
            restRotation = animator.transform.localRotation;
            foreach (var renderer in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                int index = renderer.sharedMesh.GetBlendShapeIndex("BowDraw");
                if (index >= 0) { bow = renderer; bowDraw = index; }
                int clearance = renderer.sharedMesh.GetBlendShapeIndex("DrawClearance");
                if (clearance >= 0) { bowLeather = renderer; drawClearance = clearance; }
            }
        }

        private void OnEnable()
        {
            previousPosition = transform.position;
            animator.applyRootMotion = false;
            // The manually sampled clips can contain humanoid cues. Enemy presentation uses confirmed combat events.
            animator.fireEvents = false;
            graph = PlayableGraph.Create(name + " visual animation");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            output = AnimationPlayableOutput.Create(graph, "Model visual", animator);
            if (poseBlendSeconds > 0)
            {
                poseMixer = AnimationMixerPlayable.Create(graph, 2);
                output.SetSourcePlayable(poseMixer);
            }
            graph.Play();
        }

        private void OnDisable()
        {
            if (canRecoil && animator != null) animator.transform.localPosition -= appliedRecoil;
            appliedRecoil = Vector3.zero;
            recoilUntil = freezeUntil = nextFreeze = 0;
            RestoreFall();
            if (graph.IsValid()) graph.Destroy();
            currentClip = null;
            hitStart = float.NegativeInfinity;
            alerting = false;
            wasWindingUp = false;
            wasPreparingRush = false;
            wasInFlight = false;
            recoveryTime = -1;
            castPoseRemaining = 0;
        }

        private void LateUpdate()
        {
            if (canRecoil) animator.transform.localPosition -= appliedRecoil;
            appliedRecoil = Vector3.zero;
            if (stats != null && stats.IsDead)
            {
                if (!presentedDeath)
                {
                    presentedDeath = true;
                    recoilUntil = freezeUntil = nextFreeze = 0;
                    deathStart = Time.time;
                    hitStart = float.NegativeInfinity;
                    if (currentClip == null) Sample(idle, 0);
                    if (bow != null) bow.SetBlendShapeWeight(bowDraw, 0);
                    if (bowLeather != null) bowLeather.SetBlendShapeWeight(drawClearance, 0);
                }
                // Finishers keep the directional fall, even if the network cue arrives a frame late.
                if (fall == null && canRecoil && (death == null || (execution && Time.time - deathSignal < .35f)))
                {
                    fall = new EnemyFallPose(animator.transform, brain?.Definition?.Archetype ?? EnemyArchetype.Standard);
                    if (Time.time - deathSignal < .35f) fall.Direct(deathDirection, execution);
                }
                if (fall != null) fall.Sample();
                else if (death != null) Sample(death, Mathf.Min(Time.time - deathStart, death.length));
                return;
            }
            if (presentedDeath)
            {
                RestoreFall();
                previousPosition = transform.position;
                wasWindingUp = wasInFlight = false;
                recoveryTime = -1;
                castPoseRemaining = 0;
            }
            if (Time.unscaledTimeAsDouble < freezeUntil)
            {
                previousPosition = transform.position;
                ApplyRecoil();
                return;
            }
            bool replicated = network != null && network.Object != null && network.Object.IsValid;
            if (!replicated && receiver != null && receiver.ActiveStatus != Combat.CombatStatus.None)
            {
                var point = transform.position + Vector3.up * .8f;
                Presentation.Vfx.ImpactBursts.ElementsAt(point)?.Status(receiver.ActiveStatus, point);
            }
            bool preparingRush = replicated ? network.RushOffset != Vector3.zero : brain != null && brain.RushOffset != Vector3.zero;
            if (preparingRush && !wasPreparingRush) rushStart = Time.time;
            wasPreparingRush = preparingRush;
            bool inFlight = replicated ? network.ProjectileInFlight : attack != null && attack.ProjectileInFlight;
            float age = 0;
            bool windingUp = false;
            int index = 0;
            bool secondPhase = false;
            if (replicated && network.AttackSequence > 0)
            {
                double time = network.HasStateAuthority ? network.Runner.LocalRenderTime : network.Runner.RemoteRenderTime;
                age = (float)(time - network.AttackStartTick * (double)network.Runner.DeltaTime);
                windup = network.AttackWindup;
                windingUp = age >= 0 && age < windup &&
                    (network.AttackEndTick == 0 || time < network.AttackEndTick * (double)network.Runner.DeltaTime);
                index = network.AttackIndex;
                secondPhase = network.AttackPhase is BossPhase.PhaseTwo or BossPhase.FinalStand;
            }
            else if (attack != null && attack.IsBusy)
            {
                age = attack.AttackElapsed;
                windup = attack.Windup;
                windingUp = age < windup;
                index = attack.AttackIndex;
                secondPhase = GetComponent<BossEncounter>() is { Phase: BossPhase.PhaseTwo or BossPhase.FinalStand };
            }
            windingUp &= !inFlight;

            float distance = Vector3.Distance(transform.position, previousPosition);
            float speed = distance / Mathf.Max(.0001f, Time.deltaTime);
            var state = replicated ? network.State : brain != null ? brain.State : EnemyState.Idle;
            if (state == EnemyState.Alert && !alerting) alertStart = Time.time;
            alerting = state == EnemyState.Alert;
            previousPosition = transform.position;
            float progress = windingUp ? Mathf.Clamp01(age / windup) : 0;
            if (preparingRush && alert != null)
            {
                recoveryTime = -1;
                Sample(alert, alert.length * Mathf.Clamp01((Time.time - rushStart) / EnemyCombatTactics.RushWarning));
            }
            else if (windingUp)
            {
                castPoseRemaining = 0;
                hitStart = float.NegativeInfinity;
                var clips = secondPhase && phaseTwo.Length > 0 ? phaseTwo : attacks;
                var timing = secondPhase && phaseTwo.Length > 0 ? phaseTwoContacts : contacts;
                attackClip = clips.Length == 0 ? null : clips[index % clips.Length];
                contact = attackClip == null ? 0 : attackClip.length * (timing.Length == 0 ? 1 : timing[index % timing.Length]);
                if (faceAttackDirection && attack != null)
                {
                    Vector3 forward = replicated ? network.AttackForward : attack.AttackForward;
                    forward.y = 0;
                    if (forward.sqrMagnitude > .001f) animator.transform.rotation = Quaternion.LookRotation(forward);
                }
                Sample(attackClip ?? idle, contact * progress);
                recoveryTime = -1;
            }
            else
            {
                if (release == null && inFlight && !wasInFlight && bow == null && useAttackReadyPose && attackClip != null)
                    castPoseRemaining = .12f;
                if (wasWindingUp && attackClip != null && windup - lastAge <= Mathf.Max(Time.deltaTime * 2, .08f))
                {
                    if (release != null) { attackClip = release; recoveryTime = 0; }
                    else recoveryTime = contact;
                }
                if (castPoseRemaining > 0)
                {
                    Sample(attackClip, contact);
                    castPoseRemaining -= Time.deltaTime;
                }
                else if (recoveryTime >= 0 && attackClip != null && recoveryTime < attackClip.length)
                {
                    Sample(attackClip, recoveryTime);
                    recoveryTime += Time.deltaTime;
                }
                else
                {
                    bool blocking = replicated ? network.Blocking : defense != null && defense.IsBlocking;
                    if (blocking && block != null) Sample(block, Time.time % block.length);
                    else if (hit != null && Time.time - hitStart < hit.length) Sample(hit, Mathf.Max(0, Time.time - hitStart));
                    else if (alerting && alert != null) Sample(alert, Mathf.Min(Time.time - alertStart, alert.length));
                    else if (distance > .001f && move != null)
                    {
                        var gait = state == EnemyState.Chase ? move : walk != null && speed < 2.2f ? walk
                            : trot != null && speed < 4f ? trot : move;
                        Sample(gait, Time.time % gait.length);
                    }
                    else if (useAttackReadyPose && attacks.Length > 0) Sample(attacks[0], 0);
                    else if (idle != null) Sample(idle, Time.time % idle.length);
                }
            }
            if (bow != null) bow.SetBlendShapeWeight(bowDraw, 100 * progress);
            if (bowLeather != null) bowLeather.SetBlendShapeWeight(drawClearance, 100 * progress);
            wasWindingUp = windingUp;
            wasInFlight = inFlight;
            lastAge = age;
            ApplyRecoil();
        }

        private void Sample(AnimationClip clip, float time)
        {
            if (clip == null) return;
            if (clip != currentClip)
            {
                if (outgoingPose.IsValid()) graph.DestroyPlayable(outgoingPose);
                if (playable.IsValid())
                {
                    if (poseMixer.IsValid())
                    {
                        graph.Disconnect(poseMixer, 0);
                        outgoingPose = playable;
                        graph.Connect(outgoingPose, 0, poseMixer, 1);
                        transitionStarted = Time.time;
                    }
                    else graph.DestroyPlayable(playable);
                }
                playable = AnimationClipPlayable.Create(graph, clip);
                playable.SetSpeed(0);
                if (poseMixer.IsValid()) graph.Connect(playable, 0, poseMixer, 0);
                else output.SetSourcePlayable(playable);
                currentClip = clip;
            }
            if (poseMixer.IsValid())
            {
                float weight = outgoingPose.IsValid()
                    ? Mathf.SmoothStep(0, 1, (Time.time - transitionStarted) / poseBlendSeconds) : 1;
                poseMixer.SetInputWeight(0, weight);
                poseMixer.SetInputWeight(1, 1 - weight);
                if (weight >= 1 && outgoingPose.IsValid()) graph.DestroyPlayable(outgoingPose);
            }
            playable.SetTime(time);
            graph.Evaluate(0);
        }
    }
}
