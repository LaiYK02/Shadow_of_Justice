using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shared health, combat state, and animation controls for a character.</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-10)]
public class CharacterCombat : MonoBehaviour
{
    // Match the fixed blend from the block states to Idle in the Y Bot Animator.
    private const float BlockRecoveryDuration = 0.5f;
    private const float AnimationEntryTimeout = 0.5f;
    private const float FlyingKickHitReactionBonus = 0.25f;
    private const float PlayerHitRecoveryScale = 0.5f;
    private const float EnemyNormalHitDurationScale = 0.6f;
    private const float MinimumBlockDot = 0.70710678f;
    private const int FirstPerfectBlockFrame = 0;
    private const int LastPerfectBlockFrame = 30;
    private const int FirstAttackHitFrame = 22;
    private const int MeleeStepStartFrame = 7;
    private const int LastAttackHitFrame = 35;
    private const int FirstFlyingKickHitFrame = 10;
    private const int LastFlyingKickHitFrame = 20;

    private static readonly int MeleeAttackState = Animator.StringToHash("Standing Melee Attack");
    private static readonly int MeleeAttackStatePath = Animator.StringToHash("Base Layer.Standing Melee Attack");
    private static readonly int FlyingKickState = Animator.StringToHash("Flying Kick");
    private static readonly int DropKick = Animator.StringToHash("Drop Kick");
    private static readonly int DropKickPath = Animator.StringToHash("Base Layer.Drop Kick");
    private static readonly int StaggerPath = Animator.StringToHash("Base Layer.Backward Walking Turn");
    private static readonly int FlyingKickStatePath = Animator.StringToHash("Base Layer.Flying Kick");
    private static readonly int ParryState = Animator.StringToHash("Blocking");
    private static readonly int ParryStatePath = Animator.StringToHash("Base Layer.Blocking");
    private static readonly int GuardState = Animator.StringToHash("Standing Block Idle");
    private static readonly int Moving = Animator.StringToHash("IsMoving");
    private static readonly int Sprinting = Animator.StringToHash("IsSprinting");
    private static readonly int Attacking = Animator.StringToHash("IsAttacking");
    private static readonly int FlyingKicking = Animator.StringToHash("IsFlyingKicking");
    private static readonly int Talking = Animator.StringToHash("IsTalking");
    private static readonly int Blocking = Animator.StringToHash("IsBlocking");
    private static readonly int Parrying = Animator.StringToHash("IsParrying");
    private static readonly int Stunned = Animator.StringToHash("IsStunned");
    private static readonly int HitReacting = Animator.StringToHash("IsHitReacting");
    private static readonly int Hit = Animator.StringToHash("Hit");
    private static readonly int HitReactionSpeed = Animator.StringToHash("HitReactionSpeed");
    private static readonly int Dead = Animator.StringToHash("IsDead");
    private static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");
    private static StunStars stunStarsPrefab;

    [SerializeField] private CharacterAttackHitbox attackHitbox;
    [SerializeField, Min(0f)] private float meleeStepDistance = 0.48f;
    [SerializeField] private Slider healthBar;
    [SerializeField] private bool canTakeDamage = true;
    [SerializeField] private bool nonLethalDefeat;
    [SerializeField, Min(1f)] private float maxHealth = 100f;
    [SerializeField, Min(0.01f)] private float hitReactionDuration = 1f;
    [SerializeField, Min(0f)] private float perfectBlockStunDuration = 3f;

    private enum BlockMode { None, Guard, Parry }

    private readonly List<AnimatorClipInfo> stateClips = new(1);
    private Animator animator;
    private EnemyCombatController enemy;
    private StunStars stunStars;
    private bool isPlayer;
    private PlayerMovement playerMovement;
    private PlayerHealthBarShake healthBarShake;
    private bool isTalking;
    private bool perfectBlockAvailable;
    private bool preserveStunOnHit;
    private BlockMode blockMode;
    private float parryEntryDeadline;
    private float blockRecoveryEndsAt;
    private float attackEndsAt;
    private float meleeStepApplied;
    private float counterDistance;
    internal bool IsDropKicking { get; private set; }
    internal bool IsStaggering { get; private set; }
    private float hitReactionEndsAt;
    private float stunEndsAt;
    private float animationSpeedBeforeRangedAttack;

    public event System.Action PerfectBlocked;
    public event System.Action GuardBlocked;
    internal event System.Action Died;
    internal event System.Action TookCharacterHit;
    internal event System.Action<float> DamagedByPlayer;
    internal event System.Action<bool> LandedCharacterHit;

    public float Health { get; private set; }
    internal float MaxHealth => maxHealth;
    internal Slider HealthBar => healthBar;
    internal CharacterAttackHitbox AttackHitbox => attackHitbox;
    public bool IsDefeated => Health <= 0f;
    public bool IsDead => IsDefeated && !nonLethalDefeat;
    public bool IsBlocking => blockMode != BlockMode.None;
    internal bool IsGuarding => blockMode == BlockMode.Guard;
    public bool IsAttacking => attackEndsAt > 0f;
    internal bool IsRangedAttacking { get; private set; }
    internal bool IsFlyingKicking { get; private set; }
    internal bool FlyingKickHasHit { get; private set; }
    public bool IsHitReacting => hitReactionEndsAt > 0f;
    public bool IsStunned => stunEndsAt > 0f;
    public bool CanAct => isActiveAndEnabled && !IsDefeated && !IsStunned && !IsHitReacting &&
        !isTalking && !IsDodging && Time.time >= blockRecoveryEndsAt;
    internal bool IsDodging => playerMovement != null && playerMovement.IsDodging;
    internal Transform ModelTransform => animator != null ? animator.transform : null;
    internal bool IsDamageable => canTakeDamage;
    internal void SetDamageable(bool value) => canTakeDamage = value;

    internal bool IsLeavingCombatAnimation => TryGetAnimationState(MeleeAttackState, out _) ||
        TryGetAnimationState(FlyingKickState, out _) || TryGetAnimationState(ParryState, out _) ||
        TryGetAnimationState(GuardState, out _);

    internal void IncreaseMaxHealth(float amount)
    {
        maxHealth += amount;
        Health += amount;
        UpdateHealthBar();
    }

    internal void HealToFull()
    {
        if (IsDefeated)
            return;

        Health = maxHealth;
        UpdateHealthBar();
    }

    internal void ResetForRecovery()
    {
        CancelActions();
        SetTalking(false);
        ClearHitReaction();
        ClearStun();
        blockRecoveryEndsAt = 0f;
        Health = maxHealth;
        UpdateHealthBar();
        SetAnimatorBool(Dead, false);

        if (HasAnimator && animator.HasState(0, IdleState))
        {
            animator.Play(IdleState, 0, 0f);
            animator.Update(0f);
        }
    }

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>(true);
        isPlayer = TryGetComponent(out playerMovement);
        TryGetComponent(out enemy);
        if (healthBar != null && isPlayer &&
            !healthBar.TryGetComponent(out healthBarShake))
            healthBarShake = healthBar.gameObject.AddComponent<PlayerHealthBarShake>();
        Health = maxHealth;
        UpdateHealthBar();
    }

    internal void RestoreTravelHealth(float maximum, float current)
    {
        maxHealth = maximum;
        Health = current;
        UpdateHealthBar();
    }

    private void Update()
    {
        if (IsAttacking)
        {
            bool attackFinished = IsFlyingKicking && TryGetAnimationState(FlyingKickState, out var kickState)
                ? kickState.normalizedTime >= 1f
                : Time.time >= attackEndsAt;
            if (IsDropKicking && TryGetAnimationState(DropKick, out var counter))
                attackFinished = counter.normalizedTime >= .91f;
            if (attackFinished)
                CancelAttack();
        }

        if (IsHitReacting && Time.time >= hitReactionEndsAt)
            ClearHitReaction();

        if (IsStunned && Time.time >= stunEndsAt)
            ClearStun();

        if (blockMode == BlockMode.Parry)
        {
            bool isPlayingParry = TryGetAnimationState(ParryState, out var state);
            if (isPlayingParry ? state.normalizedTime >= 1f : Time.time >= parryEntryDeadline)
                EndBlock();
        }
    }

    private void OnDisable()
    {
        CancelActions();
        SetTalking(false);
        ClearStun();
    }

    public void SetLocomotion(bool moving, bool sprinting)
    {
        SetAnimatorBool(Moving, moving);
        SetAnimatorBool(Sprinting, moving && sprinting);
    }

    public void SetTalking(bool talking)
    {
        isTalking = talking && !IsDead;
        if (isTalking)
            CancelActions();
        SetAnimatorBool(Talking, isTalking);
    }

    public bool TryAttack(float duration)
    {
        return TryStartAttack(duration, false);
    }

    internal bool TryContinuousMelee(float duration)
    {
        if (!TryAttack(duration)) return false;
        // Consecutive swings can clear and set IsAttacking in the same Animator update.
        animator.Play(MeleeAttackStatePath, 0, 0f);
        return true;
    }

    internal bool TryRangedAttack(float duration, float animationSpeed, bool returnFromParry = false)
    {
        if (returnFromParry && (!HasAnimator || !animator.HasState(0, MeleeAttackStatePath)))
            return false;
        if (!TryStartAttack(duration / animationSpeed, false, returnFromParry))
            return false;

        IsRangedAttacking = true;
        animationSpeedBeforeRangedAttack = animator.speed;
        animator.speed *= animationSpeed;
        if (returnFromParry)
            animator.Play(MeleeAttackStatePath, 0, 0f);
        return true;
    }

    internal bool TryFlyingKick()
    {
        return HasAnimator && animator.HasState(0, FlyingKickStatePath) &&
            TryStartAttack(AnimationEntryTimeout, true);
    }

    internal bool TryDropKick(float distance)
    {
        if (!isPlayer || !CanAct || IsAttacking || IsBlocking || !HasAnimator || !animator.HasState(0, DropKickPath) ||
            !attackHitbox || !attackHitbox.isActiveAndEnabled)
            return false;

        IsDropKicking = true;
        attackEndsAt = Time.time + AnimationEntryTimeout;
        counterDistance = Mathf.Clamp(distance - .98f, 0f, 1.55f);
        meleeStepApplied = 0f;
        SetLocomotion(false, false);
        // Skip the preparatory idle and start at the crouch before takeoff.
        animator.CrossFadeInFixedTime(DropKickPath, .075f, 0, .34f);
        return true;
    }

    private bool TryStartAttack(float duration, bool flyingKick, bool returnFromParry = false)
    {
        bool canAttackFromBlockState = returnFromParry ? blockMode == BlockMode.Parry : !IsBlocking;
        if (!CanAct || IsAttacking || !canAttackFromBlockState || duration <= 0f || !HasAnimator ||
            attackHitbox == null || !attackHitbox.isActiveAndEnabled)
            return false;

        if (returnFromParry)
            EndBlock(0f);
        attackEndsAt = Time.time + duration;
        meleeStepApplied = 0f;
        IsFlyingKicking = flyingKick;
        SetLocomotion(false, false);
        SetAnimatorBool(flyingKick ? FlyingKicking : Attacking, true);
        return true;
    }

    // Both movement controllers consume the same animation-timed step. Blocked
    // movement is spent so it cannot accumulate and burst forward later.
    internal float ConsumeMeleeStep()
    {
        float travel = IsDropKicking ? counterDistance : meleeStepDistance;
        if (!IsAttacking || IsFlyingKicking || IsRangedAttacking || !CanAct ||
            meleeStepApplied >= travel || !TryGetAnimationFrame(IsDropKicking ? DropKick : MeleeAttackState, out float frame))
            return 0f;

        float progress = IsDropKicking ? Mathf.InverseLerp(21, 38, frame)
            : Mathf.InverseLerp(MeleeStepStartFrame, FirstAttackHitFrame - 2, frame);
        float distance = Mathf.SmoothStep(0f, travel, progress);
        float step = Mathf.Max(0f, distance - meleeStepApplied);
        meleeStepApplied += step;
        return step;
    }

    internal bool IsAttackHitWindowOpen()
    {
        if (!IsAttacking || IsRangedAttacking || !CanAct)
            return false;

        if (IsDropKicking)
            return IsWithinAnimationFrames(DropKick, 38, 46);
        return IsFlyingKicking
            ? IsWithinAnimationFrames(FlyingKickState, FirstFlyingKickHitFrame, LastFlyingKickHitFrame)
            : IsWithinAnimationFrames(MeleeAttackState, FirstAttackHitFrame, LastAttackHitFrame);
    }

    internal bool TryGetFlyingKickFrame(out float frame) => TryGetAnimationFrame(FlyingKickState, out frame);

    internal bool IsRangedAttackAtReleaseFrame() => IsRangedAttacking && CanAct &&
        TryGetAnimationFrame(MeleeAttackState, out float frame) && frame >= FirstAttackHitFrame;

    // A missing state during the exit blend is not another wind-up.
    internal bool InEnemyWindup()
    {
        int state = IsFlyingKicking ? FlyingKickState : MeleeAttackState;
        return IsAttacking && TryGetAnimationFrame(state, out float frame) &&
            frame < (IsFlyingKicking ? FirstFlyingKickHitFrame : FirstAttackHitFrame);
    }

    internal void RepeatSpearThrow(float duration, float animationSpeed)
    {
        animator.speed = animationSpeedBeforeRangedAttack * animationSpeed;
        attackEndsAt = Time.time + duration;
        animator.Play(MeleeAttackStatePath, 0, 0f);
    }

    internal void ConfirmAttackHit()
    {
        if (IsFlyingKicking)
            FlyingKickHasHit = true;
    }

    internal void ReportLandedHit(bool flyingKick) => LandedCharacterHit?.Invoke(flyingKick);

    private bool TryGetAnimationState(int stateHash, out AnimatorStateInfo state)
    {
        state = default;
        if (!HasAnimator)
            return false;
        const int layer = 0;
        state = animator.IsInTransition(layer)
            ? animator.GetNextAnimatorStateInfo(layer)
            : animator.GetCurrentAnimatorStateInfo(layer);
        return state.shortNameHash == stateHash;
    }

    private bool IsWithinAnimationFrames(int stateHash, int firstFrame, int lastFrame)
    {
        return TryGetAnimationFrame(stateHash, out float frame) && frame >= firstFrame && frame < lastFrame + 1;
    }

    private bool TryGetAnimationFrame(int stateHash, out float frame)
    {
        frame = 0f;
        if (!TryGetAnimationState(stateHash, out var state))
            return false;

        const int layer = 0;
        if (animator.IsInTransition(layer))
            animator.GetNextAnimatorClipInfo(layer, stateClips);
        else
            animator.GetCurrentAnimatorClipInfo(layer, stateClips);
        if (stateClips.Count == 0)
            return false;

        AnimationClip clip = stateClips[0].clip;
        frame = state.normalizedTime * Mathf.Round(clip.length * clip.frameRate);
        return true;
    }

    public bool TryBeginBlock() => TryStartBlock(BlockMode.Guard);

    internal bool TryBeginParry()
    {
        if (!HasAnimator || !animator.HasState(0, ParryStatePath) || !TryStartBlock(BlockMode.Parry))
            return false;

        perfectBlockAvailable = true;
        parryEntryDeadline = Time.time + AnimationEntryTimeout;
        return true;
    }

    private bool TryStartBlock(BlockMode mode)
    {
        if (!CanAct || IsAttacking || IsBlocking)
            return false;

        blockMode = mode;
        SetLocomotion(false, false);
        SetAnimatorBool(mode == BlockMode.Guard ? Blocking : Parrying, true);
        return true;
    }

    public void EndBlock() => EndBlock(BlockRecoveryDuration);

    private void EndBlock(float recoveryDuration)
    {
        if (!IsBlocking)
            return;

        int parameter = IsGuarding ? Blocking : Parrying;
        blockMode = BlockMode.None;
        perfectBlockAvailable = false;
        blockRecoveryEndsAt = Time.time + recoveryDuration;
        SetAnimatorBool(parameter, false);
    }

    public void CancelActions()
    {
        if (IsDodging)
            playerMovement.EndDodge();
        EndBlock();
        CancelAttack();
        SetLocomotion(false, false);
    }

    /// <returns>True if the hit dealt damage.</returns>
    public bool ReceiveHit(float damage, CharacterCombat attacker) => ReceiveHit(damage, attacker, 0f, null);

    internal bool ReceiveHit(float damage, CharacterCombat attacker, float stunDuration, SpearProjectile spear)
    {
        if (!isActiveAndEnabled || !canTakeDamage || IsDefeated || damage <= 0f || attacker == this)
            return false;

        if (enemy && attacker && attacker.isPlayer && enemy.TryEvadeHit(attacker, animator))
            return false;

        if (IsDodging && attacker != null && playerMovement.EvadeHit(attacker, spear))
            return false;

        if (IsBlocking && IsAttackerInFront(attacker, spear))
        {
            if (IsGuarding)
            {
                GuardBlocked?.Invoke();
                return false;
            }

            if (perfectBlockAvailable &&
                IsWithinAnimationFrames(ParryState, FirstPerfectBlockFrame, LastPerfectBlockFrame))
            {
                perfectBlockAvailable = false;
                if (spear != null)
                    spear.TryCatchBy(this);
                else
                    attacker?.ApplyStun(perfectBlockStunDuration);
                PerfectBlocked?.Invoke();
                return false;
            }
        }

        if (isPlayer && DeveloperMode.Has(DeveloperOption.GodMode))
            return false;

        bool dropKick = spear == null && attacker != null && attacker.IsDropKicking;
        bool flyingKick = spear == null && attacker != null && attacker.IsFlyingKicking;
        bool oneHit = !isPlayer && attacker != null && attacker.isPlayer && DeveloperMode.Has(DeveloperOption.OnePunchMan);
        float previousHealth = Health;
        Health = oneHit ? 0f : Mathf.Max(0f, Health - (IsStunned ? damage * 2f : damage));
        UpdateHealthBar();
        if (attacker && attacker.isPlayer && Health < previousHealth)
            DamagedByPlayer?.Invoke(previousHealth - Health);
        BarHighlight.Show(healthBar, previousHealth / maxHealth, false);
        if (attacker != null && healthBarShake != null)
            healthBarShake.Play();

        if (IsDead)
        {
            CancelActions();
            ClearStun();
            ClearHitReaction();
            SetTalking(false);
            SetAnimatorBool(Dead, true);
            Died?.Invoke();
        }
        else
        {
            if (IsDefeated)
                ClearStun();
            if (dropKick && !isPlayer && HasAnimator && animator.HasState(0, StaggerPath))
            {
                CancelActions();
                ClearStun();
                animator.ResetTrigger(Hit);
                IsStaggering = true;
                hitReactionEndsAt = Time.time + 1.42f;
                SetAnimatorBool(HitReacting, true);
                animator.CrossFadeInFixedTime(StaggerPath, .055f, 0, 0f);
            }
            else if (stunDuration > 0f && !IsDefeated)
            {
                ApplyStun(isPlayer ? stunDuration * PlayerHitRecoveryScale : stunDuration);
                preserveStunOnHit = true;
            }
            else if (!preserveStunOnHit)
                PlayHitReaction(attacker);
        }

        if (attacker != null)
        {
            TookCharacterHit?.Invoke();
            attacker.ReportLandedHit(flyingKick || dropKick);
        }
        return true;
    }

    private bool IsAttackerInFront(CharacterCombat attacker, SpearProjectile spear)
    {
        if (attacker == null)
            return false;

        Vector3 sourceDirection = spear != null ? -spear.transform.forward : attacker.transform.position - transform.position;
        Vector3 toAttacker = Vector3.ProjectOnPlane(sourceDirection, Vector3.up);
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        float facingDot = Vector3.Dot(forward.normalized, toAttacker.normalized);
        return facingDot >= MinimumBlockDot || Mathf.Approximately(facingDot, MinimumBlockDot);
    }

    internal void PlayHitReaction(CharacterCombat attacker = null)
    {
        if (IsDead)
            return;

        CancelActions();
        ClearStun();
        float duration = hitReactionDuration;
        IsStaggering = false;
        if (attacker != null && attacker.IsFlyingKicking)
            duration += FlyingKickHitReactionBonus;
        else if (!isPlayer && attacker != null && attacker.isPlayer)
            duration *= EnemyNormalHitDurationScale;
        if (isPlayer && attacker != null)
            duration *= PlayerHitRecoveryScale;
        hitReactionEndsAt = Time.time + duration;
        SetAnimatorBool(HitReacting, true);
        if (HasAnimator)
        {
            animator.SetFloat(HitReactionSpeed, hitReactionDuration / duration);
            animator.SetTrigger(Hit);
        }
    }

    private void ApplyStun(float duration)
    {
        if (!isActiveAndEnabled || IsDead || duration <= 0f)
            return;

        CancelActions();
        ClearHitReaction();
        stunEndsAt = Mathf.Max(stunEndsAt, Time.time + duration);
        SetAnimatorBool(Stunned, true);
        if (stunStars == null)
        {
            if (stunStarsPrefab == null)
                stunStarsPrefab = Resources.Load<GameObject>("Combat/Stun Stars")?.GetComponent<StunStars>();
            if (stunStarsPrefab != null)
                stunStars = Instantiate(stunStarsPrefab, transform);
        }
        if (stunStars != null)
            stunStars.Show(animator);
    }

    private void CancelAttack()
    {
        if (!IsAttacking)
            return;

        attackEndsAt = 0f;
        if (IsDropKicking)
        {
            IsDropKicking = false;
            playerMovement.EndCounterFocus();
            ReturnFromCounter();
        }
        if (attackHitbox != null)
            attackHitbox.ResetSwing();
        SetAnimatorBool(IsFlyingKicking ? FlyingKicking : Attacking, false);
        if (IsRangedAttacking)
        {
            IsRangedAttacking = false;
            if (animator != null)
                animator.speed = animationSpeedBeforeRangedAttack;
        }
        IsFlyingKicking = false;
        FlyingKickHasHit = false;
    }

    private void ClearHitReaction()
    {
        if (IsStaggering)
        {
            IsStaggering = false;
            ReturnFromCounter();
        }
        hitReactionEndsAt = 0f;
        SetAnimatorBool(HitReacting, false);
        if (HasAnimator)
            animator.ResetTrigger(Hit);
    }

    private void ReturnFromCounter()
    {
        if (HasAnimator && animator.isActiveAndEnabled && !IsDead)
            animator.CrossFadeInFixedTime(IdleState, .12f, 0, 0f);
    }

    private void ClearStun()
    {
        if (!IsStunned)
            return;

        stunEndsAt = 0f;
        preserveStunOnHit = false;
        SetAnimatorBool(Stunned, false);
        if (stunStars != null)
            stunStars.gameObject.SetActive(false);
    }

    private void UpdateHealthBar()
    {
        if (healthBar != null)
            healthBar.normalizedValue = Health / maxHealth;
    }

    private bool HasAnimator => animator != null && animator.runtimeAnimatorController != null;

    private void SetAnimatorBool(int parameter, bool value)
    {
        if (HasAnimator)
            animator.SetBool(parameter, value);
    }
}
