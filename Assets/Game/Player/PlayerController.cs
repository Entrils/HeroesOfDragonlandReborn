using UnityEngine;
using UnityEngine.InputSystem;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Presentation;

namespace HeroesOfDragonland.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerMovement))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private ThirdPersonCamera followCamera;
        private PlayerMovement movement;
        private TargetLock targetLock;
        private MeleeAttack meleeAttack;
        private PlayerDodge dodge;
        private HeroesOfDragonland.Interaction.PlayerInteractor interactor;
        private InputAction dodgeAction;
        private InputActionAsset runtimeActions;
        private InputAction moveAction;
        private InputAction lookAction;
        private InputAction jumpAction;
        private InputAction attackAction;
        private Equipment equipment;
        private WeaponArts arts;
        internal BowShot LocalBow { get; private set; }

        private void Awake()
        {
            movement = GetComponent<PlayerMovement>();
            targetLock = GetComponent<TargetLock>();
            meleeAttack = GetComponent<MeleeAttack>();
            equipment = GetComponent<Equipment>();
            arts = WeaponArts.Attach(gameObject);
            LocalBow = new BowShot(gameObject);
            if (GetComponent<BowPresentation>() == null) gameObject.AddComponent<BowPresentation>();
            LocalBow.Impact += (point, confirmed) => GetComponent<BowPresentation>()?.PresentImpact(point, null, Teams.TeamId.Unassigned, confirmed);
            dodge = GetComponent<PlayerDodge>();
            interactor = GetComponent<HeroesOfDragonland.Interaction.PlayerInteractor>();
            if (inputActions == null || followCamera == null)
            {
                Debug.LogError("PlayerController requires Input Actions and Follow Camera references.", this);
                enabled = false;
                return;
            }
            // Own a copy so enabling this player never changes the shared asset's state.
            runtimeActions = Instantiate(inputActions);
            moveAction = runtimeActions.FindAction("Player/Move", true);
            lookAction = runtimeActions.FindAction("Player/Look", true);
            jumpAction = runtimeActions.FindAction("Player/Jump", true);
            attackAction = runtimeActions.FindAction("Player/Attack", true);
            dodgeAction = runtimeActions.FindAction("Player/Dodge", true);
            foreach (var action in new[] { moveAction, jumpAction, attackAction, dodgeAction })
                for (int i = 0; i < action.bindings.Count; i++)
                {
                    var path = action.bindings[i].path;
                    if (path.StartsWith("<Keyboard>") || path.StartsWith("<Mouse>"))
                        action.ApplyBindingOverride(i, "");
                }
        }

        private void OnEnable()
        {
            if (runtimeActions == null) return;
            moveAction.Enable();
            lookAction.Enable();
            jumpAction.Enable();
            attackAction.Enable();
            dodgeAction.Enable();
            SetCursorCaptured(true);
        }

        internal InventorySystem.LocalConsumables Potions { get; set; }
        internal LocalGameplayInputGate InputGate { get; set; }
        private bool heldByWindow;

        private void Update()
        {
            bool blocked = InputGate && InputGate.IsBlocked;
            if (blocked != heldByWindow)
            {
                heldByWindow = blocked;
                SetCursorCaptured(!blocked && Application.isFocused);
            }
            bool wasCaptured = Application.isFocused && Cursor.lockState == CursorLockMode.Locked;
            if (blocked || PlayerBindings.Pressed(PlayerControl.Menu))
                SetCursorCaptured(false);
            else if (Application.isFocused && (PlayerBindings.Pressed(PlayerControl.Resume) || (!PlayerBindings.Suppressed && Mouse.current?.leftButton.wasPressedThisFrame == true)))
                SetCursorCaptured(true);

            bool captured = Application.isFocused && Cursor.lockState == CursorLockMode.Locked;
            if (!captured || !wasCaptured) meleeAttack?.DiscardBufferedAttack();
            if (targetLock != null) targetLock.Tick(captured);
            followCamera.SetFocusTarget(targetLock != null ? targetLock.CurrentTarget : null);
            Vector2 look = captured ? lookAction.ReadValue<Vector2>() : Vector2.zero;
            followCamera.ApplyLook(look, lookAction.activeControl?.device is Pointer, Time.deltaTime);
            Vector2 input = captured ? Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>() + PlayerBindings.Movement, 1) : Vector2.zero;
            Quaternion yaw = Quaternion.Euler(0f, followCamera.InputYaw, 0f);
            Vector3 direction = yaw * new Vector3(input.x, 0f, input.y);
            Vector3? facing = targetLock != null ? targetLock.FacingDirection : null;
            var defense = GetComponent<CombatDefense>();
            var weapon = equipment != null ? equipment.EquippedWeapon : null;
            bool usingBow = weapon != null && weapon.Archetype == WeaponArchetype.Bow;
            if (!LocalBow.Drawing && captured && wasCaptured && PlayerBindings.Pressed(PlayerControl.Parry))
                GetComponent<ParryDefense>()?.TryStart(facing ?? transform.forward);
            bool guarding = !usingBow && captured && wasCaptured && PlayerBindings.Held(PlayerControl.Block);
            if (guarding) meleeAttack?.DiscardBufferedAttack();
            defense?.SetBlockIntent(guarding,
                arts.Busy || LocalBow.Drawing || (meleeAttack != null && meleeAttack.IsBusy) || (dodge != null && dodge.IsBusy));
            if (captured && wasCaptured && !LocalBow.Drawing && !LocalBow.InFlight && LocalBow.ReleaseRemaining <= 0
                && !(dodge?.IsBusy ?? false) && !dodgeAction.WasPressedThisFrame() && !PlayerBindings.Pressed(PlayerControl.Dodge))
            {
                bool shield = PlayerBindings.Pressed(PlayerControl.ShieldArt);
                if (shield || PlayerBindings.Pressed(PlayerControl.WeaponArt))
                {
                    Vector3 aim = targetLock?.CurrentTarget != null
                        ? (targetLock.CurrentTarget.AimPosition - BowShot.Origin(transform)).normalized
                        : BowAim.Read(followCamera.GetComponent<Camera>(), transform, 22);
                    arts.TryStart(shield, facing ?? yaw * Vector3.forward, aim);
                }
            }
            if (arts.Busy)
            {
                float dt = Time.deltaTime;
                movement.Tick(Vector3.zero, false, dt, arts.Facing, arts.Step(dt) / Mathf.Max(.0001f, dt)
                    + direction * (movement.MovementSpeed * arts.Movement));
                arts.Tick(dt);
                return;
            }
            arts.Tick(Time.deltaTime);
            if (usingBow)
            {
                var aim = BowAim.Read(followCamera.GetComponent<Camera>(), transform, weapon.Range);
                if (captured && targetLock?.CurrentTarget == null && PlayerBindings.Held(PlayerControl.Block))
                    facing = Vector3.ProjectOnPlane(aim, Vector3.up).normalized;
                LocalBow.UpdateAim(aim, targetLock?.CurrentTarget);
                if (captured && wasCaptured && (attackAction.WasPressedThisFrame() || PlayerBindings.Pressed(PlayerControl.Light))
                    && !(defense?.ActionsBlocked ?? false) && !(meleeAttack?.IsBusy ?? false) && !(dodge?.IsBusy ?? false)
                    && !(dodgeAction.WasPressedThisFrame() || PlayerBindings.Pressed(PlayerControl.Dodge)))
                    LocalBow.TryStart(aim, targetLock?.CurrentTarget);
            }
            LocalBow.Tick(Time.deltaTime, !captured || !usingBow || (defense?.ActionsBlocked ?? false));
            if (defense != null && defense.IsStaggered)
            {
                dodge?.ClearIntent();
                movement.Tick(Vector3.zero, false, Time.deltaTime, facing);
                return;
            }
            if (!LocalBow.Drawing && !arts.Busy && captured && wasCaptured)
                dodge?.ReadIntent(dodgeAction.WasPressedThisFrame() || PlayerBindings.Pressed(PlayerControl.Dodge),
                    direction, facing, Time.deltaTime);
            else dodge?.ClearIntent();
            if (dodge != null && dodge.IsBusy)
            {
                dodge.TickDodge(Time.deltaTime, facing);
                return;
            }
            if (!usingBow && !guarding && meleeAttack != null && !arts.Busy && captured && wasCaptured)
            {
                if (PlayerBindings.Pressed(PlayerControl.Heavy))
                    meleeAttack.PlayerAttack(AttackInputKind.Heavy, facing ?? transform.forward);
                else if (attackAction.WasPressedThisFrame() || PlayerBindings.Pressed(PlayerControl.Light))
                    meleeAttack.PlayerAttack(AttackInputKind.Light, facing ?? transform.forward);
            }
            if (GetComponent<ParryDefense>() is { IsBusy: true } parry) facing = parry.Facing;
            bool attacking = meleeAttack != null && meleeAttack.IsBusy;
            if (interactor != null) interactor.Tick(captured && wasCaptured && !attacking && !(defense != null && defense.ActionsBlocked));
            movement.Tick(direction * (Potions?.Run ?? 1f) * (LocalBow.Drawing ? .55f : attacking ? meleeAttack.MovementMultiplier : 1f)
                * (defense != null ? defense.MovementMultiplier : 1f),
                captured && !attacking && !LocalBow.Drawing && !(defense != null && defense.ActionsBlocked) && (jumpAction.WasPressedThisFrame() || PlayerBindings.Pressed(PlayerControl.Jump)), Time.deltaTime,
                LocalBow.Drawing ? LocalBow.Facing : attacking ? meleeAttack.FacingDirection : facing);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) SetCursorCaptured(false);
        }

        private void OnDisable()
        {
            arts?.Cancel();
            LocalBow?.Cancel();
            moveAction?.Disable();
            lookAction?.Disable();
            jumpAction?.Disable();
            attackAction?.Disable();
            dodgeAction?.Disable();
            if (dodge != null) dodge.Cancel();
            if (targetLock != null) targetLock.Unlock();
            if (followCamera != null) followCamera.SetFocusTarget(null);
            SetCursorCaptured(false);
        }

        private void OnDestroy()
        {
            if (runtimeActions != null) Destroy(runtimeActions);
        }

        private static void SetCursorCaptured(bool captured)
        {
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }
    }
}
