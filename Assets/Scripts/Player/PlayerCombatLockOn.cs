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

    internal bool IsLocked => target != null && targetBody != null;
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

        if (IsLocked && !CanLock(target, targetBody))
            ReleaseTarget();
    }

    internal void ReleaseTarget()
    {
        target = null;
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
            float alignment = Vector3.Dot(cameraForward, (point - cameraPosition).normalized);
            float distance = (point - transform.position).sqrMagnitude;
            if (alignment < bestAlignment || (alignment == bestAlignment && distance >= bestDistance))
                continue;

            target = enemy;
            targetBody = body;
            bestAlignment = alignment;
            bestDistance = distance;
        }
    }

    private bool CanLock(EnemyCombatController enemy, Collider body) =>
        IsTargetable(enemy) && CanLockBody(enemy, body);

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
        return (point - transform.position).sqrMagnitude <= maximumRange * maximumRange &&
            IsInView(playerCamera.WorldToViewportPoint(point)) && HasLineOfSight(enemy.transform, point);
    }

    private bool HasLineOfSight(Transform enemy, Vector3 point)
    {
        Vector3 origin = playerCamera.transform.position;
        Vector3 offset = point - origin;
        int count = Physics.RaycastNonAlloc(origin, offset.normalized, rayHits, offset.magnitude,
            obstructionLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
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
        if (!IsInView(viewport))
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
