using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterCombat), typeof(CharacterController), typeof(PlayerMovement))]
public sealed class PlayerRespawnSequence : MonoBehaviour
{
    [SerializeField] private PlayerRecoveryOverlay overlay;
    [SerializeField] private PlayerHUDController hud;
    [SerializeField] private TutorialPanelController tutorial;
    [SerializeField] private CinemachineBrain brain;
    [SerializeField] private CinemachineCamera followCamera;
    [SerializeField] private CinemachineVirtualCameraBase respawnCamera;
    [SerializeField] private CinemachineCamera landingCamera;
    [SerializeField] private Transform walkStart;
    [SerializeField] private Transform walkEnd;
    [SerializeField] private MissionEndingSequence firstMission;
    [SerializeField] private MissingVanMission missingVanMission;

    private const int RespawnCost = 50;
    private const float SlowSpeed = 0.22f;
    private const float DeathRevealTime = 0.35f;
    private const float DeathHoldTime = 1.8f;
    private const float FadeTime = 0.7f;
    private const float WalkSpeed = 1.9f;
    private const float SkyDescentTime = 1.8f;
    private const float WalkStartDelay = 2f;
    private const float CameraBlendTime = 3f;

    private CharacterCombat player;
    private CharacterController controller;
    private PlayerMovement movement;
    private PlayerInteractionManager interaction;
    private ThirdPersonCameraLook look;
    private bool playing;
    private bool movementWasEnabled;
    private bool interactionWasEnabled;
    private bool lookWasEnabled;
    private bool controllerWasEnabled;
    private bool damageWasEnabled;
    private bool cameraIgnoredTimeScale;
    private float previousTimeScale;
    private float previousFixedStep;
    private int cameraOverride = -1;

    private void Awake()
    {
        player = GetComponent<CharacterCombat>();
        controller = GetComponent<CharacterController>();
        movement = GetComponent<PlayerMovement>();
        interaction = GetComponent<PlayerInteractionManager>();
        look = GetComponent<ThirdPersonCameraLook>();
    }

    private void OnEnable() => player.Died += BeginRespawn;

    private void OnDisable()
    {
        player.Died -= BeginRespawn;
        StopAllCoroutines();
        RestoreGameplay();
    }

    private void BeginRespawn()
    {
        if (playing)
            return;

        LockGameplay();
        StartCoroutine(PlayRespawn());
    }

    private IEnumerator PlayRespawn()
    {
        for (float elapsed = 0f; elapsed < DeathRevealTime; elapsed += Time.unscaledDeltaTime)
        {
            overlay.ShowDeath(Mathf.Clamp01(elapsed / DeathRevealTime));
            yield return null;
        }
        overlay.ShowDeath(1f);
        yield return new WaitForSecondsRealtime(DeathHoldTime);
        yield return FadeToBlack();
        overlay.ShowDeath(0f);
        Time.timeScale = previousTimeScale;
        Time.fixedDeltaTime = previousFixedStep;

        firstMission?.RetryAfterPlayerDeath();
        missingVanMission?.RetryAfterPlayerDeath();
        hud.AddRewards(-RespawnCost, 0);
        PositionAtRecoveryPoint();
        respawnCamera.enabled = true;
        SetCamera(null, respawnCamera, 1f);
        yield return null;
        yield return RevealRecovery();
        RestoreGameplay();
    }

    private void LockGameplay()
    {
        playing = true;
        previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        previousFixedStep = Time.fixedDeltaTime;
        cameraIgnoredTimeScale = brain.IgnoreTimeScale;
        movementWasEnabled = movement.enabled;
        interactionWasEnabled = interaction.enabled;
        lookWasEnabled = look.enabled;
        controllerWasEnabled = controller.enabled;
        damageWasEnabled = player.IsDamageable;

        movement.enabled = false;
        interaction.enabled = false;
        look.enabled = false;
        player.SetDamageable(false);
        hud.SetRespawnActive(true);
        if (tutorial != null)
            tutorial.SetRespawnActive(true);
        overlay.StopHealingEffect();
        brain.IgnoreTimeScale = false;
        Time.timeScale = previousTimeScale * SlowSpeed;
        Time.fixedDeltaTime = previousFixedStep * SlowSpeed;
    }

    private void PositionAtRecoveryPoint()
    {
        controller.enabled = false;
        Transform target = followCamera.Follow;
        Vector3 targetBefore = target != null ? target.position : Vector3.zero;
        transform.SetPositionAndRotation(walkStart.position, walkStart.rotation);
        look.ResetAfterRespawn(landingCamera != null ? landingCamera.transform.rotation : walkEnd.rotation);
        if (target != null)
            CinemachineCore.OnTargetObjectWarped(target, target.position - targetBefore);
        movement.ResetFallSpeed();
        player.ResetForRecovery();
    }

    private IEnumerator WalkOut()
    {
        Vector3 target = walkEnd.position;
        Vector3 previous = transform.position;
        float distance = Vector3.Distance(Vector3.ProjectOnPlane(target, Vector3.up),
            Vector3.ProjectOnPlane(previous, Vector3.up));
        float duration = distance / WalkSpeed;
        float castHeight = Mathf.Max(previous.y, target.y) + 0.55f;
        if (distance > 0.01f)
        {
            player.SetLocomotion(true, false);
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                Vector3 next = Vector3.Lerp(previous, target, elapsed / duration);
                Vector3 ray = new(next.x, castHeight, next.z);
                if (Physics.Raycast(ray, Vector3.down, out RaycastHit hit, 1.5f, ~0, QueryTriggerInteraction.Ignore))
                    next.y = Mathf.MoveTowards(transform.position.y, hit.point.y + 0.015f, 3f * Time.deltaTime);
                transform.position = next;
                yield return null;
            }
        }

        transform.position = target;
        movement.FaceForCutscene(walkEnd.forward);
        player.SetLocomotion(false, false);
    }

    private IEnumerator RevealRecovery()
    {
        if (landingCamera != null)
            landingCamera.enabled = true;

        Coroutine walk = null;
        float startedAt = Time.unscaledTime;
        for (float elapsed = 0f; elapsed < CameraBlendTime; elapsed = Time.unscaledTime - startedAt)
        {
            overlay.ShowBlack(1f - Mathf.Clamp01(elapsed / FadeTime));
            BlendRecoveryCamera(elapsed);
            if (walk == null && elapsed >= WalkStartDelay)
                walk = StartCoroutine(WalkOut());

            yield return null;
        }

        overlay.ShowBlack(0f);
        SetCamera(null, followCamera, 1f);
        walk ??= StartCoroutine(WalkOut());
        yield return walk;
    }

    private void BlendRecoveryCamera(float elapsed)
    {
        if (landingCamera != null && elapsed < SkyDescentTime)
        {
            SetCamera(respawnCamera, landingCamera, Mathf.SmoothStep(0f, 1f, elapsed / SkyDescentTime));
            return;
        }

        CinemachineVirtualCameraBase from = landingCamera != null ? landingCamera : respawnCamera;
        float blendStart = landingCamera != null ? SkyDescentTime : 0f;
        float progress = (elapsed - blendStart) / (CameraBlendTime - blendStart);
        SetCamera(from, followCamera, Mathf.SmoothStep(0f, 1f, progress));
    }

    private void SetCamera(ICinemachineCamera from, ICinemachineCamera to, float weight)
    {
        cameraOverride = brain.SetCameraOverride(cameraOverride, 20, from, to, weight, Time.unscaledDeltaTime);
    }

    private IEnumerator FadeToBlack()
    {
        for (float elapsed = 0f; elapsed < FadeTime; elapsed += Time.unscaledDeltaTime)
        {
            overlay.ShowBlack(elapsed / FadeTime);
            yield return null;
        }

        overlay.ShowBlack(1f);
    }

    private void RestoreGameplay()
    {
        if (!playing)
            return;

        playing = false;
        Time.timeScale = previousTimeScale;
        Time.fixedDeltaTime = previousFixedStep;
        if (brain != null)
        {
            brain.IgnoreTimeScale = cameraIgnoredTimeScale;
            if (cameraOverride >= 0)
                brain.ReleaseCameraOverride(cameraOverride);
        }
        cameraOverride = -1;
        if (respawnCamera != null)
            respawnCamera.enabled = false;
        if (landingCamera != null)
            landingCamera.enabled = false;
        if (overlay != null)
        {
            overlay.ShowDeath(0f);
            overlay.ShowBlack(0f);
        }
        if (controller != null)
            controller.enabled = controllerWasEnabled;
        if (player != null)
        {
            player.SetLocomotion(false, false);
            player.SetDamageable(damageWasEnabled);
        }
        if (movement != null)
            movement.enabled = movementWasEnabled;
        if (look != null)
            look.enabled = lookWasEnabled;
        if (interaction != null)
            interaction.enabled = interactionWasEnabled;
        if (tutorial != null)
            tutorial.SetRespawnActive(false);
        if (hud != null)
            hud.SetRespawnActive(false);
    }
}
