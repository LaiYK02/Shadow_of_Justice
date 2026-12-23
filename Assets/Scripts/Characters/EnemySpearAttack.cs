using UnityEngine;

[DisallowMultipleComponent]
public sealed class EnemySpearAttack : MonoBehaviour
{
    private const float ThrowCooldown = 5f;
    private const float ReturnToBackDelay = 4f;
    private const float FinalSpearSpeed = .8f;
    private const float FinalSpearDamage = 30f;

    [SerializeField] private Transform backSocket;
    [SerializeField] private Transform rightHandSocket;
    [SerializeField] private GameObject carriedSpear;
    [SerializeField] private SpearProjectile projectilePrefab;
    [SerializeField, Min(1f)] private float throwDamage = 15f;
    [SerializeField, Min(1f)] private float throwRange = 18f;
    [SerializeField, Range(0.1f, 1f)] private float throwingAnimationSpeed = 0.72f;

    private CharacterCombat combat;
    private CharacterCombat throwTarget;
    private readonly SpearProjectile[] projectiles = new SpearProjectile[3];
    private EnemyCombatController controller;
    private int throwsRemaining;
    private int released;
    private float repeatAt;
    private float throwDuration;
    internal bool VolleyCommitted => released > 0;
    private float nextThrowTime;
    private bool middleRange;
    internal bool Ready => isActiveAndEnabled && Time.time >= nextThrowTime;
    private float spearReturnTime;

    private void Awake()
    {
        combat = GetComponentInParent<CharacterCombat>();
        controller = combat.GetComponent<EnemyCombatController>();
        if (combat.transform != transform)
        {
            // The boss carries a separate rig. Keep the prefab's local grip offsets.
            foreach (var bone in combat.GetComponentInChildren<Animator>(true).GetComponentsInChildren<Transform>(true))
            {
                if (bone.name == "Chest") backSocket.SetParent(bone, false);
                if (bone.name == "Hand.R") rightHandSocket.SetParent(bone, false);
            }
        }
    }

    private bool InThrowRange(CharacterCombat target, bool allowMiddle)
    {
        // Use the same ground distance as the kick, independent of socket animation.
        Vector3 offset = target.transform.position - transform.position;
        offset.y = 0f;
        float minRange = allowMiddle ? 2.5f : controller.KickMaxRange;
        return offset.sqrMagnitude > minRange * minRange && offset.sqrMagnitude <= throwRange * throwRange;
    }

    internal bool CanThrowAt(CharacterCombat target, bool allowMiddle)
    {
        if (!Ready || !carriedSpear ||
            !rightHandSocket || !backSocket || !projectilePrefab)
            return false;

        if (!InThrowRange(target, allowMiddle))
            return false;

        Vector3 direction = AimPoint(target) - backSocket.position;
        foreach (RaycastHit hit in Physics.RaycastAll(backSocket.position, direction.normalized,
                     direction.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (!hit.transform.IsChildOf(combat.transform) && !hit.transform.IsChildOf(target.transform))
                return false;

        return true;
    }

    internal bool TryStartThrow(CharacterCombat target, float attackDuration, int count, bool allowMiddle)
    {
        if (!combat.TryRangedAttack(attackDuration, throwingAnimationSpeed))
            return false;

        throwTarget = target;
        middleRange = allowMiddle;
        released = 0;
        throwsRemaining = count;
        throwDuration = attackDuration / throwingAnimationSpeed;
        repeatAt = 0f;
        AttachSpear(rightHandSocket);
        return true;
    }

    private void LateUpdate()
    {
        if (Time.timeScale <= 0f)
            return;

        if (throwTarget != null)
        {
            if (!combat.IsRangedAttacking || throwTarget.IsDead || (!VolleyCommitted && !InThrowRange(throwTarget, middleRange)))
                CancelWindup();
            else if (repeatAt > 0f)
            {
                if (Time.time >= repeatAt)
                {
                    repeatAt = 0f;
                    AttachSpear(rightHandSocket);
                    float rate = released == 2 ? FinalSpearSpeed : 1f;
                    combat.RepeatSpearThrow(throwDuration / rate, throwingAnimationSpeed * rate);
                }
            }
            else if (combat.IsRangedAttackAtReleaseFrame())
                ReleaseSpear();
        }

        if (spearReturnTime > 0f && Time.time >= spearReturnTime)
        {
            spearReturnTime = 0f;
            AttachSpear(backSocket);
        }
    }

    private void ReleaseSpear()
    {
        Vector3 origin = rightHandSocket.position;
        Vector3 direction = AimPoint(throwTarget) - origin;
        Quaternion rotation = direction.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(direction)
            : transform.rotation;
        var projectile = Instantiate(projectilePrefab, origin, rotation);
        projectiles[released++] = projectile;
        // Only the last spear of a volley (or a single throw) can stun.
        bool finisher = released == 3;
        projectile.Launch(combat, throwTarget, finisher ? FinalSpearDamage : throwDamage,
            canStun: throwsRemaining == 1, speedScale: finisher ? FinalSpearSpeed : 1f);
        carriedSpear.SetActive(false);
        controller.OnSpearReleased();
        nextThrowTime = Time.time + ThrowCooldown;
        spearReturnTime = Time.time + ReturnToBackDelay;
        if (--throwsRemaining == 0)
            throwTarget = null;
        else
            repeatAt = Time.time + .22f;
    }

    internal void CancelWindup()
    {
        throwTarget = null;
        repeatAt = 0f;
        throwsRemaining = 0;
        if (!VolleyCommitted)
            AttachSpear(backSocket);
    }

    private static Vector3 AimPoint(CharacterCombat target) => target.TryGetComponent(out CharacterController body)
        ? body.bounds.center
        : target.transform.position + Vector3.up;

    internal void ResetAttack()
    {
        throwTarget = null;
        nextThrowTime = 0f;
        spearReturnTime = 0f;
        for (int i = 0; i < projectiles.Length; i++)
        {
            var projectile = projectiles[i];
            if (projectile != null && projectile.IsEnemySpearOf(combat))
                projectile.Despawn();
            projectiles[i] = null;
        }
        released = throwsRemaining = 0;
        repeatAt = 0f;
        AttachSpear(backSocket);
    }

    private void OnDisable() => ResetAttack();

    private void AttachSpear(Transform socket)
    {
        if (!carriedSpear || !socket)
            return;

        carriedSpear.transform.SetParent(socket, false);
        carriedSpear.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        carriedSpear.SetActive(true);
    }
}
