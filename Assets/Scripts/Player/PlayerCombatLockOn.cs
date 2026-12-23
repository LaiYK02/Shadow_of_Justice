using System.Linq;
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterCombat))]
[DefaultExecutionOrder(110)]
public sealed class PlayerCombatLockOn : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private Canvas markerPrefab;
    [SerializeField, Min(0f)] private float markerHeightOffset = 0.24f;
    [SerializeField, Min(1f)] private float maximumRange = 15f;
    [SerializeField] private LayerMask obstructionLayers = ~0;

    private readonly RaycastHit[] rayHits = new RaycastHit[16];
    private CharacterCombat player;
    private EnemyCombatController target;
    private Collider targetBody;
    private Canvas marker;
    private float blockedTime;

    internal bool IsLocked => target != null && targetBody != null;
    internal bool IsCombatLock => IsLocked && target.IsFightingAgainst(player);
    internal Vector3 AimPoint => targetBody.bounds.center;

    private void Awake() => player = GetComponent<CharacterCombat>();

    internal void UpdateTarget()
    {
        if (playerCamera == null || !playerCamera.isActiveAndEnabled)
        {
            ReleaseTarget();
            return;
        }

        if (TogglePressed())
        {
            if (IsLocked)
                ReleaseTarget();
            else
                AcquireTarget();
        }

        ValidateTarget();
    }

    internal void ValidateTarget()
    {
        if (!IsLocked)
            return;
        if (!IsTargetable(target) || !CanLockBody(target, targetBody))
        {
            ReleaseTarget();
            return;
        }

        // The camera can temporarily lose sight during a roll or a close pass.
        if (IsCombatLock)
        {
            blockedTime = ClearPath(transform.position + Vector3.up, AimPoint, target.transform)
                ? 0f : blockedTime + Time.deltaTime;
            if (blockedTime > .6f)
                ReleaseTarget();
        }
    }

    internal void ReleaseTarget()
    {
        target = null;
        blockedTime = 0;
        targetBody = null;
        if (marker != null)
            marker.gameObject.SetActive(false);
    }

    private void AcquireTarget()
    {
        float bestAlignment = -1f;
        float bestDistance = float.PositiveInfinity;
        Vector3 cameraPosition = playerCamera.transform.position;
        Vector3 cameraForward = playerCamera.transform.forward;
        foreach (var enemy in FindObjectsByType<EnemyCombatController>(FindObjectsSortMode.None))
        {
            if (!IsTargetable(enemy))
                continue;

            var body = enemy.GetComponentsInChildren<Collider>()
                .FirstOrDefault(collider => collider.enabled && !collider.isTrigger);
            if (!CanLockBody(enemy, body))
                continue;

            Vector3 point = body.bounds.center;
            // Distance limits acquisition only. Keep tracking a retreating opponent.
            float distance = (point - transform.position).sqrMagnitude;
            if (distance > maximumRange * maximumRange)
                continue;
            float alignment = Vector3.Dot(cameraForward, (point - cameraPosition).normalized);
            if (alignment < bestAlignment || (alignment == bestAlignment && distance >= bestDistance))
                continue;

            target = enemy;
            targetBody = body;
            bestAlignment = alignment;
            bestDistance = distance;
        }
    }

    private bool IsTargetable(EnemyCombatController enemy)
    {
        CharacterCombat combat = enemy.Combat;
        return enemy.isActiveAndEnabled && combat != null && combat.isActiveAndEnabled &&
            !combat.IsDefeated && combat.ModelTransform != null &&
            combat.ModelTransform.gameObject.activeInHierarchy && player.AttackHitbox != null &&
            (player.AttackHitbox.CanCatchSuspect(combat) || (combat.IsDamageable && enemy.IsFightingAgainst(player)));
    }

    private bool CanLockBody(EnemyCombatController enemy, Collider body)
    {
        if (body == null || !body.enabled || !body.gameObject.activeInHierarchy ||
            !player.AttackHitbox.CanHitTarget(enemy.Combat, body))
            return false;

        Vector3 point = body.bounds.center;
        if (enemy.IsFightingAgainst(player))
            return enemy == target || ClearPath(transform.position + Vector3.up, point, enemy.transform);
        return IsInView(playerCamera.WorldToViewportPoint(point)) &&
            ClearPath(playerCamera.transform.position, point, enemy.transform);
    }

    internal bool ClearView(Vector3 position) =>
        ClearPath(transform.position + Vector3.up, position, IsLocked ? target.transform : transform, .55f) &&
        ClearPath(transform.position + Vector3.up, position, IsLocked ? target.transform : transform) &&
        (!IsLocked || ClearPath(AimPoint, position, target.transform));

    private bool ClearPath(Vector3 origin, Vector3 point, Transform enemy, float radius = 0f)
    {
        Vector3 offset = point - origin;
        int count = radius > 0f
            ? Physics.SphereCastNonAlloc(origin, radius, offset.normalized, rayHits, offset.magnitude,
                obstructionLayers, QueryTriggerInteraction.Ignore)
            : Physics.RaycastNonAlloc(origin, offset.normalized, rayHits, offset.magnitude,
                obstructionLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            // A wide probe can start touching the wall behind the player.
            // The separate centre ray still rejects paths through that wall.
            if (radius > 0f && rayHits[i].distance == 0f)
                continue;
            Transform hit = rayHits[i].transform;
            if (!hit.IsChildOf(transform) && !hit.IsChildOf(enemy))
                return false;
        }

        return count < rayHits.Length;
    }

    private static bool IsInView(Vector3 viewport) =>
        viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;

    private void LateUpdate()
    {
        if (!IsLocked)
        {
            if (marker != null && marker.gameObject.activeSelf)
                ReleaseTarget();
            return;
        }

        if (markerPrefab == null)
            return;

        Vector3 viewport = playerCamera.WorldToViewportPoint(AimPoint);
        if (!IsInView(viewport) || (IsCombatLock && !ClearPath(playerCamera.transform.position, AimPoint, target.transform)))
        {
            if (marker != null)
                marker.gameObject.SetActive(false);
            return;
        }

        if (marker == null)
        {
            marker = Instantiate(markerPrefab);
            marker.worldCamera = playerCamera;
        }

        // Raise the dot above the body center while keeping its on-screen size consistent.
        Vector3 point = AimPoint + Vector3.up * markerHeightOffset;
        Vector3 pixel = playerCamera.WorldToScreenPoint(point);
        Vector3 neighbor = playerCamera.ScreenToWorldPoint(pixel + Vector3.right);
        marker.transform.SetPositionAndRotation(point, playerCamera.transform.rotation);
        marker.transform.localScale = Vector3.one * Vector3.Distance(point, neighbor);
        marker.gameObject.SetActive(true);
    }

    private void OnDisable() => ReleaseTarget();

    private void OnDestroy()
    {
        if (marker != null)
            Destroy(marker.gameObject);
    }

    private static bool TogglePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
            return Mouse.current.middleButton.wasPressedThisFrame;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButtonDown(2);
#else
        return false;
#endif
    }
}
