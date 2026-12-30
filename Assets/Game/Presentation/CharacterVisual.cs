using System;
using System.Collections.Generic;
using UnityEngine;

namespace HeroesOfDragonland.Presentation
{
    public enum CharacterSocket { RightHand, LeftHand, Back, Head, Chest }
    public struct CharacterVisualState
    {
        public float Speed;
        public Vector2 LocalVelocity;
        public Vector3 DodgeDirection;
        public bool Dead, Attacking, Dodging, Blocking, Staggered, LockedOn;
        public float ActionSpeed;
        public bool Airborne, HeavyAttack, HitReacting;
        public float VerticalSpeed, ActionAge, ActionDuration;
        public int ActionSequence;
    }

    // Owns presentation only. This component never moves the gameplay root or applies damage.
    [DefaultExecutionOrder(320), DisallowMultipleComponent]
    public sealed partial class CharacterVisual : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private CharacterAnimationLibrary animationLibrary;
        [SerializeField] private SkinnedMeshRenderer[] bodyRenderers;
        [SerializeField] private Transform rightHand, leftHand, back, head, chest;
        private readonly Dictionary<CharacterSocket, GameObject> attachments = new();
        private MaterialPropertyBlock tint;
        public Animator Animator => animator;
        public CharacterVisualState State { get; private set; }
        public CharacterMotion Motion {get;private set;}
        public CharacterAction Action {get;private set;}
        public CharacterAirState AirState {get;private set;}
        public CharacterAnimationLibrary AnimationLibrary=>animationLibrary;
        public event Action<CharacterAnimationCue> PresentationCue;
        private float landing;
        private bool hadSnapshot,wasAirborne;
        private int lastSequence;
        private AnimatorOverrideController weaponController;
        private AnimationClip shownLight, shownHeavy;
        public void SetWeaponPresentation(HeroesOfDragonland.Items.WeaponDefinition weapon, bool heavy, int index)
        {
            if (animator == null || animationLibrary == null) return;
            SetFeedbackMove(weapon, heavy, index);
            var light = weapon != null ? weapon.Moveset != null ? weapon.Moveset.GetAnimation(false, heavy ? 0 : index)
                : weapon.AttackAnimationSet?.LightAttack : null;
            var strong = weapon != null ? weapon.Moveset != null ? weapon.Moveset.GetAnimation(true, 0)
                : weapon.AttackAnimationSet?.HeavyAttack : null;
            if (shownLight == light && shownHeavy == strong) return;
            if (weaponController == null)
            {
                var baseController = animator.runtimeAnimatorController;
                if (baseController == null) return;
                weaponController = new AnimatorOverrideController(baseController);
                animator.runtimeAnimatorController = weaponController;
            }
            shownLight = light; shownHeavy = strong;
            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            var originalLight = animationLibrary.Get(CharacterMotion.LightAttack);
            var originalHeavy = animationLibrary.Get(CharacterMotion.HeavyAttack);
            if (originalLight != null) overrides.Add(new KeyValuePair<AnimationClip, AnimationClip>(originalLight, light ?? originalLight));
            if (originalHeavy != null) overrides.Add(new KeyValuePair<AnimationClip, AnimationClip>(originalHeavy, strong ?? originalHeavy));
            weaponController.ApplyOverrides(overrides);
        }
        private void OnDestroy() { if (weaponController != null) Destroy(weaponController); }
        public Transform GetSocket(CharacterSocket socket) => socket switch
        {
            CharacterSocket.RightHand => rightHand, CharacterSocket.LeftHand => leftHand,
            CharacterSocket.Back => back, CharacterSocket.Head => head, _ => chest
        };
        private bool hasStrideRate;
        private void Awake()
        {
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            { Debug.LogError("CharacterVisual needs a valid Humanoid Animator/Avatar.", this); enabled = false; return; }
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            BindCombatPose();
            if (!Application.isBatchMode && !animator.GetComponentInChildren<Collider>(true))
                grounding = new CharacterGrounding(transform, animator);
            foreach (var parameter in animator.parameters)
                if (parameter.name == "StrideRate") hasStrideRate = true;
        }
        public void Apply(CharacterVisualState state, float deltaTime)
        {
            if (!isActiveAndEnabled || animator == null || animator.runtimeAnimatorController == null) return;
            State = state;
            if(!hadSnapshot){hadSnapshot=true;wasAirborne=state.Airborne;}
            landing=state.Airborne||state.Dead ? 0 : wasAirborne ? .16f : Mathf.Max(0,landing-deltaTime);
            wasAirborne=state.Airborne;
            AirState=state.Airborne?(state.VerticalSpeed>.1f?CharacterAirState.Jump:CharacterAirState.Fall)
                :landing>0?CharacterAirState.Land:CharacterAirState.Grounded;
            var next=CharacterAnimationModel.Action(state);
            if((Action==CharacterAction.LightAttack||Action==CharacterAction.HeavyAttack)&&next!=Action)
                PresentationCue?.Invoke(CharacterAnimationCue.WeaponTrailOff);
            Motion=next!=CharacterAction.None?CharacterAnimationModel.Motion(next):AirState==CharacterAirState.Jump?CharacterMotion.Jump
                :AirState==CharacterAirState.Fall?CharacterMotion.Fall:AirState==CharacterAirState.Land?CharacterMotion.Land:CharacterAnimationModel.GroundMotion(state);
            animator.SetInteger("Action",(int)next);animator.SetInteger("AirState",(int)AirState);
            animator.SetInteger("CombatAction",next!=CharacterAction.None&&CharacterAnimationModel.Layer(next)==1?(int)next:0);
            animator.SetInteger("FullBodyAction",next!=CharacterAction.None&&CharacterAnimationModel.Layer(next)==2?(int)next:0);
            animator.SetBool("Grounded",!state.Airborne);animator.SetFloat("VerticalSpeed",state.VerticalSpeed);
            animator.SetBool("HeavyAttack",state.HeavyAttack);animator.SetBool("HitReacting",state.HitReacting);
            float step = Mathf.Max(.0001f, deltaTime);
            var planar = state.Dead ? Vector2.zero : Vector2.ClampMagnitude(state.LocalVelocity, 8);
            animator.SetFloat("Speed", state.Dead ? 0 : state.Speed, .075f, step);
            animator.SetFloat("MoveX", planar.x, .075f, step);
            animator.SetFloat("MoveZ", planar.y, .075f, step);
            if (hasStrideRate) animator.SetFloat("StrideRate", CharacterAnimationModel.StrideRate(state), .085f, step);
            float clipLength=animationLibrary!=null?animationLibrary.Duration(CharacterAnimationModel.Motion(next)):1;
            var attackClip = next == CharacterAction.LightAttack ? shownLight : next == CharacterAction.HeavyAttack ? shownHeavy : null;
            if (attackClip != null) clipLength = Mathf.Max(.05f, attackClip.length);
            bool attacking = next is CharacterAction.LightAttack or CharacterAction.HeavyAttack;
            float rate = 1;
            int attackPhase = -1;
            float sample = attacking ? AttackSample(state, out rate, out attackPhase) : -1;
            bool newAction = next != Action || state.ActionSequence != lastSequence;
            if (frozen && (newAction || Time.unscaledTimeAsDouble >= freezeUntil)) RestoreSpeed();
            bool resync = sample >= 0 && !frozen && (attackPhase != lastAttackPhase || resampleAttack);
            if (!frozen) { resampleAttack = false; lastAttackPhase = attackPhase; }
            actionPlayback = next is not (CharacterAction.Block or CharacterAction.None) && state.ActionDuration > 0
                ? Mathf.Clamp(rate * clipLength / state.ActionDuration, .1f, 8) : 1;
            animator.SetFloat("ActionSpeed", frozen ? 0 : actionPlayback);
            UpdateTrail(state, attacking);
            if(animator.layerCount>CharacterAnimationModel.ActionLayer)
            {
                float blend = CharacterAnimationModel.BlendTime(next);
                for(int layer=1;layer<=CharacterAnimationModel.ActionLayer;layer++)
                {
                    float weight=animator.GetLayerWeight(layer);
                    float desired=next!=CharacterAction.None&&CharacterAnimationModel.Layer(next)==layer?1:0;
                    animator.SetLayerWeight(layer, Mathf.MoveTowards(weight, desired, Mathf.Max(0, deltaTime) / blend));
                }
                if(next!=CharacterAction.None && (newAction || resync))
                {
                    float normalized=state.ActionAge/Mathf.Max(.05f,state.ActionDuration>0?state.ActionDuration:clipLength);
                    if (sample >= 0) normalized = sample;
                    var clip=animationLibrary!=null?animationLibrary.Get(CharacterAnimationModel.Motion(next)):null;
                    if (attackClip != null) clip = attackClip;
                    normalized=clip!=null&&clip.isLooping?Mathf.Repeat(normalized,1):Mathf.Clamp01(normalized);
                    animator.CrossFadeInFixedTime(CharacterAnimationModel.ActionPath(next), newAction ? blend : .018f,
                        CharacterAnimationModel.Layer(next), normalized * clipLength);
                }
            }
            Action=next;lastSequence=state.ActionSequence;
            animator.SetBool("Dead", state.Dead); animator.SetBool("Attacking", !state.Dead && state.Attacking);
            animator.SetBool("Dodging", !state.Dead && state.Dodging); animator.SetBool("Blocking", !state.Dead && state.Blocking);
            animator.SetBool("Staggered", !state.Dead && state.Staggered); animator.SetBool("LockedOn", state.LockedOn);
        }
        public void EmitCue(CharacterAnimationCue cue)
        {
            if(State.Dead)return;
            bool attack=Action==CharacterAction.LightAttack||Action==CharacterAction.HeavyAttack;
            if(cue==CharacterAnimationCue.Footstep&&(!State.Airborne&&State.Speed>.15f&&(Action==CharacterAction.None||CharacterAnimationModel.Layer(Action)==1))
                ||cue==CharacterAnimationCue.DodgeWhoosh&&Action==CharacterAction.Dodge
                ||attack&&(cue==CharacterAnimationCue.WeaponTrailOn||cue==CharacterAnimationCue.WeaponTrailOff||cue==CharacterAnimationCue.Impact))
                PresentationCue?.Invoke(cue);
        }
        public void SetTint(Color color)
        {
            tint ??= new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", color); tint.SetColor("_Color", color);
            foreach (var renderer in bodyRenderers)
                if (renderer != null) renderer.SetPropertyBlock(tint, 0); // Keep dark secondary material untinted.
        }
        public GameObject GetAttachment(CharacterSocket socket) => attachments.TryGetValue(socket, out var item) ? item : null;
        public GameObject Attach(GameObject prefab, CharacterSocket socket)
        {
            ClearAttachment(socket);
            var parent = GetSocket(socket);
            if (prefab == null || parent == null) return null;
            var visual = EquipmentVisualSafety.Spawn(prefab, parent);
            if (visual == null) return null;
            attachments[socket] = visual;
            return visual;
        }
        public void ClearAttachment(CharacterSocket socket)
        {
            if (!attachments.Remove(socket, out var previous) || previous == null) return;
            EquipmentVisualSafety.Release(previous);
        }
        public void MoveAttachment(CharacterSocket from, CharacterSocket to)
        {
            var visual = GetAttachment(from); var parent = GetSocket(to);
            if (visual == null || parent == null || from == to) return;
            ClearAttachment(to); attachments.Remove(from); attachments[to] = visual;
            visual.transform.SetParent(parent, false);
            visual.transform.localPosition = Vector3.zero; visual.transform.localRotation = Quaternion.identity;
        }
    }
}
