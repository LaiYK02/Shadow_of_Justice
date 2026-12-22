using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterCombat))]
public sealed class EnemySpearAttack : MonoBehaviour
{
    private const float ThrowCooldown = 5f;
    private const float ReturnToBackDelay = 4f;

    [SerializeField] private Transform backSocket;
    [SerializeField] private Transform rightHandSocket;
    [SerializeField] private GameObject carriedSpear;
    [SerializeField] private SpearProjectile projectilePrefab;
    [SerializeField, Min(1f)] private float throwRange = 18f;
    [SerializeField, Range(0.1f, 1f)] private float throwingAnimationSpeed = 0.72f;

    private CharacterCombat combat;
    private CharacterCombat throwTarget;
    private SpearProjectile projectile;
    private float nextThrowTime;
    private float spearReturnTime;

    private void Awake() => combat = GetComponent<CharacterCombat>();

    private bool InThrowRange(CharacterCombat target)
    {
        // Use the same ground distance as the kick, independent of socket animation.
        Vector3 offset = target.transform.position - transform.position;
        offset.y = 0f;
        const float minRange = EnemyCombatController.KickMaxRange;
        return offset.sqrMagnitude > minRange * minRange && offset.sqrMagnitude <= throwRange * throwRange;
    }

    internal bool CanThrowAt(CharacterCombat target)
    {
        if (!isActiveAndEnabled || Time.time < nextThrowTime || !carriedSpear ||
            !rightHandSocket || !backSocket || !projectilePrefab)
            return false;

        if (!InThrowRange(target))
            return false;

        Vector3 direction = AimPoint(target) - backSocket.position;
        foreach (RaycastHit hit in Physics.RaycastAll(backSocket.position, direction.normalized,
                     direction.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (!hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(target.transform))
                return false;

        return true;
    }

    internal bool TryStartThrow(CharacterCombat target, float attackDuration)
    {
        if (!combat.TryRangedAttack(attackDuration, throwingAnimationSpeed))
            return false;

        throwTarget = target;
        AttachSpear(rightHandSocket);
        return true;
    }

    private void LateUpdate()
    {
        if (Time.timeScale <= 0f)
            return;

        if (throwTarget != null)
        {
            if (!combat.IsRangedAttacking || throwTarget.IsDead || !InThrowRange(throwTarget))
            {
                throwTarget = null;
                AttachSpear(backSocket);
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
        projectile = Instantiate(projectilePrefab, origin, rotation);
        projectile.Launch(combat, throwTarget);
        throwTarget = null;
        carriedSpear.SetActive(false);
        nextThrowTime = Time.time + ThrowCooldown;
        spearReturnTime = Time.time + ReturnToBackDelay;
    }

    private static Vector3 AimPoint(CharacterCombat target) => target.TryGetComponent(out CharacterController body)
        ? body.bounds.center
        : target.transform.position + Vector3.up;

    internal void ResetAttack()
    {
        throwTarget = null;
        nextThrowTime = 0f;
        spearReturnTime = 0f;
        if (projectile != null && projectile.IsEnemySpearOf(combat))
            projectile.Despawn();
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
