using Unity.Cinemachine;
using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(50)]
public sealed class PlayerSpearReturn : MonoBehaviour
{
    private const float ThrowAnimationSpeed = 0.72f;
    private const float CameraPullback = 0.65f;
    private const float CameraPullbackTime = 0.22f;
    private const float CameraReturnTime = 0.32f;
    private static readonly Vector3 GripOffset = new(0f, 0.065f, 0.026f);
    private static readonly Quaternion GripRotation = Quaternion.LookRotation(Vector3.left, Vector3.up);

    private PlayerMovement movement;
    private CharacterCombat combat;
    private CinemachineThirdPersonFollow follow;
    private SpearProjectile heldSpear;
    private CharacterCombat thrower;
    private Collider throwerBody;
    private float cameraOffset;
    private float cameraVelocity;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        combat = GetComponent<CharacterCombat>();
    }

    internal void TryCatch(SpearProjectile spear, CharacterCombat originalThrower)
    {
        if (heldSpear != null || originalThrower == null || originalThrower.IsDefeated ||
            !movement.isActiveAndEnabled || movement.CameraTarget == null ||
            combat.ModelTransform == null || !combat.ModelTransform.TryGetComponent(out Animator animator) || !animator.isHuman)
            return;

        Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        if (hand == null || !combat.TryRangedAttack(movement.AttackDuration, ThrowAnimationSpeed, returnFromParry: true))
            return;

        spear.Hold(hand, GripOffset, GripRotation);
        heldSpear = spear;
        thrower = originalThrower;
        throwerBody = null;
        foreach (Collider shape in thrower.GetComponentsInChildren<Collider>())
        {
            if (!shape.enabled || shape.isTrigger)
                continue;

            throwerBody = shape;
            break;
        }
        FaceThrower(ThrowerAimPoint);
        if (follow == null)
            FindFollowCamera();
    }

    private void LateUpdate()
    {
        if (Time.timeScale <= 0f)
            return;

        UpdateThrow();
        UpdateCamera();
    }

    private void UpdateThrow()
    {
        if (heldSpear == null)
            return;

        if (!movement.isActiveAndEnabled || !combat.IsRangedAttacking || !combat.CanAct ||
            thrower == null || !thrower.isActiveAndEnabled || thrower.IsDefeated)
        {
            CancelCatch();
            return;
        }

        Vector3 aimPoint = ThrowerAimPoint;
        FaceThrower(aimPoint);
        if (!combat.IsRangedAttackAtReleaseFrame())
            return;

        Vector3 direction = aimPoint - heldSpear.transform.position;
        heldSpear.ThrowBack(combat, direction.sqrMagnitude > 0.0001f ? direction : transform.forward);
        ClearCatch();
    }

    private Vector3 ThrowerAimPoint => throwerBody != null && throwerBody.enabled && throwerBody.gameObject.activeInHierarchy
        ? throwerBody.bounds.center
        : thrower.transform.position + Vector3.up;

    private void FaceThrower(Vector3 aimPoint)
    {
        Vector3 forward = Vector3.ProjectOnPlane(aimPoint - transform.position, Vector3.up);
        if (forward.sqrMagnitude > 0.0001f)
            movement.FaceForCutscene(forward);
    }

    private void FindFollowCamera()
    {
        foreach (var camera in FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
        {
            if (camera.Follow == movement.CameraTarget && camera.TryGetComponent(out follow))
                return;
        }
    }

    private void UpdateCamera()
    {
        if (follow == null)
            return;

        float targetOffset = heldSpear != null ? CameraPullback : 0f;
        float duration = heldSpear != null ? CameraPullbackTime : CameraReturnTime;
        float nextOffset = Mathf.SmoothDamp(cameraOffset, targetOffset, ref cameraVelocity, duration);
        if (targetOffset == 0f && nextOffset < 0.001f)
            nextOffset = 0f;

        follow.CameraDistance += nextOffset - cameraOffset;
        cameraOffset = nextOffset;
    }

    internal void CancelCatch()
    {
        if (heldSpear == null)
            return;

        heldSpear.Despawn();
        ClearCatch();
        if (combat.IsRangedAttacking)
            combat.CancelActions();
    }

    private void ClearCatch()
    {
        heldSpear = null;
        thrower = null;
        throwerBody = null;
    }

    private void OnDisable()
    {
        CancelCatch();
        if (follow != null)
            follow.CameraDistance -= cameraOffset;
        cameraOffset = 0f;
        cameraVelocity = 0f;
    }
}
