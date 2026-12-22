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
    internal const float KickMaxRange = 6f;
    private const float KickCooldown = 5f;
    private const float MeleeCost = 22f;
    private const float KickCost = 34f;
    private const float SpearCost = 30f;
    private const float DodgeCost = 26f;
    private const float SprintCostPerSecond = 4f;
    private const float DodgeCooldown = 3f;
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
    private Vector3 kickOffset;
    private float kickProgress;
    private bool usesFlyingKick;

    internal void ConfigureCombat(float capacity, float regen, bool kick = false, bool dodge = false)
    {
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
            combat.IsAttacking || !combat.CanAct || !agent.isOnNavMesh ||
            (dialogueManager && dialogueManager.IsPlaying))
            return false;
        if (intent == Intent.Dodge)
            return Time.time - dodgeStarted < .52f;
        if ((intent != Intent.Idle && intent != Intent.Walk) || Recovering ||
            Time.time >= nextAttackTime || Time.time < nextDodgeTime || Energy < DodgeCost ||
            !animator || !animator.HasState(0, DodgeState))
            return false;

        static bool IsRestPose(AnimatorStateInfo state) => state.IsName("Idle") || state.IsName("Walking");
        if (!IsRestPose(animator.GetCurrentAnimatorStateInfo(0)) ||
            (animator.IsInTransition(0) && !IsRestPose(animator.GetNextAnimatorStateInfo(0))))
            return false;

        intent = Intent.Dodge;
        dodgeStarted = Time.time;
        nextDodgeTime = dodgeStarted + DodgeCooldown;
        Spend(DodgeCost);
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

        target = opponent;
        combat.LandedCharacterHit += OnLandedHit;
        retreatEndsAt = 0f;
        if (arena != null)
            arena.Open(target.transform, transform.position);
        nextRepathTime = Time.time;
        Energy = MaxEnergy;
        Recovering = false;
        intent = Intent.Idle;
        nextDodgeTime = Time.time;
        nextAttackTime = Time.time + (usesPerfectDodge ? .75f : 0f);
        strafeSide = 1f;
        nextKickTime = Time.time;
        kickOffset = Vector3.zero;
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
        if (kickOffset != Vector3.zero)
        {
            kickOffset = Vector3.zero;
            nextAttackTime = Time.time + attackCooldown;
            strafeSide = Random.value < .5f ? -1f : 1f;
        }
        if (Recovering)
        {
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
        if (targetOffset.sqrMagnitude <= attackRange * attackRange && heightDifference <= attackRange)
        {
            StopMoving();
            Face(targetOffset);
            if (Vector3.Angle(transform.forward, targetOffset) <= AttackFacingTolerance &&
                combat.TryAttack(attackDuration))
            {
                Spend(MeleeCost);
                swingEndsAt = Time.time + attackDuration;
                nextAttackTime = swingEndsAt + attackCooldown * Random.Range(0.7f, 1.6f);
                strafeSide = Random.value < 0.5f ? -1f : 1f;
                retreatEndsAt = 0f;
            }
            return;
        }

        // Close the gap normally while the kick is cooling down or the lane is blocked.
        if (usesFlyingKick && Time.time >= nextKickTime && heightDifference <= attackRange &&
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
                // Snapshot the whole displacement once. Never aim again in flight.
                kickOffset = targetOffset;
                transform.rotation = Quaternion.LookRotation(kickOffset);
                kickProgress = 0f;
                nextKickTime = Time.time + KickCooldown;
                nextRepathTime = Time.time;
                agent.ResetPath();
                return;
            }
        }

        if (spearAttack != null && spearAttack.CanThrowAt(target))
        {
            StopMoving();
            Face(targetOffset);
            if (Vector3.Angle(transform.forward, targetOffset) <= AttackFacingTolerance &&
                spearAttack.TryStartThrow(target, attackDuration))
                Spend(SpearCost);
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
            Face(velocity);
        }
        combat.SetLocomotion(moving, moving);
    }

    private void OnLandedHit(bool flyingKick)
    {
        if (!combat.IsAttacking || combat.IsRangedAttacking || flyingKick ||
            Random.value >= RetreatChanceOnHit)
            return;

        // Start the backstep after the swing finishes, then circle for the remaining pause.
        retreatEndsAt = swingEndsAt + RetreatDuration;
        nextAttackTime += RetreatDuration;
    }

    private void Reposition(Vector3 toPlayer)
    {
        agent.isStopped = true;
        nextRepathTime = Time.time;
        Face(toPlayer);
        Vector3 forward = toPlayer.normalized;
        Vector3 side = Vector3.Cross(Vector3.up, forward) * strafeSide;
        bool moved = Time.time < retreatEndsAt && toPlayer.sqrMagnitude < 4f && TryWalk(-forward);
        if (!moved)
        {
            retreatEndsAt = 0f;
            moved = TryWalk(side);
            if (!moved && TryWalk(-side))
            {
                strafeSide = -strafeSide;
                moved = true;
            }
        }
        combat.SetLocomotion(moved, false);
    }

    private bool TryWalk(Vector3 direction)
    {
        if (direction.sqrMagnitude < 0.001f) return false;
        float step = WalkSpeed * Time.deltaTime;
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
        if (fightHUD != null && (IsFighting || fightHUD.ShowingFinalHit))
            fightHUD.Refresh(dialogueManager == null || !dialogueManager.IsPlaying);
    }

    private void OnDisable() => EndFight();

    internal void EndFight()
    {
        if (combat != null && !ReferenceEquals(target, null))
        {
            combat.LandedCharacterHit -= OnLandedHit;
            if (fightHUD != null)
                combat.DamagedByPlayer -= fightHUD.ShowDamage;
        }
        if (arena != null)
            arena.Close();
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
        if (combat.FlyingKickHasHit || !combat.TryGetFlyingKickFrame(out float frame))
            return;

        // Reach the aim point by the end of the active hit frames (10–20).
        float progress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 20f, frame));
        MoveSafely(kickOffset.normalized, kickOffset.magnitude * (progress - kickProgress));
        kickProgress = progress;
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

    private void MoveSafely(Vector3 forward, float step)
    {
        if (step <= 0f)
            return;
        Vector3 origin = transform.position + Vector3.up * (0.9f - agent.baseOffset);
        if (Physics.SphereCast(origin, agent.radius, forward, out var hit, step + 0.02f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            step = Mathf.Min(step, hit.distance - 0.02f);
        if (step > 0f)
            agent.Move(forward * step);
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
