using HeroesOfDragonland.AI;
using HeroesOfDragonland.Audio;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Match;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.Presentation;
using HeroesOfDragonland.Profiles;
using HeroesOfDragonland.Progression;
using HeroesOfDragonland.Skills;
using HeroesOfDragonland.Stats;
using HeroesOfDragonland.Teams;
using HeroesOfDragonland.World.Camps;
using UnityEngine;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.UI;
using HeroesOfDragonland.Abilities;

namespace HeroesOfDragonland.World
{
    [RequireComponent(typeof(TutorialView))]
    [DefaultExecutionOrder(-20)]
    public sealed partial class TutorialFlow : MonoBehaviour
    {
        internal enum Lesson { Move, Look, Jump, Lock, Switch, Light, Heavy, Dodge, Block, Parry, Stamina,
            Mana, Cast, Interact, Chest, Inventory, Equip, Art, Shop, Assign, Travel,
            Camp, CampLoot, Level, Specialize, Gate, King, Finished }
        internal enum Panel { None, Pause }

        [SerializeField] private PlayerController player;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private Transform movementMark;
        [SerializeField] private CharacterStats trainingTarget;
        [SerializeField] private EnemyMeleeAttack practiceGuard;
        [SerializeField] private EnemyDefinition guardDefinition;
        [SerializeField] private TutorialLever lever;
        [SerializeField] private LootChest chest;
        [SerializeField] private ItemDefinition trainingWeapon;
        [SerializeField] private Camp camp;
        [SerializeField] private FortressGate gate;
        [SerializeField] private KingObjective enemyKing;
        [SerializeField] private MatchManager match;
        internal CharacterStats Stats { get; private set; }
        internal SessionProgression Progression { get; private set; }
        internal Inventory Bag { get; private set; }
        internal Equipment Gear { get; private set; }
        internal Lesson Step { get; private set; }
        internal Panel OpenPanel { get; private set; }
        internal bool ConfirmingExit { get; private set; }
        internal Camera ViewCamera => playerCamera;
        internal string Feedback { get; private set; } = "";
        internal ItemDefinition TrainingWeapon => trainingWeapon;
        internal SkillDefinition PracticeSkill => skills.GetDefinition(Fire);
        internal bool PracticeSkillLearned => skills.IsLearned(Fire);

        private SessionSkills skills;
        private GameAudioService sound;
        private TargetLock targeting;
        private MeleeAttack melee;
        private PlayerDodge dodge;
        private CombatDefense defense;
        private ParryDefense parry;
        private EnemyThreatTarget threat;
        private Quaternion lookStart;
        private bool defended, landed, sawStaminaSpend;
        private float guardStarted, nextStrike, feedbackUntil, targetHealth;
        private float pauseScale = 1;
        private int resumeInputFrame;
        private bool canSave = true;

        private void Start()
        {
            var appearance = player.GetComponentInChildren<CharacterAppearanceVisual>(true);
            if (appearance != null) appearance.Apply(LocalPlayerProfile.Current.EffectiveAppearance);
            Stats = player.GetComponent<CharacterStats>();
            Bag = player.GetComponent<Inventory>();
            Gear = player.GetComponent<Equipment>();
            Progression = player.GetComponent<SessionProgression>();
            skills = player.GetComponent<SessionSkills>();
            targeting = player.GetComponent<TargetLock>();
            melee = player.GetComponent<MeleeAttack>();
            dodge = player.GetComponent<PlayerDodge>();
            defense = player.GetComponent<CombatDefense>();
            parry = player.GetComponent<ParryDefense>();
            threat = player.GetComponent<EnemyThreatTarget>();
            StartCourse();
            sound = GetComponent<GameAudioService>();
            sound.SetBed(AudioCue.ForestAmbience, false);
            melee.AttackStarted += AttackSound;
            targeting.SetViewCamera(playerCamera);
            practiceGuard.Configure(guardDefinition);
            threat.Receiver.ImpactResolved += ObserveImpact;
            trainingTarget.HealthChanged += TargetHealthChanged;
            Stats.StaminaChanged += StaminaChanged;
            dodge.DodgeStarted += DodgeStarted;
            parry.Successful += Parried;
            practiceGuard.AttackStarted += GuardAttacking;
            match.MatchEnded += MatchEnded;
            camp.ExperienceAwarded += CampExperience;
            if (!Progression.TryBeginSession("offline-training", out var reason)) Debug.LogError(reason, this);
#if UNITY_EDITOR || DEBUG
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-hodrTutorialCheck") >= 0)
            {
                canSave = false;
                gameObject.AddComponent<TutorialAcceptanceProbe>().Bind(this);
            }
#endif
        }

        private void OnDestroy()
        {
            if (OpenPanel != Panel.None) Time.timeScale = pauseScale;
            if (Bag && hud) Bag.LootReceived -= hud.ShowLoot;
            Supplies?.Dispose();
            if (caster) caster.Presentation -= SpellCue;
            if (melee) melee.AttackStarted -= AttackSound;
            if (Stats == null) return;
            threat.Receiver.ImpactResolved -= ObserveImpact;
            trainingTarget.HealthChanged -= TargetHealthChanged;
            Stats.StaminaChanged -= StaminaChanged;
            dodge.DodgeStarted -= DodgeStarted;
            parry.Successful -= Parried;
            practiceGuard.AttackStarted -= GuardAttacking;
            match.MatchEnded -= MatchEnded;
            camp.ExperienceAwarded -= CampExperience;
        }

        private void Update()
        {
            if (Stats == null || Step == Lesson.Finished) return;
            if (Time.unscaledTime > feedbackUntil) Feedback = "";
            ReadPanelInput();
            if (OpenPanel != Panel.None) return;
            if (resumeInputFrame != 0 && Time.frameCount >= resumeInputFrame && !inputGate.IsBlocked)
            {
                resumeInputFrame = 0;
                player.enabled = true;
            }
            if (Stats.CurrentHealth <= 28) Stats.Heal(Stats.MaxHealth);
            CheckTrainingGoals();
            if (Application.isFocused && player.enabled && !inputGate.IsBlocked && Cursor.lockState == CursorLockMode.Locked)
                ReadItems();
            switch (Step)
            {
                case Lesson.Move:
                    if (PlanarDistance(player.transform.position, movementMark.position) < .8f) Advance();
                    break;
                case Lesson.Look:
                    if (Quaternion.Angle(lookStart, playerCamera.transform.rotation) > 23) Advance();
                    break;
                case Lesson.Jump:
                    if (!airborne && !motor.isGrounded && player.transform.position.y > .55f)
                    {
                        airborne = true;
                        Play(AudioCue.Jump);
                    }
                    if (airborne && motor.isGrounded) Advance();
                    break;
                case Lesson.Switch:
                    if (secondTarget.IsDead) secondTarget.ResetToFull();
                    if (targeting.CurrentTarget && targeting.CurrentTarget.transform.IsChildOf(secondTarget.transform))
                        Advance();
                    break;
                case Lesson.Art:
                    if (arts.Busy) { Play(AudioCue.Attack); Advance(); }
                    break;
                case Lesson.Lock:
                    if (trainingTarget.IsDead) trainingTarget.ResetToFull();
                    if (targeting.CurrentTarget == trainingTarget.GetComponentInChildren<HeroesOfDragonland.Targeting.Targetable>()) Advance();
                    break;
                case Lesson.Light:
                case Lesson.Heavy:
                    if (landed) Advance();
                    else if (trainingTarget.IsDead) trainingTarget.ResetToFull();
                    break;
                case Lesson.Block:
                case Lesson.Parry:
                    if (defended) { Advance(); break; }
                    var guard = practiceGuard.GetComponent<CharacterStats>();
                    if (guard.IsDead) guard.ResetToFull();
                    practiceGuard.Tick(Time.deltaTime);
                    if (Time.time >= nextStrike && practiceGuard.TryStart(threat)) nextStrike = Time.time + 2.8f;
                    break;
                case Lesson.Stamina:
                    if (sawStaminaSpend && Stats.CurrentStamina >= Stats.MaxStamina * .9f) Advance();
                    break;
                case Lesson.Interact:
                    if (lever.PullComplete) Advance();
                    break;
                case Lesson.Chest:
                    if (chest.IsOpen && Bag.GetAmount(trainingWeapon.Id) > 0) Advance();
                    break;
                case Lesson.Camp:
                    if (camp.IsCleared && camp.SpawnedChest != null) Advance();
                    break;
                case Lesson.CampLoot:
                    if (camp.SpawnedChest != null && camp.SpawnedChest.IsOpen && camp.SpawnedChest.PendingRewards.Count == 0) Advance();
                    break;
                case Lesson.Gate:
                    if (gate.IsOpen) Advance();
                    break;
            }
        }

        internal void SetPanel(Panel panel)
        {
            if (Step == Lesson.Finished || OpenPanel == panel) return;
            SetWindowsVisible(panel == Panel.None);
            if (panel == Panel.None) Time.timeScale = pauseScale;
            else if (OpenPanel == Panel.None) { pauseScale = Time.timeScale; Time.timeScale = 0; }
            inputGate.SetBlocked(this, panel != Panel.None);
            ConfirmingExit = false;
            OpenPanel = panel;
            if (panel == Panel.None) resumeInputFrame = Time.frameCount + 1;
            else { resumeInputFrame = 0; player.enabled = false; }
            if (panel != Panel.None) defense.SetBlockIntent(false, false);
        }

        private void ReadPanelInput()
        {
#if UNITY_EDITOR || DEBUG
            if (ClosedAlphaFeedbackMenu.CapturesInput) return;
#endif
            if (Application.isFocused && !WindowOpen && PlayerBindings.Pressed(PlayerControl.Menu))
                SetPanel(OpenPanel == Panel.None ? Panel.Pause : Panel.None);
        }

#if UNITY_EDITOR || DEBUG
        internal void CastPracticeSkill()
        {
            if (WindowOpen || !CanInteract || !PracticeSkillLearned) return;
            if (!skills.TryActivate(Fire, skills.SessionId, out var reason)) Show(reason);
        }
#endif

        internal void RequestExit()
        {
            if (OpenPanel == Panel.Pause) ConfirmingExit = true;
        }

        internal void Skip()
        {
            if (!ConfirmingExit || OpenPanel != Panel.Pause || HeroesOfDragonland.Multiplayer.MenuSessionRoute.Loading) return;
            if (canSave) TutorialProgress.Skip();
            TutorialProgress.ReturnToMenu();
        }

        private void Advance(string message = null)
        {
            Show(message ?? L.Tr("Objective complete"));
            if (Step is Lesson.Chest or Lesson.CampLoot) Play(AudioCue.Chest);
            if (Step is Lesson.Equip or Lesson.Assign or Lesson.Shop or Lesson.Level or Lesson.Specialize) Play(AudioCue.UiClick);
            Step++;
            switch (Step)
            {
                case Lesson.Look:
                    movementMark.gameObject.SetActive(false);
                    lookStart = playerCamera.transform.rotation;
                    break;
                case Lesson.Lock:
                    trainingTarget.gameObject.SetActive(true);
                    break;
                case Lesson.Switch:
                    secondTarget.gameObject.SetActive(true);
                    break;
                case Lesson.Light:
                    secondTarget.gameObject.SetActive(false);
                    targeting.Unlock();
                    goto case Lesson.Heavy;
                case Lesson.Heavy:
                    trainingTarget.ResetToFull();
                    targetHealth = trainingTarget.CurrentHealth;
                    landed = false;
                    break;
                case Lesson.Dodge:
                    trainingTarget.gameObject.SetActive(false);
                    break;
                case Lesson.Block:
                    practiceGuard.gameObject.SetActive(true);
                    break;
                case Lesson.Parry:
                    practiceGuard.Cancel();
                    defended = false;
                    nextStrike = Time.time + 1.2f;
                    break;
                case Lesson.Stamina:
                    practiceGuard.gameObject.SetActive(false);
                    sawStaminaSpend = Stats.CurrentStamina < Stats.MaxStamina * .9f;
                    break;
                case Lesson.Interact: trainingTarget.gameObject.SetActive(false); lever.gameObject.SetActive(true); break;
                case Lesson.Chest: lever.gameObject.SetActive(false); chest.gameObject.SetActive(true); break;
                case Lesson.Cast:
                case Lesson.Art:
                    trainingTarget.ResetToFull();
                    trainingTarget.gameObject.SetActive(true);
                    break;
                case Lesson.Shop:
                    trainingTarget.gameObject.SetActive(false);
                    break;
                case Lesson.Camp:
                    spentBeforeCamp = Spent;
                    camp.gameObject.SetActive(true);
                    break;
                case Lesson.Specialize:
                    for (int level = Progression.Level; level < 4; level++) PracticeLevel();
                    break;
                case Lesson.Gate:
                    gate.GetComponent<DamageReceiver>().enabled = true;
                    gate.GetComponent<HeroesOfDragonland.Targeting.Targetable>().enabled = true;
                    break;
                case Lesson.King:
                    enemyKing.gameObject.SetActive(true);
                    if (!match.TryStartMatch(out var reason)) Debug.LogError(reason, this);
                    break;
            }
        }

        private void Show(string message) { Feedback = L.Tr(message); feedbackUntil = Time.unscaledTime + 1.65f; }
        private void ObserveImpact(DamageImpactCue cue, GameObject source)
        {
            Play(cue == DamageImpactCue.Blocked ? AudioCue.Block : cue == DamageImpactCue.Parried ? AudioCue.Parry : AudioCue.Hit);
            if (Step == Lesson.Block && cue == DamageImpactCue.Blocked && source == practiceGuard.gameObject) defended = true;
        }
        private void TargetHealthChanged(float health, float maximum)
        {
            if ((Step == Lesson.Light || Step == Lesson.Heavy) && health < targetHealth && melee.IsHeavy == (Step == Lesson.Heavy))
                landed = true;
            targetHealth = health;
        }
        private void StaminaChanged(float current, float maximum) { if (Step == Lesson.Stamina && current < maximum * .9f) sawStaminaSpend = true; }
        private void Play(AudioCue cue) => sound.Play(cue, player.transform.position, player.gameObject);
        private void AttackSound() => Play(AudioCue.Attack);
        private void DodgeStarted() { Play(AudioCue.Dodge); if (Step == Lesson.Dodge) Advance(); }
        private void Parried() { if (Step == Lesson.Parry) defended = true; }
        private void GuardAttacking()
        {
            guardStarted = Time.time;
            sound.Play(AudioCue.EnemyAttack, practiceGuard.transform.position, practiceGuard.gameObject);
        }
        private void CampExperience(CampExperienceReward reward)
        {
            Supplies.ClearCamp();
            Play(AudioCue.CampComplete);
            Progression.TryAddExperience(reward.Amount, Progression.SessionId, "training-camp", out _);
        }
        private void MatchEnded(TeamId winner)
        {
            if (Step != Lesson.King || winner != TeamId.TeamA) return;
            Step = Lesson.Finished;
            SetWindowsVisible(false);
            Play(AudioCue.Victory);
            player.enabled = false;
            if (canSave) TutorialProgress.Complete();
        }

        internal bool ParryNow => Step == Lesson.Parry && practiceGuard.IsBusy &&
            practiceGuard.Windup - (Time.time - guardStarted) < parry.Definition.Startup + parry.Definition.Window;
        internal string DefenseCue
        {
            get
            {
                if (Step != Lesson.Block && Step != Lesson.Parry) return "";
                if (!practiceGuard.IsBusy) return PlanarDistance(player.transform.position, practiceGuard.transform.position) > guardDefinition.AttackRange
                    ? L.Tr("Step closer and face the guard.") : L.Tr("Get ready.");
                return ParryNow ? L.Format("Parry now · {0}", PlayerBindings.Hint(PlayerControl.Parry)) : L.Tr("Incoming strike");
            }
        }
        internal float DefenseProgress => practiceGuard.IsBusy
            ? Mathf.Clamp01((Time.time - guardStarted) / practiceGuard.Windup) : 0;

        internal Transform Marker => Step switch
        {
            Lesson.Move => movementMark,
            Lesson.Lock or Lesson.Light or Lesson.Heavy or Lesson.Cast or Lesson.Art => trainingTarget.transform,
            Lesson.Switch => secondTarget.transform,
            Lesson.Shop => Supplies.AtBase ? null : home.transform,
            Lesson.Travel => arena.Tower,
            Lesson.Block or Lesson.Parry => practiceGuard.transform,
            Lesson.Interact => lever.transform,
            Lesson.Chest => chest.transform,
            Lesson.Camp => camp.Enemies.Count > 0 && camp.Enemies[0] ? camp.Enemies[0].transform : camp.transform,
            Lesson.CampLoot => camp.SpawnedChest != null ? camp.SpawnedChest.transform : null,
            Lesson.Gate => gate.transform,
            Lesson.King => enemyKing.transform,
            _ => null
        };
        internal Camp PracticeCamp => camp;

        private static float PlanarDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }
}
