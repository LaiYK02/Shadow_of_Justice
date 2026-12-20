using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DeathRespawnManager : MonoBehaviour
{
    [SerializeField] private CharacterCombat player;
    [SerializeField] private PlayerRecoveryOverlay overlay;
    [SerializeField] private PlayerHUDController hud;
    [SerializeField] private TutorialPanelController tutorial;
    [SerializeField] private CinemachineBrain brain;
    [SerializeField] private CinemachineCamera followCamera;
    [SerializeField] private CinemachineVirtualCameraBase respawnCamera;
    [SerializeField] private CinemachineVirtualCameraBase landingCamera;
    [SerializeField] private Transform walkStart;
    [SerializeField] private Transform walkEnd;
    [SerializeField] private MissionEndingSequence firstMission;
    [SerializeField] private MissingVanMission missingVanMission;
    [SerializeField] private WrongManifestMission wrongManifestMission;
    [SerializeField] private WitnessMission witnessMission;
    [SerializeField] private LastReportMission lastReportMission;

    private const int RespawnCost = 50;
    private const float SlowSpeed = 0.22f;
    private const float DeathDim = 0.5f;
    private const float SlowMotionTime = 2f;
    private const float DeathTitleTime = 4f;
    private const float DeathTitleFadeTime = 0.55f;
    private const float BlackHoldTime = 1f;
    private const float RecoveryFadeTime = 3f;
    private const float StartCameraHoldTime = 1f;
    private const float LandingBlendTime = 3f;
    private const float WalkStartDelay = 2f;
    private const float FollowBlendTime = 2f;
    private const float WalkSpeed = 1.9f;

    private CharacterController controller;
    private PlayerMovement movement;
    private PlayerInteractionManager interaction;
    private ThirdPersonCameraLook look;
    private PlayerHitCameraShake hitShake;
    private PlayerHitStop hitStop;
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
        if (player != null)
        {
            controller = player.GetComponent<CharacterController>();
            movement = player.GetComponent<PlayerMovement>();
            interaction = player.GetComponent<PlayerInteractionManager>();
            look = player.GetComponent<ThirdPersonCameraLook>();
        }

        if (controller == null || movement == null || interaction == null || look == null ||
            overlay == null || hud == null || brain == null || followCamera == null ||
            respawnCamera == null || landingCamera == null || walkStart == null || walkEnd == null)
        {
            Debug.LogError("Death Respawn Manager requires the player, recovery UI, cameras, and walk points.", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        player.Died += BeginRespawn;
        player.TookCharacterHit += PlayDamageFeedback;
        player.LandedCharacterHit += PlayAttackFeedback;
        player.PerfectBlocked += PlayPerfectBlockFeedback;
        player.GuardBlocked += PlayGuardFeedback;
    }

    private void OnDisable()
    {
        if (player != null)
        {
            player.Died -= BeginRespawn;
            player.TookCharacterHit -= PlayDamageFeedback;
            player.LandedCharacterHit -= PlayAttackFeedback;
            player.PerfectBlocked -= PlayPerfectBlockFeedback;
            player.GuardBlocked -= PlayGuardFeedback;
        }
        if (hitShake != null)
            hitShake.Stop();
        if (hitStop != null)
            hitStop.Stop();
        if (overlay != null)
            overlay.StopDamageVignette();
        StopAllCoroutines();
        RestoreGameplay();
    }

    private PlayerHitCameraShake GetHitShake()
    {
        if (hitShake == null && !followCamera.TryGetComponent(out hitShake))
            hitShake = followCamera.gameObject.AddComponent<PlayerHitCameraShake>();
        return hitShake;
    }

    private void PlayDamageFeedback()
    {
        overlay.PlayDamageVignette();
        if (!player.IsDead)
            GetHitShake().Play();
    }

    private PlayerHitStop GetHitStop()
    {
        if (hitStop == null)
            hitStop = gameObject.AddComponent<PlayerHitStop>();
        return hitStop;
    }

    private void PlayPerfectBlockFeedback() => GetHitShake().PlayBlockImpact(true);

    private void PlayGuardFeedback()
    {
        PerfectBlockBurst.PlayGuard(player.transform);
        GetHitShake().PlayBlockImpact(false);
        GetHitStop().PlayGuardImpact();
    }

    private void PlayAttackFeedback(bool flyingKick)
    {
        if (player.IsDead)
            return;

        if (player.IsDropKicking || hud.IsVisible)
            GetHitShake().PlayAttackImpact(flyingKick, player.IsDropKicking);
        if (!hud.IsVisible)
            return;
        GetHitStop().Play(flyingKick);
    }

    private void BeginRespawn()
    {
        if (playing)
            return;
        PlayerHitStop.ReleaseForTimeScaleChange();

        GameSoundEffects.Instance?.PlayDying();
        if (hitShake != null)
            hitShake.Stop();
        LockGameplay();
        StartCoroutine(PlayRespawn());
    }

    private IEnumerator PlayRespawn()
    {
        overlay.ShowBlack(DeathDim);
        yield return new WaitForSecondsRealtime(SlowMotionTime);

        Time.timeScale = previousTimeScale;
        Time.fixedDeltaTime = previousFixedStep;
        yield return PlayDeathTitle();
        look.enabled = false;

        firstMission?.RetryAfterPlayerDeath();
        missingVanMission?.RetryAfterPlayerDeath();
        wrongManifestMission?.RetryAfterPlayerDeath();
        witnessMission?.RetryAfterPlayerDeath();
        lastReportMission?.RetryAfterPlayerDeath();
        hud.AddRewards(-RespawnCost, 0);
        PositionAtRecoveryPoint();
        respawnCamera.enabled = true;
        SetCamera(null, respawnCamera, 1f);
        yield return new WaitForSecondsRealtime(BlackHoldTime);

        yield return FadeInStartCamera();
        yield return new WaitForSecondsRealtime(StartCameraHoldTime);

        landingCamera.enabled = true;
        Coroutine walk = StartCoroutine(WalkOutAfterDelay());
        yield return BlendCameras(respawnCamera, landingCamera, LandingBlendTime);
        yield return BlendCameras(landingCamera, followCamera, FollowBlendTime);
        yield return walk;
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
        player.transform.SetPositionAndRotation(walkStart.position, walkStart.rotation);
        Vector3 towardEntrance = Vector3.ProjectOnPlane(walkStart.position - walkEnd.position, Vector3.up);
        Quaternion facing = towardEntrance.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(towardEntrance)
            : landingCamera.transform.rotation;
        look.ResetAfterRespawn(facing);
        if (target != null)
            CinemachineCore.OnTargetObjectWarped(target, target.position - targetBefore);
        movement.ResetFallSpeed();
        player.ResetForRecovery();
    }

    private IEnumerator WalkOutAfterDelay()
    {
        yield return new WaitForSecondsRealtime(WalkStartDelay);
        yield return WalkOut();
    }

    private IEnumerator WalkOut()
    {
        Transform playerTransform = player.transform;
        Vector3 target = walkEnd.position;
        Vector3 previous = playerTransform.position;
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
                    next.y = Mathf.MoveTowards(playerTransform.position.y, hit.point.y + 0.015f, 3f * Time.deltaTime);
                playerTransform.position = next;
                yield return null;
            }
        }

        playerTransform.position = target;
        movement.FaceForCutscene(walkEnd.forward);
        player.SetLocomotion(false, false);
    }

    private IEnumerator FadeInStartCamera()
    {
        float startedAt = Time.unscaledTime;
        for (float elapsed = 0f; elapsed < RecoveryFadeTime; elapsed = Time.unscaledTime - startedAt)
        {
            overlay.ShowBlack(1f - elapsed / RecoveryFadeTime);
            yield return null;
        }

        overlay.ShowBlack(0f);
    }

    private IEnumerator BlendCameras(ICinemachineCamera from, ICinemachineCamera to, float duration)
    {
        float startedAt = Time.unscaledTime;
        for (float elapsed = 0f; elapsed < duration; elapsed = Time.unscaledTime - startedAt)
        {
            SetCamera(from, to, Mathf.SmoothStep(0f, 1f, elapsed / duration));
            yield return null;
        }

        SetCamera(null, to, 1f);
    }

    private void SetCamera(ICinemachineCamera from, ICinemachineCamera to, float weight)
    {
        cameraOverride = brain.SetCameraOverride(cameraOverride, 20, from, to, weight, Time.unscaledDeltaTime);
    }

    private IEnumerator PlayDeathTitle()
    {
        float startedAt = Time.unscaledTime;
        for (float elapsed = 0f; elapsed < DeathTitleTime; elapsed = Time.unscaledTime - startedAt)
        {
            float fade = Mathf.Min(elapsed, DeathTitleTime - elapsed) / DeathTitleFadeTime;
            overlay.ShowDeath(Mathf.SmoothStep(0f, 1f, fade));
            overlay.ShowBlack(Mathf.Lerp(DeathDim, 1f, elapsed / DeathTitleTime));
            yield return null;
        }

        overlay.ShowDeath(0f);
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
