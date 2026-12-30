using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Items;
using UnityEngine;

namespace HeroesOfDragonland.Presentation
{
    public sealed partial class CharacterVisual
    {
        private WeaponDefinition feedbackWeapon;
        private MeleeAttackDefinition feedbackMove;
        private GameObject tracedWeapon;
        private TrailRenderer swingTrail;
        private Vector3 trailTip;
        private int trailSequence, swingCueSequence, lastAttackPhase = -1;
        private bool resampleAttack;
        private double freezeUntil, recoverFromFreeze;
        private float actionPlayback = 1;
        private bool frozen;
        private readonly CombatContactMotion contacts = new();
        private CharacterGrounding grounding;
        private Vector3 appliedOffset;
        private Quaternion restRollRotation;
        private bool turnedForRoll;
        private float rollYaw;
        private Transform spineBone, chestBone;
        private Quaternion restSpine, restChest;
        private bool canOffset, bent;
        private float anticipation;
        private Transform forearm, wrist;
        private Quaternion restArm, restWrist;
        private bool aligned;
        private Vector3 swordContact;
        private double alignUntil;
        private int alignSequence;
#if UNITY_EDITOR
        public int RenderedContacts { get; private set; }
        public DamageImpactCue LastContact { get; private set; }
        public float WindupWeight => anticipation;
#endif

        private void BindCombatPose()
        {
            spineBone = animator.GetBoneTransform(HumanBodyBones.Spine);
            chestBone = animator.GetBoneTransform(HumanBodyBones.Chest);
            forearm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            wrist = animator.GetBoneTransform(HumanBodyBones.RightHand);
            canOffset = transform.parent != null && GetComponentInParent<DamageReceiver>() is { } receiver
                && receiver.transform != transform && GetComponentInChildren<Collider>(true) == null;
        }

        internal void PresentFinisher()
        {
            if (!isActiveAndEnabled || !State.HeavyAttack || State.Dead || !swingTrail ||
                trailSequence != State.ActionSequence || !tracedWeapon) return;
            swingTrail.time = .24f;
            swingTrail.startWidth = Mathf.Max(.135f, swingTrail.startWidth * 1.2f);
            swingTrail.startColor = new Color(1f, .78f, .36f, .94f);
            swingTrail.endColor = new Color(.83f, .08f, .015f, 0);
        }

        internal void PresentContact(Vector3 direction, float recoil, float pause)
            => Respond(DamageImpactCue.MeleeHit, direction, recoil, pause, false);

        internal void PresentStrike(DamageImpactCue cue, DamageImpact impact, float recoil, float pause)
        {
            Respond(cue, impact.Direction, recoil, pause, true);
            if (!canOffset || !isActiveAndEnabled || State.Dead || impact.Weapon != ImpactWeapon.Sword ||
                !tracedWeapon || !wrist || !forearm || !tracedWeapon.transform.IsChildOf(wrist)) return;
            // A sweeping strike may contact several actors. Follow the first contact only.
            if (alignSequence == trailSequence && alignUntil > Time.unscaledTimeAsDouble) return;
            alignSequence = trailSequence;
            swordContact = impact.Point;
            alignUntil = Time.unscaledTimeAsDouble + .12;
        }

        internal void Respond(DamageImpactCue cue, Vector3 direction, float recoil, float pause, bool attacker)
        {
            if (!isActiveAndEnabled || animator == null || State.Dead) return;
            var now = Time.unscaledTimeAsDouble;
            if (pause > 0 && now >= recoverFromFreeze && CharacterAnimationModel.Layer(Action) == CharacterAnimationModel.CombatLayer)
            {
                freezeUntil = now + Mathf.Min(pause, .085f);
                recoverFromFreeze = now + .13;
                frozen = true;
                animator.SetFloat("ActionSpeed", 0);
            }

            if (recoil > 0 && canOffset)
            {
                contacts.Add(now, cue, transform.InverseTransformDirection(direction), recoil, attacker);
#if UNITY_EDITOR
                RenderedContacts++;
                LastContact = cue;
#endif
            }
        }

        // Remove the previous additive pose before Animator evaluates this frame.
        private void Update() => RestorePose();

        private void RestorePose()
        {
            if (turnedForRoll)
            {
                transform.localRotation = restRollRotation;
                turnedForRoll = false;
            }
            grounding?.Restore();
            if (appliedOffset != Vector3.zero) transform.localPosition -= appliedOffset;
            appliedOffset = Vector3.zero;
            if (aligned)
            {
                if (forearm) forearm.localRotation = restArm;
                if (wrist) wrist.localRotation = restWrist;
                aligned = false;
            }
            if (!bent) return;
            if (spineBone) spineBone.localRotation = restSpine;
            if (chestBone) chestBone.localRotation = restChest;
            bent = false;
        }

        // The clip tumbles forward. Turn only the visual child so lock-on,
        // collision, and the authoritative facing remain independent of travel.
        private void FaceRoll()
        {
            Vector3 direction = State.DodgeDirection;
            direction.y = 0;
            if (!canOffset || direction.sqrMagnitude < .0001f || State.ActionDuration <= 0) return;
            float phase = Mathf.Clamp01(State.ActionAge / State.ActionDuration);
            float weight = Mathf.SmoothStep(0, 1, Mathf.Min(phase / .22f, (1 - phase) / .24f));
            float yaw = Vector3.SignedAngle(transform.forward, direction, Vector3.up);
            // Stay on the same side of 180 degrees if lock-on crosses directly behind.
            rollYaw += Mathf.DeltaAngle(rollYaw, yaw);
            restRollRotation = transform.localRotation;
            transform.rotation = Quaternion.AngleAxis(rollYaw * weight, Vector3.up) * transform.rotation;
            turnedForRoll = true;
        }

        private void LateUpdate()
        {
            double now = Time.unscaledTimeAsDouble;
            if (frozen && (now >= freezeUntil || State.Dead)) RestoreSpeed();
            Vector3 posture = grounding != null && hadSnapshot
                ? grounding.Apply(State, landing, Time.deltaTime) : Vector3.zero;
            if (Action == CharacterAction.Dodge) FaceRoll();
            else rollYaw = 0;
            if (State.Dead || State.Dodging)
            {
                contacts.Clear();
                alignUntil = 0;
                return;
            }
            contacts.Sample(now, out var shift, out var angles);
            angles += posture;
            if (canOffset && shift.sqrMagnitude > .00000001f)
            {
                appliedOffset = transform.localRotation * shift;
                transform.localPosition += appliedOffset;
            }
            if (anticipation > 0)
            {
                float coil = anticipation * (State.HeavyAttack ? 1 : .55f);
                angles += new Vector3(-3.5f, feedbackWeapon.Archetype == WeaponArchetype.Spear ? 3 : 8, 2) * coil;
            }
            if (angles.sqrMagnitude > .0001f && spineBone)
            {
                bent = true;
                restSpine = spineBone.localRotation;
                if (chestBone) restChest = chestBone.localRotation;
                var axis = transform.TransformDirection(angles).normalized;
                float bend = Mathf.Min(18, angles.magnitude);
                spineBone.rotation = Quaternion.AngleAxis(bend * (chestBone ? .4f : 1), axis) * spineBone.rotation;
                if (chestBone) chestBone.rotation = Quaternion.AngleAxis(bend * .6f, axis) * chestBone.rotation;
            }
            if (tracedWeapon && swingTrail)
            {
                if (now < alignUntil && alignSequence == trailSequence && !State.HitReacting)
                    AlignSword(Mathf.SmoothStep(0, 1, (float)(alignUntil - now) / .085f));
                var tip = tracedWeapon.transform.TransformPoint(trailTip);
                swingTrail.transform.position = tip;
                if (anticipation > 0 && !frozen)
                    Vfx.ImpactBursts.Windup(tip, anticipation, State.HeavyAttack);
            }
        }

        private void AlignSword(float weight)
        {
            var blade = tracedWeapon.transform.TransformPoint(trailTip) - wrist.position;
            var toContact = swordContact - wrist.position;
            if (blade.sqrMagnitude < .04f || toContact.sqrMagnitude < .04f ||
                toContact.sqrMagnitude > blade.sqrMagnitude * 2.25f) return;
            // Split the correction along the arm. Keep both the grip and the gameplay hitbox fixed.
            restArm = forearm.localRotation;
            restWrist = wrist.localRotation;
            aligned = true;
            var delta = Quaternion.FromToRotation(blade, toContact);
            forearm.rotation = Quaternion.RotateTowards(Quaternion.identity, delta, 12 * weight) * forearm.rotation;
            blade = tracedWeapon.transform.TransformPoint(trailTip) - wrist.position;
            delta = Quaternion.FromToRotation(blade, swordContact - wrist.position);
            wrist.rotation = Quaternion.RotateTowards(Quaternion.identity, delta, 26 * weight) * wrist.rotation;
        }

        private void RestoreSpeed()
        {
            if (frozen && animator != null) animator.SetFloat("ActionSpeed", actionPlayback);
            resampleAttack |= frozen;
            frozen = false;
        }

        private void OnDisable()
        {
            rollYaw = 0;
            RestoreSpeed();
            RestorePose();
            grounding?.Reset();
            contacts.Clear();
            anticipation = 0;
            alignUntil = 0;
            recoverFromFreeze = 0;
            if (swingTrail != null) { swingTrail.emitting = false; swingTrail.Clear(); }
            tracedWeapon = null;
            swingCueSequence = trailSequence = 0;
            lastAttackPhase = -1;
        }

        private void SetFeedbackMove(WeaponDefinition weapon, bool heavy, int index)
        {
            feedbackWeapon = weapon;
            feedbackMove = weapon != null ? weapon.Moveset?.GetMove(heavy, index)?.Profile
                ?? weapon.AttackAnimationSet?.CombatProfile : null;
        }

        private float AttackSample(CharacterVisualState state, out float rate, out int phase)
        {
            rate = 1;
            phase = -1;
            if (feedbackMove == null || feedbackMove.AttackDuration <= 0 || state.ActionDuration <= 0) return -1;
            float progress = Mathf.Clamp01(state.ActionAge / state.ActionDuration);
            float start = feedbackMove.ActiveStartTime / feedbackMove.AttackDuration;
            float end = feedbackMove.ActiveEndTime / feedbackMove.AttackDuration;
            // Map the authored contact and follow-through poses onto the accepted active window.
            var profile = WeaponProfile();
            float contactPose = Mathf.Clamp(profile?.contactPose ?? .4f, .15f, .55f);
            float followThroughPose = Mathf.Clamp(profile?.followThroughPose ?? .7f, .56f, .9f);
            if (progress < start)
            {
                // Reserve the final third for acceleration into the original contact pose.
                float windup = progress / Mathf.Max(.001f, start);
                bool release = windup >= .65f;
                float held = state.HeavyAttack ? .42f : .54f;
                phase = release ? 3 : 0;
                float slope = release ? (1 - held) / .35f : held / .65f;
                rate = contactPose * slope / Mathf.Max(.001f, start);
                return contactPose * (release ? held + (windup - .65f) * slope : windup * slope);
            }
            if (progress < end)
            {
                phase = 1;
                rate = (followThroughPose - contactPose) / Mathf.Max(.01f, end - start);
                return contactPose + (progress - start) * rate;
            }
            phase = 2;
            rate = (1 - followThroughPose) / Mathf.Max(.01f, 1 - end);
            return followThroughPose + (progress - end) * rate;
        }

        private void UpdateTrail(CharacterVisualState state, bool attacking)
        {
            bool draw = attacking && feedbackMove != null && feedbackWeapon != null
                && feedbackWeapon.Archetype != WeaponArchetype.Bow && state.ActionDuration > 0 && feedbackMove.AttackDuration > 0;
            anticipation = 0;
            if (draw)
            {
                float progress = state.ActionAge / state.ActionDuration;
                float start = feedbackMove.ActiveStartTime / feedbackMove.AttackDuration;
                if (progress >= 0 && progress < start)
                {
                    float t = progress / start;
                    anticipation = t < .65f ? Mathf.SmoothStep(0, 1, t / .65f) : Mathf.SmoothStep(1, 0, (t - .65f) / .35f);
                }
                draw = progress >= start
                    && progress < feedbackMove.ActiveEndTime / feedbackMove.AttackDuration;
            }

            if (draw && swingCueSequence != state.ActionSequence)
            {
                swingCueSequence = state.ActionSequence;
                PresentationCue?.Invoke(CharacterAnimationCue.Swing);
            }

            bool track = draw || anticipation > 0;
            var weapon = track ? GetAttachment(CharacterSocket.RightHand) : tracedWeapon;
            if (track && weapon != null)
            {
                if (swingTrail == null)
                {
                    var material = CombatFeedbackProfiles.Current?.TrailMaterial;
                    if (material == null) return;
                    var tip = new GameObject("Weapon Swing Trail");
                    tip.transform.SetParent(transform, false);
                    swingTrail = tip.AddComponent<TrailRenderer>();
                    swingTrail.emitting = false;
                    swingTrail.sharedMaterial = material;
                    swingTrail.startWidth = .085f;
                    swingTrail.endWidth = 0;
                    swingTrail.minVertexDistance = .035f;
                    swingTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    swingTrail.receiveShadows = false;
                }
                if (weapon != tracedWeapon || trailSequence != state.ActionSequence)
                {
                    swingTrail.Clear();
                    tracedWeapon = weapon;
                    trailSequence = state.ActionSequence;
                    trailTip = FindWeaponTip(weapon);
                    var profile = WeaponProfile();
                    swingTrail.startWidth = profile.trailWidth * (state.HeavyAttack ? 1.18f : 1);
                    swingTrail.time = profile.trail;
                    swingTrail.startColor = profile.trailColor;
                    swingTrail.endColor = new Color(profile.trailColor.r, profile.trailColor.g, profile.trailColor.b, 0);
                }
            }
            if (swingTrail == null) return;
            swingTrail.emitting = draw && weapon != null && !frozen;
            if (state.Dead || state.Dodging || state.Staggered || state.HitReacting || weapon == null || weapon.transform.parent != rightHand)
            {
                swingTrail.emitting = false;
                swingTrail.Clear();
                tracedWeapon = null;
            }
        }

        private CombatFeedbackProfiles.Profile WeaponProfile() => CombatFeedbackProfiles.Current?.Resolve(
            DamageImpactCue.MeleeHit, WeaponKind(),
            feedbackWeapon?.Archetype == WeaponArchetype.Greataxe ? ContactFlags.Greataxe : ContactFlags.None);

        private ImpactWeapon WeaponKind() => feedbackWeapon?.Archetype switch
        {
            WeaponArchetype.Greatsword or WeaponArchetype.Greataxe => ImpactWeapon.Greatsword,
            WeaponArchetype.Spear => ImpactWeapon.Spear,
            WeaponArchetype.Staff => ImpactWeapon.Staff,
            _ => ImpactWeapon.Sword
        };

        private static Vector3 FindWeaponTip(GameObject weapon)
        {
            foreach (var socket in weapon.GetComponentsInChildren<Transform>(true))
                if (socket.name == "Socket_Tip") return weapon.transform.InverseTransformPoint(socket.position);
            var grip = weapon.transform.position;
            Vector3 tip = grip;
            foreach (var renderer in weapon.GetComponentsInChildren<MeshRenderer>())
            {
                var bounds = renderer.localBounds;
                var extents = bounds.extents;
                Vector3 axis = extents.x > extents.y
                    ? (extents.x > extents.z ? Vector3.right * extents.x : Vector3.forward * extents.z)
                    : (extents.y > extents.z ? Vector3.up * extents.y : Vector3.forward * extents.z);
                Vector3 first = renderer.transform.TransformPoint(bounds.center + axis);
                Vector3 second = renderer.transform.TransformPoint(bounds.center - axis);
                if ((first - grip).sqrMagnitude > (tip - grip).sqrMagnitude) tip = first;
                if ((second - grip).sqrMagnitude > (tip - grip).sqrMagnitude) tip = second;
            }
            return weapon.transform.InverseTransformPoint(tip);
        }
    }
}
