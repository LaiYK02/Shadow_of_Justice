using UnityEngine;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(CharacterCombat))]
public class PlayerMovement : MonoBehaviour
{
    private const float HoldBlockThreshold = 0.15f;
    private const float EnergyRecoveryThreshold = 0.35f;
    private const float MaximumLockTurnFrameTime = 0.05f;
    private const int FlyingKickMoveStartFrame = 4;
    private const int FlyingKickMoveEndFrame = 24;

    private enum ActionInput { None, Attack, FlyingKick, Parry, Guard }

    [Header("References")]
    [SerializeField] private Transform cameraTarget;
    [SerializeField] private DialogueManager dialogueManager;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float moveSpeed = 4.5f;
    [SerializeField, Min(0f)] private float sprintSpeed = 10f;
    [SerializeField, Min(0f)] private float turnSpeed = 720f;
    [SerializeField, Min(0f)] private float lockOnTurnSpeed = 360f;
    [SerializeField] private Slider energyBar;
    [SerializeField, Min(0f)] private float energyDrainPerSecond = 0.2f;
    [SerializeField, Min(0f)] private float energyRecoveryPerSecond = 0.12f;
    [SerializeField] private float gravity = -20f;

    [Header("Combat Energy")]
    [SerializeField, Min(0f)] private float attackEnergyCost = 0.25f;
    [SerializeField, Min(0.01f)] private float attackDuration = 1f;
    [SerializeField, Range(0f, 1f)] private float flyingKickEnergyCost = 0.35f;
    [SerializeField, Min(0f)] private float flyingKickDistance = 7f;
    [SerializeField, Range(0f, 1f)] private float normalBlockEnergyCost = 0.15f;
    [SerializeField, Range(0f, 1f)] private float perfectBlockEnergyRefund = 0.25f;

    [Header("Dodge")]
    [SerializeField, Min(0f)] private float rollDistance = 3.5f;
    [SerializeField, Range(0f, 1f)] private float rollCost = 0.2f;
    [SerializeField, Range(0f, 1f)] private float perfectDodgeReward = 0.15f;

    private const float PerfectWindow = 0.10f;
    private const float RollProtection = 0.24f;
    private const float RollDuration = 0.82f;
    private const float DodgeDuration = .93f;
    private static readonly int RollState = Animator.StringToHash("Base Layer.Quick Roll");
    private static readonly int DodgeState = Animator.StringToHash("Base Layer.Dodging Right");
    private Animator dodgeAnimator;
    private Vector3 rollDirection;
    private float dodgeStart, rollProgress, savedScale;
    private bool perfectDodge;
    private CharacterCombat dodgeAttacker;
    private bool counterQueued;
    private int dialogueEndFrame = -1;
    private PlayerDodgeCamera dodgeCamera;
    internal bool IsDodging { get; private set; }

    private CharacterController characterController;
    private bool sprintMove;
    private CharacterCombat combat;
    private PlayerCombatLockOn combatLock;
    private static readonly int StrideX = Animator.StringToHash("StrideX");
    private static readonly int StrideZ = Animator.StringToHash("StrideZ");
    private Animator strideAnimator;
    private PlayerSpearReturn spearReturn;
    private float verticalVelocity;
    private bool controlsUnlocked;
    private bool hasStarted;
    private bool blockPressPending;
    private float blockPressedAt;
    private ActionInput bufferedAction;
    private Vector3 flyingKickDirection;
    private float flyingKickDistanceApplied;
    private bool energyExhausted;
    private bool sprintWarningShown;
    private bool flyingWithoutCollision;
    private Vector3 noClipEntryPosition;

    internal event System.Action InsufficientEnergy;
    internal float EnergyLockoutFraction => EnergyLocked ? 1f - AvailableEnergy / EnergyRecoveryThreshold : 0f;
    internal float MaxEnergy => energyBar != null ? energyBar.maxValue : 0f;
    internal float EnergyRecoveryPerSecond => energyRecoveryPerSecond;
    internal Transform CameraTarget => cameraTarget;
    internal float AttackDuration => attackDuration;

    internal void IncreaseMaxEnergy(float amount)
    {
        if (energyBar == null)
            return;

        energyBar.maxValue += amount;
        ChangeEnergy(amount);
    }

    internal void IncreaseEnergyRecovery(float amount) => energyRecoveryPerSecond += amount;

    internal void RestoreTravelEnergy(float maximum, float current, float recovery, bool exhausted)
    {
        if (energyBar != null)
        {
            energyBar.maxValue = maximum;
            energyBar.value = current;
        }
        energyRecoveryPerSecond = recovery;
        energyExhausted = exhausted;
        RefreshDeveloperEnergy();
    }

    internal void ResetFallSpeed() => verticalVelocity = 0f;

    internal void FaceForCutscene(Vector3 direction) =>
        SetFacingPreservingCamera(Quaternion.LookRotation(direction, Vector3.up));

    private void SetFacingPreservingCamera(Quaternion facing)
    {
        // Turning the player should leave the camera's world rotation independent.
        Quaternion cameraRotation = cameraTarget != null ? cameraTarget.rotation : Quaternion.identity;
        transform.rotation = facing;
        if (cameraTarget != null)
            cameraTarget.rotation = cameraRotation;
    }

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        combat = GetComponent<CharacterCombat>();
        combatLock = GetComponent<PlayerCombatLockOn>();
        if (!TryGetComponent(out spearReturn))
            spearReturn = gameObject.AddComponent<PlayerSpearReturn>();
    }

    private void OnEnable()
    {
        combat.PerfectBlocked += RestorePerfectBlockEnergy;
        combat.GuardBlocked += ConsumeGuardEnergy;
        if (hasStarted)
            controlsUnlocked = dialogueManager == null || !dialogueManager.IsPlaying;

        if (dialogueManager == null)
            return;

        dialogueManager.DialogueStarted += HandleDialogueStarted;
        dialogueManager.DialogueEnded += HandleDialogueEnded;
    }

    private void Start()
    {
        if (combat.ModelTransform)
            strideAnimator = combat.ModelTransform.GetComponent<Animator>();
        // CentralDistrict unlocks controls after the opening dialogue.
        controlsUnlocked = dialogueManager == null || !dialogueManager.HasOpeningDialogue ||
            (gameObject.scene.name == nameof(District.CentralDistrict) && DistrictTravelSession.SkipCentralIntroduction);
        hasStarted = true;
    }

    private void OnDisable()
    {
        combat.PerfectBlocked -= RestorePerfectBlockEnergy;
        combat.GuardBlocked -= ConsumeGuardEnergy;
        ClearCombatInput();
        sprintWarningShown = false;
        flyingWithoutCollision = false;
        spearReturn?.CancelCatch();
        combat.CancelActions();
        combatLock?.ReleaseTarget();

        if (dialogueManager == null)
            return;

        dialogueManager.DialogueStarted -= HandleDialogueStarted;
        dialogueManager.DialogueEnded -= HandleDialogueEnded;
    }

    private void Update()
    {
        RefreshDeveloperEnergy();
        bool canControlPlayer = controlsUnlocked && cameraTarget != null && !combat.IsDead;
        if (!canControlPlayer || Time.timeScale <= 0f)
        {
            ClearCombatInput();
            if (!canControlPlayer || !PlayerHitStop.IsActive)
                combatLock?.ReleaseTarget();
            return;
        }

        if (combat.IsDropKicking)
        {
            combatLock?.ValidateTarget();
            MoveWithGravity(transform.forward * combat.ConsumeMeleeStep());
            return;
        }

        if (combat.IsRangedAttacking)
        {
            combatLock?.UpdateTarget();
            ClearCombatInput();
            MoveWithGravity(Vector3.zero);
            return;
        }

        if (DeveloperMode.Has(DeveloperOption.NoClip))
        {
            FlyWithoutCollision();
            return;
        }

        EndNoClip();
        if (IsDodging)
        {
            combatLock?.ValidateTarget();
            UpdateDodge();
            return;
        }
        combatLock?.UpdateTarget();
        bool locked = combatLock != null && combatLock.IsLocked;
        Vector3 lockDirection = locked ? TurnTowardsLockTarget() : Vector3.zero;

        Vector2 input = ReadMovementInput();
        Vector3 forward = locked ? lockDirection : cameraTarget.forward;
        Vector3 right = locked ? Vector3.Cross(Vector3.up, lockDirection) : cameraTarget.right;
        forward.y = right.y = 0f;
        Vector3 moveDirection = Vector3.ClampMagnitude(forward.normalized * input.y + right.normalized * input.x, 1f);
        if (Time.frameCount != dialogueEndFrame && DodgePressed() && TryDodge(moveDirection))
        {
            MoveWithGravity(Vector3.zero);
            return;
        }
        bool moving = input.sqrMagnitude > 0.001f;
        bool wantsSprint = moving && SprintPressed();
        bool sprinting = wantsSprint && (energyBar == null || HasUsableEnergy);
        if (!wantsSprint || sprinting)
            sprintWarningShown = false;

        UpdateCombatInput(wantsSprint);

        if (combat.IsFlyingKicking)
        {
            UpdateFlyingKickMovement();
            return;
        }

        if (!combat.CanAct || combat.IsAttacking || combat.IsBlocking)
        {
            MoveWithGravity(transform.forward * combat.ConsumeMeleeStep());
            return;
        }

        if (wantsSprint && !sprinting && !sprintWarningShown)
        {
            sprintWarningShown = true;
            InsufficientEnergy?.Invoke();
        }

        UpdateStride(input, locked);
        if (!locked && moveDirection.sqrMagnitude > .001f)
        {
            Quaternion facingDirection = Quaternion.LookRotation(moveDirection, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facingDirection,
                turnSpeed * Time.deltaTime);
        }

        combat.SetLocomotion(moving, sprinting);

        float energyChange = sprinting ? -energyDrainPerSecond : energyRecoveryPerSecond;
        ChangeEnergy(energyChange * Time.deltaTime);
        MoveWithGravity(moveDirection * MovementSpeed(sprinting) * Time.deltaTime, sprinting);
    }

    private void UpdateStride(Vector2 input, bool locked)
    {
        if (!strideAnimator) return;
        Vector2 blend = locked && input.sqrMagnitude > .001f ? input : Vector2.up;
        strideAnimator.SetFloat(StrideX, blend.x, .05f, Time.deltaTime);
        strideAnimator.SetFloat(StrideZ, blend.y, .05f, Time.deltaTime);
    }

    private float MovementSpeed(bool sprinting) => (sprinting ? sprintSpeed : moveSpeed) *
        (DeveloperMode.Has(DeveloperOption.FlashMode) ? DeveloperMode.FlashSpeedMultiplier : 1f);

    internal void RefreshDeveloperEnergy()
    {
        if (energyBar != null && DeveloperMode.Has(DeveloperOption.InfiniteEnergy))
        {
            energyBar.value = energyBar.maxValue;
            energyExhausted = false;
        }
    }

    private void FlyWithoutCollision()
    {
        if (!flyingWithoutCollision)
        {
            flyingWithoutCollision = true;
            noClipEntryPosition = transform.position;
            combat.CancelActions();
            combatLock?.ReleaseTarget();
            ClearCombatInput();
        }

        var input = ReadMovementInput();
        var forward = Vector3.ProjectOnPlane(cameraTarget.forward, Vector3.up).normalized;
        var right = Vector3.Cross(Vector3.up, forward);
        var direction = Vector3.ClampMagnitude(forward * input.y + right * input.x + Vector3.up * ReadFlightHeight(), 1f);
        verticalVelocity = 0f;
        if (direction.sqrMagnitude > 0.001f)
            SetFlightPosition(transform.position + direction * MovementSpeed(SprintPressed()) * Time.deltaTime);
    }

    internal void EndNoClip()
    {
        if (!flyingWithoutCollision)
            return;

        flyingWithoutCollision = false;
        Vector3 center = transform.TransformPoint(characterController.center);
        float stem = Mathf.Max(0f, characterController.height * 0.5f - characterController.radius);
        float radius = Mathf.Max(0.01f, characterController.radius - characterController.skinWidth);
        Physics.SyncTransforms();
        foreach (Collider obstacle in Physics.OverlapCapsule(center - Vector3.up * stem, center + Vector3.up * stem,
                     radius, ~0, QueryTriggerInteraction.Ignore))
        {
            if (obstacle.transform.IsChildOf(transform))
                continue;

            SetFlightPosition(noClipEntryPosition);
            return;
        }

        if (!Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, 250f, ~0, QueryTriggerInteraction.Ignore))
            SetFlightPosition(noClipEntryPosition);
    }

    private void SetFlightPosition(Vector3 destination)
    {
        bool controllerWasEnabled = characterController.enabled;
        characterController.enabled = false;
        transform.position = destination;
        characterController.enabled = controllerWasEnabled;
    }

    private static float ReadFlightHeight()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current is { } keyboard)
            return (keyboard.spaceKey.isPressed ? 1f : 0f) -
                (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed ? 1f : 0f);
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return (Input.GetKey(KeyCode.Space) ? 1f : 0f) -
            (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ? 1f : 0f);
#else
        return 0f;
#endif
    }

    private Vector3 TurnTowardsLockTarget()
    {
        Vector3 direction = Vector3.ProjectOnPlane(combatLock.AimPoint - transform.position, Vector3.up);
        if (direction.sqrMagnitude <= 0.0001f)
            return transform.forward;

        Quaternion facing = Quaternion.LookRotation(direction, Vector3.up);
        float turn = lockOnTurnSpeed * Mathf.Min(Time.deltaTime, MaximumLockTurnFrameTime);
        SetFacingPreservingCamera(Quaternion.RotateTowards(transform.rotation, facing, turn));
        return direction;
    }

    private static bool DodgePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
            return Keyboard.current.spaceKey.wasPressedThisFrame;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Space);
#else
        return false;
#endif
    }

    private bool TryDodge(Vector3 direction)
    {
        if (!combat.CanAct || combat.IsAttacking || combat.IsBlocking || combat.IsLeavingCombatAnimation)
            return false;
        if (EnergyLocked || AvailableEnergy < rollCost)
        {
            InsufficientEnergy?.Invoke();
            return false;
        }
        if (!dodgeAnimator)
            dodgeAnimator = GetComponentInChildren<Animator>();
        if (!dodgeAnimator || !dodgeAnimator.HasState(0, RollState) || !dodgeAnimator.HasState(0, DodgeState))
            return false;

        ClearCombatInput();
        combat.SetLocomotion(false, false);
        rollDirection = direction.sqrMagnitude > .001f ? direction.normalized : transform.forward;
        rollProgress = 0;
        dodgeStart = Time.time;
        IsDodging = true;
        // Hold the starting position until the contact window resolves.
        if (!dodgeCamera)
            dodgeCamera = PlayerDodgeCamera.FindFor(cameraTarget);
        return true;
    }

    // Resolve against a real melee overlap or spear impact before committing to travel.
    internal bool EvadeHit(CharacterCombat attacker, SpearProjectile spear)
    {
        float elapsed = Time.time - dodgeStart;
        if (perfectDodge)
            return elapsed < .52f;
        if (elapsed >= PerfectWindow)
            return elapsed < RollProtection;

        perfectDodge = true;
        dodgeAttacker = attacker;
        dodgeStart = Time.time;
        Vector3 facing = Vector3.ProjectOnPlane(attacker.transform.position - transform.position, Vector3.up);
        if (facing.sqrMagnitude > .001f)
            SetFacingPreservingCamera(Quaternion.LookRotation(facing));
        dodgeAnimator.CrossFadeInFixedTime(DodgeState, .04f, 0, .16f);
        float before = energyBar.normalizedValue;
        ChangeEnergy(perfectDodgeReward);
        BarHighlight.Show(energyBar, before, true);
        savedScale = Time.timeScale;
        Time.timeScale = savedScale * .32f;
        if (dodgeCamera)
            dodgeCamera.Focus(transform, attacker, spear);
        return true;
    }

    private void UpdateDodge()
    {
        float elapsed = Time.time - dodgeStart;
        Vector3 step = Vector3.zero;
        if (perfectDodge)
        {
            // Remember early clicks while the slow-motion dodge becomes visible.
            counterQueued |= AttackPressed();
            if (counterQueued && elapsed >= .16f && dodgeAttacker && !dodgeAttacker.IsDefeated &&
                dodgeAttacker.isActiveAndEnabled)
            {
                Vector3 toward = Vector3.ProjectOnPlane(dodgeAttacker.transform.position - transform.position, Vector3.up);
                if (toward.sqrMagnitude > .001f)
                    SetFacingPreservingCamera(Quaternion.LookRotation(toward));
                EndDodge();
                if (combat.TryDropKick(toward.magnitude) && dodgeCamera)
                    dodgeCamera.FrameCounter(transform, transform.position + Vector3.up * 1.35f +
                        transform.forward * Mathf.Min(toward.magnitude, 2.5f));
                return;
            }
            if (savedScale > 0f)
            {
                float recovery = Mathf.InverseLerp(.21f, .52f, elapsed);
                Time.timeScale = savedScale * Mathf.SmoothStep(.32f, 1f, recovery);
                if (recovery >= 1f)
                    savedScale = 0f;
            }
        }
        else if (elapsed > PerfectWindow)
        {
            if (rollProgress == 0f)
            {
                ChangeEnergy(-rollCost);
                SetFacingPreservingCamera(Quaternion.LookRotation(rollDirection));
                dodgeAnimator.CrossFadeInFixedTime(RollState, .08f, 0, .16f);
                if (dodgeCamera)
                    dodgeCamera.FrameRoll(transform, dodgeStart);
            }
            float next = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PerfectWindow, .73f, elapsed));
            step = rollDirection * ((next - rollProgress) * rollDistance);
            rollProgress = next;
        }
        MoveWithGravity(step);
        if (elapsed >= (perfectDodge ? DodgeDuration : RollDuration))
            EndDodge();
    }

    internal void EndDodge()
    {
        if (savedScale > 0f && Time.timeScale > 0f)
            Time.timeScale = savedScale;
        savedScale = 0f;
        if (dodgeCamera)
            dodgeCamera.StopFocus();
        perfectDodge = IsDodging = false;
        dodgeAttacker = null;
        counterQueued = false;
        if (dodgeAnimator && dodgeAnimator.isActiveAndEnabled)
            dodgeAnimator.CrossFadeInFixedTime("Base Layer.Idle", .1f, 0, 0f);
    }

    internal void EndCounterFocus()
    {
        if (dodgeCamera)
            dodgeCamera.StopFocus();
    }

    private void TryPlayerAttack(bool wantsFlyingKick)
    {
        float cost = wantsFlyingKick ? flyingKickEnergyCost : attackEnergyCost;
        if (EnergyLocked || AvailableEnergy < cost)
        {
            InsufficientEnergy?.Invoke();
            return;
        }

        if (wantsFlyingKick)
        {
            if (combat.TryFlyingKick())
            {
                flyingKickDirection = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                flyingKickDistanceApplied = 0f;
                ChangeEnergy(-cost);
            }
            return;
        }

        if (combat.TryAttack(attackDuration))
            ChangeEnergy(-cost);
    }

    private void UpdateFlyingKickMovement()
    {
        if (combat.FlyingKickHasHit || !combat.TryGetFlyingKickFrame(out float frame))
        {
            MoveWithGravity(Vector3.zero);
            return;
        }

        float progress = Mathf.InverseLerp(FlyingKickMoveStartFrame, FlyingKickMoveEndFrame, frame);
        float distance = Mathf.SmoothStep(0f, flyingKickDistance, progress);
        float step = Mathf.Max(0f, distance - flyingKickDistanceApplied);
        flyingKickDistanceApplied += step;
        MoveWithGravity(flyingKickDirection * step);
    }

    private void MoveWithGravity(Vector3 horizontalDisplacement, bool sprinting = false)
    {
        if (characterController.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        verticalVelocity += gravity * Time.deltaTime;
        // Controller hits are delivered synchronously by Move, including during attacks.
        sprintMove = sprinting;
        characterController.Move(horizontalDisplacement + Vector3.up * (verticalVelocity * Time.deltaTime));
        sprintMove = false;
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (sprintMove && Vector3.Dot(hit.moveDirection, hit.normal) < -.05f &&
            Mathf.Abs(hit.normal.y) < .6f && hit.collider.TryGetComponent<CitizenReaction>(out var citizen))
            citizen.Shove(characterController);
    }

    private Vector2 ReadMovementInput()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            Vector2 input = Vector2.zero;

            if (Keyboard.current.wKey.isPressed) input.y += 1f;
            if (Keyboard.current.sKey.isPressed) input.y -= 1f;
            if (Keyboard.current.dKey.isPressed) input.x += 1f;
            if (Keyboard.current.aKey.isPressed) input.x -= 1f;

            return Vector2.ClampMagnitude(input, 1f);
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        return Vector2.ClampMagnitude(
            new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
#else
        return Vector2.zero;
#endif
    }

    private bool SprintPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null &&
            (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed))
            return true;
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#else
        return false;
#endif
    }

    private bool AttackPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            return true;
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButtonDown(0);
#else
        return false;
#endif
    }

    private void UpdateCombatInput(bool wantsSprint)
    {
        ReadBlockInput(out bool held, out bool pressed);
        if (combat.IsGuarding && (!held || !CanAffordGuard))
            combat.EndBlock();

        if (combat.IsHitReacting || combat.IsStunned)
        {
            ClearCombatInput();
            return;
        }

        if (AttackPressed())
        {
            blockPressPending = false;
            bufferedAction = wantsSprint ? ActionInput.FlyingKick : ActionInput.Attack;
        }

        if (pressed)
        {
            bufferedAction = ActionInput.None;
            blockPressPending = true;
            blockPressedAt = Time.time;
        }

        if (blockPressPending)
        {
            bool reachedHoldThreshold = Time.time - blockPressedAt >= HoldBlockThreshold;
            if (!held || reachedHoldThreshold)
            {
                blockPressPending = false;
                bufferedAction = held ? ActionInput.Guard :
                    reachedHoldThreshold ? ActionInput.None : ActionInput.Parry;
            }
        }

        // A queued hold only guards if the button is still down when the character is ready.
        if (bufferedAction == ActionInput.Guard && !held)
            bufferedAction = ActionInput.None;

        if (bufferedAction == ActionInput.None || !combat.CanAct || combat.IsAttacking ||
            combat.IsBlocking || combat.IsLeavingCombatAnimation)
            return;

        ActionInput action = bufferedAction;
        bufferedAction = ActionInput.None;
        switch (action)
        {
            case ActionInput.Attack:
            case ActionInput.FlyingKick:
                TryPlayerAttack(action == ActionInput.FlyingKick);
                break;
            case ActionInput.Parry:
                if (HasUsableEnergy)
                    combat.TryBeginParry();
                else
                    InsufficientEnergy?.Invoke();
                break;
            case ActionInput.Guard:
                if (CanAffordGuard)
                    combat.TryBeginBlock();
                else
                    InsufficientEnergy?.Invoke();
                break;
        }
    }

    private void ClearCombatInput()
    {
        blockPressPending = false;
        bufferedAction = ActionInput.None;
    }

    private static void ReadBlockInput(out bool held, out bool pressed)
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            held = Mouse.current.rightButton.isPressed;
            pressed = Mouse.current.rightButton.wasPressedThisFrame;
            return;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        held = Input.GetMouseButton(1);
        pressed = Input.GetMouseButtonDown(1);
#else
        held = false;
        pressed = false;
#endif
    }

    private void HandleDialogueStarted()
    {
        controlsUnlocked = false;
        combatLock?.ReleaseTarget();
        spearReturn?.CancelCatch();
        ClearCombatInput();
        combat.CancelActions();
    }

    private void HandleDialogueEnded()
    {
        dialogueEndFrame = Time.frameCount;
        controlsUnlocked = true;
    }

    internal float AvailableEnergy => energyBar == null ? 0f : energyBar.value;
    internal bool EnergyLocked => energyExhausted && AvailableEnergy < EnergyRecoveryThreshold;
    private bool HasUsableEnergy => !EnergyLocked && AvailableEnergy > 0f;
    private bool CanAffordGuard => HasUsableEnergy && AvailableEnergy >= normalBlockEnergyCost;

    private void ChangeEnergy(float amount)
    {
        if (energyBar == null)
            return;

        if (DeveloperMode.Has(DeveloperOption.InfiniteEnergy))
        {
            RefreshDeveloperEnergy();
            return;
        }

        float previous = AvailableEnergy;
        float next = Mathf.Clamp(previous + amount, energyBar.minValue, energyBar.maxValue);
        if (previous > 0f && next == 0f)
            energyExhausted = true;
        else if (!EnergyLocked || next >= EnergyRecoveryThreshold)
            energyExhausted = false;

        energyBar.value = next;
    }

    private void RestorePerfectBlockEnergy()
    {
        float before = energyBar ? energyBar.normalizedValue : 0f;
        ChangeEnergy(perfectBlockEnergyRefund);
        BarHighlight.Show(energyBar, before, true);
        PerfectBlockBurst.Play(transform);
    }

    private void ConsumeGuardEnergy()
    {
        ChangeEnergy(-normalBlockEnergyCost);
        if (!CanAffordGuard)
        {
            combat.EndBlock();
            InsufficientEnergy?.Invoke();
        }
    }
}
