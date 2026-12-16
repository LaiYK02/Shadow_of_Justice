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

    [SerializeField] private CharacterCombat combat;
    [SerializeField] private DialogueManager dialogueManager;
    [SerializeField] private Canvas healthDisplay;
    [SerializeField] private CombatArena arena;
    [SerializeField, Min(0.1f)] private float attackRange = 1f;
    [SerializeField, Min(0.1f)] private float attackDuration = 1f;
    [SerializeField, Min(0f)] private float attackCooldown = 0.65f;

    private NavMeshAgent agent;
    private EnemySpearAttack spearAttack;
    private CharacterCombat target;
    private Vector3 homePosition;
    private Quaternion homeRotation;
    private float combatSpeed;
    private float combatStoppingDistance;
    private bool returningHome;
    private float nextRepathTime;
    private float nextAttackTime;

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
        if (arena != null)
            arena.Open(target.transform, transform.position);
        nextRepathTime = Time.time;
        nextAttackTime = Time.time;
        if (healthDisplay != null)
            healthDisplay.enabled = true;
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
        if (healthDisplay != null)
            healthDisplay.enabled = !inDialogue;

        if (inDialogue)
            combat.CancelActions();
        if (inDialogue || !agent.isOnNavMesh || !combat.CanAct || combat.IsAttacking)
        {
            StopMoving();
            if (!inDialogue && agent.isOnNavMesh && combat.IsAttacking)
                StepIntoMelee();
            return;
        }

        Vector3 targetOffset = target.transform.position - transform.position;
        float heightDifference = Mathf.Abs(targetOffset.y + agent.baseOffset);
        targetOffset.y = 0f;
        if (targetOffset.sqrMagnitude <= attackRange * attackRange && heightDifference <= attackRange)
        {
            StopMoving();
            Face(targetOffset);
            if (Time.time >= nextAttackTime &&
                Vector3.Angle(transform.forward, targetOffset) <= AttackFacingTolerance &&
                combat.TryAttack(attackDuration))
                nextAttackTime = Time.time + attackDuration + attackCooldown;
            return;
        }

        if (spearAttack != null && spearAttack.CanThrowAt(target))
        {
            StopMoving();
            Face(targetOffset);
            if (Vector3.Angle(transform.forward, targetOffset) <= AttackFacingTolerance)
                spearAttack.TryStartThrow(target, attackDuration);
            return;
        }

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
            Face(velocity);
        combat.SetLocomotion(moving, moving);
    }

    private void LateUpdate()
    {
        if (healthDisplay != null && healthDisplay.enabled && healthDisplay.worldCamera != null)
            healthDisplay.transform.rotation = healthDisplay.worldCamera.transform.rotation;
    }

    private void OnDisable() => EndFight();

    internal void EndFight()
    {
        if (arena != null)
            arena.Close();
        target = null;
        StopReturningHome();
        if (agent != null && agent.enabled)
        {
            agent.enabled = false;
            if (combat != null)
                combat.CancelActions();
            spearAttack?.ResetAttack();
        }
        if (healthDisplay != null)
            healthDisplay.enabled = false;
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

    private void StepIntoMelee()
    {
        float step = combat.ConsumeMeleeStep();
        if (step <= 0f)
            return;

        // NavMeshAgent.Move alone does not stop at the player's capsule or temporary fog walls.
        Vector3 forward = transform.forward;
        float gap = Vector3.ProjectOnPlane(target.transform.position - transform.position, Vector3.up).magnitude;
        step = Mathf.Min(step, gap - 0.7f);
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
            agent.isStopped = true;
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
