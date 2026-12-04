
using UnityEngine;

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

        if (combatLock != null && combatLock.IsLocked)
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
