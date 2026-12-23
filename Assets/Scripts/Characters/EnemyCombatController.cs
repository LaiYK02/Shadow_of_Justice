using UnityEngine;
using UnityEngine.AI;

/// <summary>Controls navigation and melee attacks after an enemy joins a fight.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent))]
public class EnemyCombatController : MonoBehaviour
{
    private const float RepathInterval = 0.2f;
    private const float AttackFacingTolerance = 12f;
    private const float HomeWalkSpeed = 2.2f;
    private const float HomeStoppingDistance = 0.08f;
    private const float AttackRunMultiplier = 1.4f;
    private const float RetreatChanceOnHit = 0.7f;
    private const float WalkSpeed = 1.65f;
    private const float RetreatDuration = 0.42f;
    private const float KickMinRange = 2.5f;
    internal float KickMaxRange => finalBoss ? 8f : 6f;
    private float KickCooldown => finalBoss ? 3f : 5f;
    private const float MeleeCost = 22f;
    private const float KickCost = 34f;
    private const float SpearCost = 30f;
    private const float DodgeCost = 26f;
    private const float SprintCostPerSecond = 4f;
    private float DodgeCooldown => finalBoss ? 2f : 3f;
    private const float WindupDodgeCost = 8f;
    private bool finalBoss;
    private bool finishingAttack;
    private float recoveryUntil;
    private static readonly int DodgeState = Animator.StringToHash("Base Layer.Dodging Right");
    private enum Intent { Idle, Walk, Attack, Dodge, Recover }
    private Intent intent;
    private float nextDodgeTime;
    private float dodgeStarted;
    private float recoveryRate = 19f;
    private bool usesPerfectDodge;
    internal float MaxEnergy { get; private set; } = 80f;
    internal float Energy { get; private set; }
    internal bool Recovering { get; private set; }

    [SerializeField] private CharacterCombat combat;
    [SerializeField] private DialogueManager dialogueManager;
    [SerializeField] private Canvas healthDisplay;
    [SerializeField] private CombatArena arena;
    [SerializeField, Min(0.1f)] private float attackRange = 1f;
    [SerializeField, Min(0.1f)] private float attackDuration = 1f;
    [SerializeField, Min(0f)] private float attackCooldown = 0.65f;

    private NavMeshAgent agent;
    private Animator strideAnimator;
    private Material warningMaterial;
    private SkinnedMeshRenderer[] warningMeshes;
    private bool warningVisible;
    private static readonly int StrideX = Animator.StringToHash("StrideX");
    private static readonly int StrideZ = Animator.StringToHash("StrideZ");
    private EnemySpearAttack spearAttack;
    private EnemyFightHUD fightHUD;
    private CharacterCombat target;
    private Vector3 homePosition;
    private Quaternion homeRotation;
    private float combatSpeed;
    private float combatStoppingDistance;
    private bool returningHome;
    private float nextRepathTime;
    private float nextAttackTime;
    private float swingEndsAt;
    private float retreatEndsAt;
    private float strafeSide;
    private float nextKickTime;
    private Vector3 kickAim;
    private bool kickStopped;
    private const float KickInterval = 9f;
    private const float SpearInterval = 14f;
    private float kickDue, spearDue, setupDeadline, retryAfter;
    private enum Special { None, Kick, Spear }
    private Special setup;
    private bool turningToStrike;
    internal void OnSpearReleased() => spearDue = Time.time + SpearInterval;
    private float kickProgress;
    private bool usesFlyingKick;

    internal void ConfigureCombat(float capacity, float regen, bool kick = false, bool dodge = false, bool boss = false)
    {
        finalBoss = boss;
        MaxEnergy = capacity;
        recoveryRate = regen;
        usesFlyingKick = kick;
        usesPerfectDodge = dodge;
    }

    private void Spend(float amount)
    {
        Energy = Mathf.Max(0f, Energy - amount);
        // Always reserve enough for the most expensive available attack.
        if (Energy < (usesFlyingKick ? KickCost : MeleeCost))
            Recovering = true;
    }

    internal bool TryEvadeHit(CharacterCombat attacker, Animator animator)
    {
        if (!usesPerfectDodge || !isActiveAndEnabled || !IsFightingAgainst(attacker) ||
            !combat.CanAct || !agent.isOnNavMesh ||
            (dialogueManager && dialogueManager.IsPlaying))
            return false;
        if (intent == Intent.Dodge)
            return Time.time - dodgeStarted < .52f;
        if (Time.time < nextDodgeTime || Time.time < recoveryUntil ||
            !animator || !animator.HasState(0, DodgeState))
            return false;

        static bool IsRestPose(AnimatorStateInfo state) => state.IsName("Idle") || state.IsName("Walking");
        if (combat.IsAttacking)
        {
            if (!finalBoss || Energy < WindupDodgeCost || !combat.InEnemyWindup() ||
                (combat.IsRangedAttacking && spearAttack.VolleyCommitted))
                return false;
            if (combat.IsRangedAttacking)
                spearAttack.CancelWindup();
            combat.CancelActions();
            kickAim = Vector3.zero;
            nextAttackTime = Time.time;
            Spend(WindupDodgeCost);
        }
        else
        {
            bool resting = finalBoss && intent == Intent.Recover;
            if ((!resting && intent != Intent.Idle && intent != Intent.Walk) ||
                (!finalBoss && (Recovering || Time.time >= nextAttackTime || Energy < DodgeCost)) ||
                !IsRestPose(animator.GetCurrentAnimatorStateInfo(0)) ||
                (animator.IsInTransition(0) && !IsRestPose(animator.GetNextAnimatorStateInfo(0))))
                return false;
            if (!finalBoss)
                Spend(DodgeCost);
        }

        finishingAttack = false;
        intent = Intent.Dodge;
        dodgeStarted = Time.time;
        nextDodgeTime = dodgeStarted + DodgeCooldown;
        StopMoving();
        Vector3 direction = Vector3.ProjectOnPlane(attacker.transform.position - transform.position, Vector3.up);
        if (direction.sqrMagnitude > .001f)
            transform.rotation = Quaternion.LookRotation(direction);
        animator.CrossFadeInFixedTime(DodgeState, .04f, 0, .16f);
        PerfectBlockBurst.PlayImpact(transform.position + Vector3.up * 1.2f);
        return true;
    }

    public bool IsFighting => target != null;
    internal CharacterCombat Combat => combat;
    internal bool IsFightingAgainst(CharacterCombat opponent) => target != null && target == opponent;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        spearAttack = GetComponent<EnemySpearAttack>();
        homePosition = transform.position;
        homeRotation = transform.rotation;
        combatSpeed = agent.speed;
        combatStoppingDistance = agent.stoppingDistance;
        agent.updateRotation = false;
        agent.enabled = false;
        if (healthDisplay != null)
            healthDisplay.enabled = false;
    }

    public bool TryBeginFight(CharacterCombat opponent)
    {
        if (IsFighting || returningHome || opponent == null || opponent == combat || opponent.IsDead ||
            combat == null || combat.IsDefeated || !isActiveAndEnabled)
            return false;

        agent.enabled = true;
        if (!agent.isOnNavMesh)
        {
            agent.enabled = false;
            Debug.LogError("The enemy could not join the fight because it is outside the NavMesh.", this);
            return false;
        }

        if (finalBoss && !spearAttack)
            spearAttack = Instantiate(Resources.Load<EnemySpearAttack>("Combat/Malik Spear"), transform);
        target = opponent;
        GameSoundEffects.Instance?.Score?.BeginFight(this);
        strideAnimator = combat.ModelTransform ? combat.ModelTransform.GetComponent<Animator>() : null;
        combat.LandedCharacterHit += OnLandedHit;
        retreatEndsAt = 0f;
        if (arena != null)
            arena.Open(target.transform, transform.position);
        nextRepathTime = Time.time;
        Energy = MaxEnergy;
        Recovering = false;
        intent = Intent.Idle;
        nextDodgeTime = Time.time;
        finishingAttack = false;
        recoveryUntil = 0f;
        nextAttackTime = Time.time + (usesPerfectDodge ? .75f : 0f);
        strafeSide = 1f;
        nextKickTime = Time.time;
        kickDue = Time.time + KickInterval;
        spearDue = Time.time + SpearInterval;
        setup = Special.None;
        retryAfter = 0f;
        kickAim = Vector3.zero;
        if (fightHUD == null && healthDisplay && combat.HealthBar && target.HealthBar)
            fightHUD = new EnemyFightHUD(name, combat, healthDisplay, target.HealthBar.transform.parent);
        if (fightHUD != null)
        {
            fightHUD.Hide();
            combat.DamagedByPlayer += fightHUD.ShowDamage;
        }
        return true;
    }

    private void Update()
    {
        if (Time.timeScale <= 0f)
            return;

        if (returningHome)
        {
            UpdateReturnHome();
            return;
        }

        if (target == null || target.IsDead || combat == null || combat.IsDefeated)
        {
            EndFight();
            return;
        }

        bool inDialogue = dialogueManager != null && dialogueManager.IsPlaying;

        if (inDialogue)
            combat.CancelActions();
        if (finalBoss && finishingAttack && !combat.IsAttacking)
        {
            finishingAttack = false;
            recoveryUntil = Time.time + .35f;
            nextAttackTime = Mathf.Max(nextAttackTime, recoveryUntil);
        }
        if (intent == Intent.Dodge)
        {
            if (!inDialogue && combat.CanAct && Time.time - dodgeStarted < 1f)
                return;
            intent = Intent.Idle;
        }
        if (inDialogue || !agent.isOnNavMesh || !combat.CanAct || combat.IsAttacking)
        {
            if (inDialogue || !agent.isOnNavMesh || !combat.CanAct)
                retreatEndsAt = 0f;
            StopMoving();
            if (!inDialogue && agent.isOnNavMesh && combat.IsFlyingKicking)
                AdvanceKick();
            else if (!inDialogue && agent.isOnNavMesh && combat.IsAttacking)
                StepIntoMelee();
            else if (!inDialogue && agent.isOnNavMesh && combat.IsStaggering)
            {
                Vector3 away = Vector3.ProjectOnPlane(transform.position - target.transform.position, Vector3.up);
                if (away.sqrMagnitude > .001f)
                {
                    transform.rotation = Quaternion.LookRotation(-away);
                    MoveSafely(away.normalized, 1.25f * Time.deltaTime);
                }
            }
            return;
        }

        Vector3 targetOffset = target.transform.position - transform.position;
        float heightDifference = Mathf.Abs(targetOffset.y + agent.baseOffset);
        targetOffset.y = 0f;
        if (kickAim != Vector3.zero)
        {
            kickAim = Vector3.zero;
            nextAttackTime = Time.time + attackCooldown;
            strafeSide = Random.value < .5f ? -1f : 1f;
        }
        if (Recovering)
        {
            setup = Special.None;
            intent = Intent.Recover;
            Energy = Mathf.MoveTowards(Energy, MaxEnergy, recoveryRate * Time.deltaTime);
            Recovering = Energy < MaxEnergy;
            Reposition(targetOffset);
            return;
        }
        if (Time.time < nextAttackTime)
        {
            intent = Intent.Walk;
            Energy = Mathf.Min(MaxEnergy, Energy + 3f * Time.deltaTime);
            Reposition(targetOffset);
            return;
        }
        // Includes pursuit, turning to aim and unsuccessful start attempts.
        intent = Intent.Attack;
        if (usesFlyingKick && PrepareSpecial(targetOffset))
            return;
        if (setup == Special.None && targetOffset.sqrMagnitude <= attackRange * attackRange && heightDifference <= attackRange)
        {
            StopMoving();
            Face(targetOffset);
            if (Vector3.Angle(transform.forward, targetOffset) <= AttackFacingTolerance &&
                (attackCooldown <= 0f ? combat.TryContinuousMelee(attackDuration) : combat.TryAttack(attackDuration)))
            {
                Spend(MeleeCost);
                finishingAttack = finalBoss;
                swingEndsAt = Time.time + attackDuration;
                nextAttackTime = swingEndsAt + attackCooldown * Random.Range(0.7f, 1.6f);
                strafeSide = Random.value < 0.5f ? -1f : 1f;
                retreatEndsAt = 0f;
            }
            return;
        }

        // Close the gap normally while the kick is cooling down or the lane is blocked.
        if (setup != Special.Spear && usesFlyingKick && Time.time >= nextKickTime && heightDifference <= attackRange &&
            targetOffset.sqrMagnitude >= KickMinRange * KickMinRange &&
            targetOffset.sqrMagnitude <= KickMaxRange * KickMaxRange &&
            !agent.Raycast(target.transform.position, out _))
        {
            StopMoving();
            Face(targetOffset);
            if (Vector3.Angle(transform.forward, targetOffset) > AttackFacingTolerance)
                return;
            if (combat.TryFlyingKick())
            {
                Spend(KickCost);
                finishingAttack = finalBoss;
                setup = Special.None;
                kickDue = Time.time + KickInterval;
                kickAim = targetOffset.normalized;
                kickStopped = false;
                transform.rotation = Quaternion.LookRotation(kickAim);
                kickProgress = 0f;
                nextKickTime = Time.time + KickCooldown;
                nextRepathTime = Time.time;
                agent.ResetPath();
                return;
            }
        }

        if (spearAttack != null && spearAttack.CanThrowAt(target, setup == Special.Spear))
        {
            StopMoving();
            Face(targetOffset);
            if (Vector3.Angle(transform.forward, targetOffset) <= AttackFacingTolerance &&
                spearAttack.TryStartThrow(target, attackDuration, finalBoss ? 3 : 1, setup == Special.Spear))
            {
                finishingAttack = finalBoss;
                setup = Special.None;
                Spend(SpearCost);
            }
            return;
        }

        // Brake only over the last stride so a fast approach can't carry us into the player.
        float remaining = Mathf.Max(0f, targetOffset.magnitude - combatStoppingDistance);
        float brakingSpeed = Mathf.Sqrt(2f * agent.acceleration * remaining);
        agent.speed = Mathf.Min(combatSpeed * AttackRunMultiplier, Mathf.Max(WalkSpeed, brakingSpeed));
        agent.isStopped = false;
        if (Time.time >= nextRepathTime)
        {
            nextRepathTime = Time.time + RepathInterval;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (NavMesh.SamplePosition(target.transform.position, out NavMeshHit point, 2f, filter))
                agent.SetDestination(point.position);
            else
                agent.ResetPath();
        }

        Vector3 velocity = agent.velocity;
        velocity.y = 0f;
        bool moving = velocity.sqrMagnitude > 0.04f;
        if (moving)
        {
            Spend(SprintCostPerSecond * Time.deltaTime);
            FacePlayerAndStride(targetOffset, velocity);
        }
        combat.SetLocomotion(moving, moving);
    }

    // Prefer the longest overdue move. Bound a failed retreat so a cornered
    // enemy can fight back even when the player keeps closing the gap.
    private bool PrepareSpecial(Vector3 offset)
    {
        float now = Time.time;
        if (now < retryAfter) return false;
        float distance = offset.magnitude;
        if (setup == Special.None)
        {
            if (distance > KickMaxRange) return false;
            bool kick = now >= kickDue && now >= nextKickTime && Energy >= KickCost;
            bool spear = spearAttack && now >= spearDue && spearAttack.Ready && Energy >= SpearCost;
            if (!kick && !spear) return false;
            setup = spear && (!kick || spearDue < kickDue) ? Special.Spear : Special.Kick;
            turningToStrike = false;
            setupDeadline = now + 2.2f;
        }

        if (now < setupDeadline)
        {
            // Leave room for pursuit during the turn and the throw animation.
            float desired = setup == Special.Spear ? 5.9f : 4.25f;
            if (distance >= desired || turningToStrike)
            {
                turningToStrike = true;
                if (setup == Special.Spear ? spearAttack.CanThrowAt(target, true) :
                    distance >= KickMinRange && distance <= KickMaxRange && !agent.Raycast(target.transform.position, out _))
                    return false;
            }
            else
            {
                StopMoving();
                nextRepathTime = now;
                Vector3 away = distance > .01f ? -offset.normalized : -transform.forward;
                float step = 9f * Time.deltaTime;
                foreach (float angle in EscapeAngles)
                {
                    Vector3 direction = Quaternion.AngleAxis(angle * strafeSide, Vector3.up) * away;
                    if (!TryMove(direction, step)) continue;
                    FacePlayerAndStride(offset, direction);
                    combat.SetLocomotion(true, true);
                    Spend(SprintCostPerSecond * Time.deltaTime);
                    return true;
                }
            }
        }
        setup = Special.None;
        retryAfter = now + 2f;
        return false;
    }

    private static readonly float[] EscapeAngles = { 0f, 45f, -45f, 80f, -80f, 100f, -100f, 115f, -115f };

    private void OnLandedHit(bool flyingKick)
    {
        if (attackCooldown <= 0f || !combat.IsAttacking || combat.IsRangedAttacking || flyingKick ||
            Random.value >= RetreatChanceOnHit)
            return;

        // Start the backstep after the swing finishes, then circle for the remaining pause.
        retreatEndsAt = swingEndsAt + RetreatDuration;
        nextAttackTime += RetreatDuration;
    }

    private void FacePlayerAndStride(Vector3 toPlayer, Vector3 movement)
    {
        if (toPlayer.sqrMagnitude > .0001f)
            transform.rotation = Quaternion.LookRotation(toPlayer);
        if (!strideAnimator) return;
        Vector3 local = transform.InverseTransformDirection(movement.normalized);
        strideAnimator.SetFloat(StrideX, local.x, .04f, Time.deltaTime);
        strideAnimator.SetFloat(StrideZ, local.z, .04f, Time.deltaTime);
    }

    private void Reposition(Vector3 toPlayer)
    {
        agent.isStopped = true;
        nextRepathTime = Time.time;
        Vector3 forward = toPlayer.normalized;
        Vector3 side = Vector3.Cross(Vector3.up, forward) * strafeSide;
        Vector3 step = -forward;
        bool moved = Time.time < retreatEndsAt && toPlayer.sqrMagnitude < 4f && TryWalk(step);
        if (!moved)
        {
            retreatEndsAt = 0f;
            step = side;
            moved = TryWalk(step);
            if (!moved && TryWalk(-side))
            {
                strafeSide = -strafeSide;
                step = -side;
                moved = true;
            }
        }
        FacePlayerAndStride(toPlayer, moved ? step : forward);
        combat.SetLocomotion(moved, false);
    }

    private bool TryWalk(Vector3 direction) => TryMove(direction, WalkSpeed * Time.deltaTime);

    private bool TryMove(Vector3 direction, float step)
    {
        if (direction.sqrMagnitude < 0.001f) return false;
        Vector3 origin = transform.position + Vector3.up * (0.9f - agent.baseOffset);
        // Temporary arena walls aren't baked into the navigation mesh.
        if (agent.Raycast(transform.position + direction * step, out _) ||
            Physics.SphereCast(origin, agent.radius, direction, out _, step + 0.05f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return false;

        agent.Move(direction * step);
        return true;
    }

    private void LateUpdate()
    {
        SetAttackWarning(IsFighting && combat.CanAct && combat.InEnemyWindup());
        if (fightHUD != null && (IsFighting || fightHUD.ShowingFinalHit))
            fightHUD.Refresh(dialogueManager == null || !dialogueManager.IsPlaying);
    }

    private void SetAttackWarning(bool visible)
    {
        if (warningVisible == visible) return;
        warningVisible = visible;
        if (warningMeshes == null)
        {
            // Follow the animated skeleton without changing the character's own materials.
            var bodies = combat.ModelTransform.GetComponentsInChildren<SkinnedMeshRenderer>();
            warningMaterial = new Material(Resources.Load<Shader>("Combat/AttackWarning"));
            warningMeshes = new SkinnedMeshRenderer[bodies.Length];
            for (int i = 0; i < bodies.Length; i++)
            {
                var body = bodies[i];
                if (!body.enabled || !body.sharedMesh) continue;
                var overlay = new GameObject("Attack Warning") { layer = body.gameObject.layer };
                overlay.transform.SetParent(body.transform, false);
                var mesh = overlay.AddComponent<SkinnedMeshRenderer>();
                mesh.sharedMesh = body.sharedMesh;
                mesh.bones = body.bones;
                mesh.rootBone = body.rootBone;
                mesh.localBounds = body.localBounds;
                mesh.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mesh.receiveShadows = false;
                var materials = new Material[body.sharedMesh.subMeshCount];
                System.Array.Fill(materials, warningMaterial);
                mesh.sharedMaterials = materials;
                warningMeshes[i] = mesh;
            }
        }
        foreach (var mesh in warningMeshes)
            if (mesh) mesh.enabled = visible;
    }

    private void OnDestroy()
    {
        if (warningMaterial) Destroy(warningMaterial);
    }

    private void OnDisable() => EndFight();

    internal void EndFight()
    {
        SetAttackWarning(false);
        if (strideAnimator)
        {
            strideAnimator.SetFloat(StrideX, 0f);
            strideAnimator.SetFloat(StrideZ, 1f);
            strideAnimator = null;
        }
        if (combat != null && !ReferenceEquals(target, null))
        {
            combat.LandedCharacterHit -= OnLandedHit;
            if (fightHUD != null)
                combat.DamagedByPlayer -= fightHUD.ShowDamage;
        }
        if (arena != null)
            arena.Close();
        if (!ReferenceEquals(target, null))
            GameSoundEffects.Instance?.Score?.EndFight(this);
        target = null;
        intent = Intent.Idle;
        Recovering = false;
        StopReturningHome();
        if (agent != null && agent.enabled)
        {
            agent.enabled = false;
            if (combat != null)
                combat.CancelActions();
            spearAttack?.ResetAttack();
        }
        if (fightHUD != null && (!isActiveAndEnabled || !fightHUD.ShowingFinalHit))
            fightHUD.Hide();
    }

    internal bool IsReturningHome => returningHome;

    internal void ReturnHome()
    {
        if (!isActiveAndEnabled || returningHome || combat == null || combat.IsDead)
            return;

        EndFight();
        combat.SetDamageable(false);
        if ((transform.position - homePosition).sqrMagnitude < 0.02f)
        {
            transform.SetPositionAndRotation(homePosition, homeRotation);
            return;
        }

        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        Vector3 baseHeight = Vector3.up * agent.baseOffset;
        var path = new NavMeshPath();
        if (!NavMesh.SamplePosition(transform.position - baseHeight, out NavMeshHit start, 1.5f, filter) ||
            !NavMesh.SamplePosition(homePosition - baseHeight, out NavMeshHit finish, 1.5f, filter) ||
            !NavMesh.CalculatePath(start.position, finish.position, filter, path) ||
            path.status != NavMeshPathStatus.PathComplete)
            return;

        agent.enabled = true;
        if ((!agent.isOnNavMesh && !agent.Warp(start.position)) || !agent.SetPath(path))
        {
            agent.enabled = false;
            return;
        }

        agent.speed = Mathf.Min(combatSpeed, HomeWalkSpeed);
        agent.stoppingDistance = HomeStoppingDistance;
        agent.isStopped = false;
        returningHome = true;
    }

    private void UpdateReturnHome()
    {
        if (combat.IsDead || !agent.isOnNavMesh || agent.pathStatus != NavMeshPathStatus.PathComplete)
        {
            StopReturningHome();
            return;
        }

        if (!agent.pathPending && agent.remainingDistance <= HomeStoppingDistance + 0.05f)
        {
            StopReturningHome();
            transform.SetPositionAndRotation(homePosition, homeRotation);
            return;
        }

        Vector3 velocity = Vector3.ProjectOnPlane(agent.velocity, Vector3.up);
        Face(velocity);
        combat.SetLocomotion(velocity.sqrMagnitude > 0.025f, false);
    }

    private void StopReturningHome()
    {
        if (!returningHome)
            return;

        returningHome = false;
        agent.enabled = false;
        agent.speed = combatSpeed;
        agent.stoppingDistance = combatStoppingDistance;
        combat.SetLocomotion(false, false);
    }

    private void AdvanceKick()
    {
        if (kickStopped || combat.FlyingKickHasHit || !combat.TryGetFlyingKickFrame(out float frame))
            return;

        // Keep the launch bearing as the centre of a narrow steering cone.
        // Passing the target must never turn the kick back towards them.
        Vector3 offset = Vector3.ProjectOnPlane(target.transform.position - transform.position, Vector3.up);
        if (Vector3.Dot(offset, kickAim) > 0f)
        {
            Vector3 aim = Vector3.RotateTowards(kickAim, offset.normalized, 7f * Mathf.Deg2Rad, 0f);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(aim),
                24f * Time.deltaTime);
        }
        float progress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(7f, 20f, frame));
        float step = (finalBoss ? 11f : 9f) * (progress - kickProgress);
        if (step <= 0f) return;
        kickProgress = progress;
        Vector3 forward = transform.forward;
        if (agent.Raycast(transform.position + forward * step, out var edge))
        {
            step = Mathf.Min(step, edge.distance);
            kickStopped = true;
        }
        if (MoveSafely(forward, step))
            kickStopped = true;
    }

    private void StepIntoMelee()
    {
        float step = combat.ConsumeMeleeStep();
        if (step <= 0f)
            return;

        // NavMeshAgent.Move alone does not stop at the player's capsule or temporary fog walls.
        Vector3 forward = transform.forward;
        float gap = Vector3.ProjectOnPlane(target.transform.position - transform.position, Vector3.up).magnitude;
        step = Mathf.Min(step, gap - 0.7f);
        MoveSafely(forward, step);
    }

    private bool MoveSafely(Vector3 forward, float step)
    {
        if (step <= 0f)
            return false;
        Vector3 origin = transform.position + Vector3.up * (0.9f - agent.baseOffset);
        bool blocked = Physics.SphereCast(origin, agent.radius, forward, out var hit, step + 0.02f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (blocked)
            step = Mathf.Min(step, hit.distance - 0.02f);
        if (step > 0f)
            agent.Move(forward * step);
        return blocked;
    }

    private void StopMoving()
    {
        if (agent.isOnNavMesh)
        {
            if (!agent.isStopped) agent.velocity = Vector3.zero;
            agent.isStopped = true;
        }
        combat.SetLocomotion(false, false);
    }

    private void Face(Vector3 direction)
    {
        if (direction.sqrMagnitude <= 0.0001f)
            return;

        transform.rotation = Quaternion.RotateTowards(transform.rotation,
            Quaternion.LookRotation(direction), agent.angularSpeed * Time.deltaTime);
    }
}
