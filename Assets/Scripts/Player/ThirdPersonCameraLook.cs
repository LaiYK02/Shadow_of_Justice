
using UnityEngine;
using Unity.Cinemachine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class ThirdPersonCameraLook : MonoBehaviour
{
    private const float LockTurnSpeed = 420f;
    [Header("References")]
    [SerializeField] private Transform cameraTarget;
    [SerializeField] private DialogueManager dialogueManager;

    [Header("Mouse Settings")]
    [SerializeField, Min(0f)] private float sensitivity = 0.12f;
    [SerializeField] private float minimumPitch = -30f;
    [SerializeField] private float maximumPitch = 65f;
    [SerializeField] private bool invertY;

    private float yaw;
    private float pitch;
    private bool controlsUnlocked;
    private PlayerCombatLockOn combatLock;
    private CinemachineThirdPersonFollow follow;
    private CombatCameraAim combatAim;
    private float extraDistance, yawVelocity, pitchVelocity;
    private Vector3 shoulderShift;
    private Vector3 appliedView;

    private void FindFollowCamera()
    {
        if (follow) return;
        foreach (var cam in FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
            if (cam.Follow == cameraTarget && cam.TryGetComponent(out follow))
            {
                appliedView = Vector3.zero;
                break;
            }
    }

    private void ApplyView(Vector3 view)
    {
        if (appliedView == view) return;
        FindFollowCamera();
        if (!follow) return;
        var delta = view - appliedView;
        follow.ShoulderOffset += new Vector3(delta.x, delta.y, 0);
        follow.CameraDistance += delta.z;
        appliedView = view;
    }

    private Vector3 normalDamping;
    private bool framing;

    private void Awake() => combatLock = GetComponent<PlayerCombatLockOn>();

    internal void ResetAfterRespawn(Quaternion facing)
    {
        if (cameraTarget == null)
            return;

        yaw = facing.eulerAngles.y;
        pitch = Mathf.Clamp(18f, minimumPitch, maximumPitch);
        cameraTarget.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    private void Start()
    {
        if (cameraTarget == null)
        {
            Debug.LogError(
                "ThirdPersonCameraLook: Camera Target is missing."
            );
            enabled = false;
            return;
        }

        if (GameSettingsService.Instance) ApplyView(GameSettingsService.Instance.CameraOffset);

        // Preserve the target's starting orientation.
        // Keep camera yaw in world space so turning the player root does not
        // rotate the camera with the character.
        Vector3 angles = cameraTarget.eulerAngles;

        yaw = angles.y;
        pitch = angles.x;

        if (pitch > 180f)
            pitch -= 360f;

        pitch = Mathf.Clamp(pitch, minimumPitch, maximumPitch);

        controlsUnlocked = dialogueManager == null || !dialogueManager.HasOpeningDialogue ||
            (gameObject.scene.name == nameof(District.CentralDistrict) && DistrictTravelSession.SkipCentralIntroduction);
        SetCursorState(true);
    }

    private void OnEnable()
    {
        if (dialogueManager == null)
            return;

        dialogueManager.DialogueStarted += HandleDialogueStarted;
        dialogueManager.DialogueEnded += HandleDialogueEnded;
    }

    private void OnDisable()
    {
        ResetFraming();
        ApplyView(Vector3.zero);
        if (dialogueManager != null)
        {
            dialogueManager.DialogueStarted -= HandleDialogueStarted;
            dialogueManager.DialogueEnded -= HandleDialogueEnded;
        }

        SetCursorState(true);
    }

    private void Update()
    {
        if (!controlsUnlocked || cameraTarget == null || (combatLock != null && combatLock.IsLocked))
            return;

        Vector2 mouseDelta = ReadMouseDelta() * Time.timeScale;

        GameSettingsService settings = GameSettingsService.Instance;
        float horizontalSensitivity = settings != null
            ? settings.MouseSensitivityX
            : sensitivity;
        float verticalSensitivity = settings != null
            ? settings.MouseSensitivityY
            : sensitivity;

        yaw += mouseDelta.x * horizontalSensitivity;

        float verticalInput = invertY
            ? mouseDelta.y
            : -mouseDelta.y;

        pitch += verticalInput * verticalSensitivity;
        pitch = Mathf.Clamp(pitch, minimumPitch, maximumPitch);
    }

    private void LateUpdate()
    {
        if (!controlsUnlocked || cameraTarget == null)
            return;

        if (GameSettingsService.Instance) ApplyView(GameSettingsService.Instance.CameraOffset);
        if (combatLock != null && combatLock.IsCombatLock)
            FrameCombat();
        else
        {
            StopTracking();
            AdjustRig(0, Vector3.zero);
        }

        if (combatLock != null && combatLock.IsLocked && !combatLock.IsCombatLock)
        {
            Vector3 direction = combatLock.AimPoint - cameraTarget.position;
            if (direction.sqrMagnitude > 0.0001f)
            {
                float horizontalDistance = new Vector2(direction.x, direction.z).magnitude;
                float targetPitch = Mathf.Clamp(Mathf.Atan2(-direction.y, horizontalDistance) * Mathf.Rad2Deg,
                    minimumPitch, maximumPitch);
                float turn = LockTurnSpeed * Time.deltaTime;
                if (horizontalDistance > 0.01f)
                    yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, turn);
                pitch = Mathf.MoveTowards(pitch, targetPitch, turn);
            }
        }

        // Rotate only the camera target, not the Player model.
        // LateUpdate applies world rotation after PlayerMovement has rotated
        // the parent, preventing the target and player from fighting each frame.
        cameraTarget.rotation =
            Quaternion.Euler(pitch, yaw, 0f);
    }

    private void FrameCombat()
    {
        if (!framing)
        {
            FindFollowCamera();
            framing = true;
            yawVelocity = pitchVelocity = 0;
            if (follow)
            {
                if (!follow.TryGetComponent(out combatAim))
                    combatAim = follow.gameObject.AddComponent<CombatCameraAim>();
                combatAim.Lock = combatLock;
                normalDamping = follow.Damping;
                follow.Damping = Vector3.Min(normalDamping, new Vector3(.05f, .25f, .06f));
            }
        }

        Vector3 delta = combatLock.AimPoint - cameraTarget.position;
        Vector3 flat = Vector3.ProjectOnPlane(delta, Vector3.up);
        float range = flat.magnitude;
        if (range < .1f || Time.deltaTime <= 0f)
            return;

        // Movement strafes about this same bearing. Never orbit to the enemy's side.
        float bearing = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
        float far = Mathf.InverseLerp(1f, 7f, range);
        float elevation = Mathf.Atan2(delta.y + .9f, range + 4f) * Mathf.Rad2Deg;
        float tilt = Mathf.Lerp(36f, 12f, far) - elevation;
        yaw = Mathf.SmoothDampAngle(yaw, bearing, ref yawVelocity, .055f, 720f);
        pitch = Mathf.SmoothDamp(pitch, Mathf.Clamp(tilt, minimumPitch, maximumPitch),
            ref pitchVelocity, .18f, 160f);
        if (follow)
        {
            Vector3 original = follow.ShoulderOffset - shoulderShift - new Vector3(appliedView.x, appliedView.y, 0);
            AdjustRig(.85f, new Vector3(0, -.12f, 0) - original);
        }
    }

    private void AdjustRig(float distance, Vector3 shift)
    {
        if (!follow || (distance == 0 && extraDistance == 0)) return;
        float blend = 1f - Mathf.Exp(-10f * Time.deltaTime);
        float next = Mathf.Lerp(extraDistance, distance, blend);
        Vector3 offset = Vector3.Lerp(shoulderShift, shift, blend);
        if (distance == 0 && next < .001f)
        {
            ResetFraming();
            return;
        }
        // Only change our contribution so the spear camera can zoom independently.
        follow.CameraDistance += next - extraDistance;
        follow.ShoulderOffset += offset - shoulderShift;
        extraDistance = next;
        shoulderShift = offset;
        combatAim.Weight = Mathf.Clamp01(next / .85f);
    }

    private void StopTracking()
    {
        if (framing && follow)
            follow.Damping = normalDamping;
        framing = false;
    }

    private void ResetFraming()
    {
        StopTracking();
        if (follow && extraDistance > 0)
        {
            follow.CameraDistance -= extraDistance;
            follow.ShoulderOffset -= shoulderShift;
        }
        extraDistance = 0;
        shoulderShift = Vector3.zero;
        if (combatAim)
            combatAim.Weight = 0;
    }

    private Vector2 ReadMouseDelta()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
            return Mouse.current.delta.ReadValue();
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        return new Vector2(
            Input.GetAxis("Mouse X"),
            Input.GetAxis("Mouse Y")
        );
#else
        return Vector2.zero;
#endif
    }

    private void HandleDialogueStarted()
    {
        ResetFraming();
        controlsUnlocked = false;
        SetCursorState(true);
    }

    private void HandleDialogueEnded()
    {
        controlsUnlocked = true;
        SetCursorState(true);
    }

    private void SetCursorState(bool locked)
    {
        Cursor.lockState = locked
            ? CursorLockMode.Locked
            : CursorLockMode.None;

        Cursor.visible = !locked;
    }
}
