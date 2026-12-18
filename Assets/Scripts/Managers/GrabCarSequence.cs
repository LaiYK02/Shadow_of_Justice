using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class GrabCarSequence : MonoBehaviour
{
    [SerializeField] private District district;
    [SerializeField] private GameObject carPrefab;
    [SerializeField] private Transform laneStop;
    [SerializeField] private Transform passengerDoor;
    [SerializeField] private Transform curb;
    [Tooltip("Leave empty to end the arrival at the scene's authored Player position.")]
    [SerializeField] private Transform arrivalPoint;
    [SerializeField, Min(1f)] private float laneDistance = 20f;

    [SerializeField] private CinemachineBrain brain;
    [SerializeField] private CinemachineVirtualCameraBase travelCamera;
    [SerializeField] private CinemachineCamera followCamera;
    [SerializeField] private CanvasGroup fade;
    [SerializeField] private TMP_Text travelLabel;
    [SerializeField] private CharacterCombat player;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private ThirdPersonCameraLook look;
    [SerializeField] private PlayerInteractionManager interaction;
    [SerializeField] private PlayerHUDController hud;

    private const float CameraBlendTime = 0.95f;
    private const float DriveTime = 2.2f;
    private const float FadeTime = 0.9f;
    private const float WalkingSpeed = 2.6f;
    private bool arriving;
    private bool playing;
    private bool changingScene;
    private int cameraOverride = -1;
    private Transform car;
    private Transform playerModel;
    private CharacterController controller;
    private TutorialPanelController tutorial;
    private bool controllerWasEnabled;
    private bool interactionWasEnabled;
    private float gameplayTimeScale;

    private Vector3 LaneOffset => laneStop.forward * laneDistance;
    private Vector3 Seat => passengerDoor.position +
        (laneStop.position - passengerDoor.position).normalized * 0.75f - Vector3.up * 0.45f;

    private void Awake()
    {
        arriving = DistrictTravelSession.IsArriving(district);
        fade.alpha = arriving ? 1f : 0f;
        fade.gameObject.SetActive(arriving);
        travelLabel.gameObject.SetActive(arriving);
        if (arriving)
            SetDestination(district);
    }

    private void SetDestination(District destination)
    {
        travelLabel.text = TravelText(destination);
        var artwork = Resources.Load<Texture2D>("Travel/" + destination);
        if (artwork != null)
            fade.GetComponentInChildren<RawImage>(true).texture = artwork;
    }

    private void Start()
    {
        if (arriving)
            StartCoroutine(Arrive());
    }

    internal bool TryDepart(District destination, PlayerTravelProgress.State progress, float timeScale)
    {
        if (playing || !isActiveAndEnabled)
            return false;

        // The map already owns the interaction lock. Restore it after the ride if the sequence is interrupted.
        LockGameplay(timeScale, restoreInteraction: true);
        StartCoroutine(Depart(destination, progress));
        return true;
    }

    private IEnumerator Depart(District destination, PlayerTravelProgress.State progress)
    {
        travelCamera.enabled = true;
        SpawnCar(laneStop.position - LaneOffset, CameraBlendTime);
        yield return Blend(followCamera, travelCamera);
        yield return Drive(arrivingAtStop: true);

        yield return Walk(curb.position);
        yield return Walk(passengerDoor.position);
        yield return StepIntoCar(true);
        playerModel.gameObject.SetActive(false);
        player.SetLocomotion(false, false);
        SetDestination(destination);
        fade.gameObject.SetActive(true);
        StartCoroutine(Drive(arrivingAtStop: false));
        yield return new WaitForSecondsRealtime(0.55f);
        yield return FadeTo(1f);
        yield return AnimateDestination(exiting: false);
        yield return new WaitForSecondsRealtime(2f);

        changingScene = true;
        DistrictTravelSession.Depart(district, destination, progress);
        SceneManager.LoadSceneAsync(destination.ToString());
    }

    private IEnumerator Arrive()
    {
        LockGameplay(Time.timeScale, interaction.enabled);
        travelCamera.enabled = true;
        SetCamera(null, travelCamera, 1f);
        Vector3 spawn = arrivalPoint != null ? arrivalPoint.position : player.transform.position;
        Quaternion facing = arrivalPoint != null ? arrivalPoint.rotation : player.transform.rotation;
        playerModel.gameObject.SetActive(false);
        player.transform.position = Seat;
        yield return AnimateDestination(exiting: true);
        travelLabel.gameObject.SetActive(false);
        SpawnCar(laneStop.position - LaneOffset, FadeTime);
        yield return FadeTo(0f);
        fade.gameObject.SetActive(false);

        yield return Drive(arrivingAtStop: true);
        playerModel.gameObject.SetActive(true);
        yield return StepIntoCar(false);
        yield return Walk(curb.position);
        Coroutine departure = StartCoroutine(Drive(arrivingAtStop: false));
        yield return Walk(spawn);
        Face(facing * Vector3.forward);
        player.SetLocomotion(false, false);
        yield return Blend(travelCamera, followCamera);
        yield return departure;
        UnlockGameplay();
        GameSave.Autosave();
    }

    private void LockGameplay(float timeScale, bool restoreInteraction)
    {
        playing = true;
        gameplayTimeScale = timeScale;
        interactionWasEnabled = restoreInteraction;
        controller = player.GetComponent<CharacterController>();
        tutorial = hud.GetComponentInParent<TutorialPanelController>();
        controllerWasEnabled = controller.enabled;
        playerModel = player.ModelTransform;
        interaction.enabled = false;
        movement.enabled = false;
        look.enabled = false;
        controller.enabled = false;
        hud.SetTravelMenuActive(true);
        if (tutorial != null)
            tutorial.SetTravelActive(true);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Time.timeScale = timeScale;
    }

    private void UnlockGameplay()
    {
        if (!playing)
            return;
        playing = false;
        if (cameraOverride >= 0)
        {
            if (brain != null)
                brain.ReleaseCameraOverride(cameraOverride);
            cameraOverride = -1;
        }
        if (travelCamera != null)
            travelCamera.enabled = false;
        if (fade != null)
            fade.gameObject.SetActive(false);
        if (car != null)
            Destroy(car.gameObject);
        if (changingScene)
            return;

        if (playerModel != null)
            playerModel.gameObject.SetActive(true);
        if (player != null)
            player.SetLocomotion(false, false);
        if (controller != null)
            controller.enabled = controllerWasEnabled;
        if (movement != null)
            movement.enabled = true;
        if (look != null)
            look.enabled = true;
        if (interaction != null)
            interaction.enabled = interactionWasEnabled;
        if (hud != null)
            hud.SetTravelMenuActive(false);
        if (tutorial != null)
            tutorial.SetTravelActive(false);
        Time.timeScale = gameplayTimeScale;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        if (travelLabel != null)
            travelLabel.OnPreRenderText -= SlideLetters;
        UnlockGameplay();
    }

    private int movingLine;
    private bool slidingOut;
    private float slideProgress;

    private IEnumerator AnimateDestination(bool exiting)
    {
        slidingOut = exiting;
        movingLine = 0;
        slideProgress = 0;
        travelLabel.OnPreRenderText += SlideLetters;
        travelLabel.gameObject.SetActive(true);
        for (movingLine = 0; movingLine < 2; movingLine++)
        {
            GameSoundEffects.Instance?.PlayTravelSweep(movingLine == 1);
            float duration = movingLine == 0 ? .47f : .64f;
            float start = Time.unscaledTime;
            do
            {
                slideProgress = Mathf.Clamp01((Time.unscaledTime - start) / duration);
                travelLabel.ForceMeshUpdate();
                yield return null;
            } while (slideProgress < 1f);
        }
        travelLabel.OnPreRenderText -= SlideLetters;
        if (!exiting) travelLabel.ForceMeshUpdate();
    }

    // Offset the two lines on the original TMP mesh so arrival uses the identical resting layout.
    private void SlideLetters(TMP_TextInfo info)
    {
        float distance = travelLabel.canvas.rootCanvas.pixelRect.width / travelLabel.canvas.scaleFactor;
        for (int i = 0; i < info.characterCount; i++)
        {
            var c = info.characterInfo[i];
            if (!c.isVisible) continue;
            var line = info.lineInfo[c.lineNumber];
            float order = (float)(line.lastCharacterIndex - i) / Mathf.Max(1, line.characterCount - 1);
            float t = c.lineNumber < movingLine ? 1f : c.lineNumber > movingLine ? 0f
                : Mathf.Clamp01((slideProgress - .16f * order) / .84f);
            float remaining = slidingOut ? t : 1f - t;
            float offset = slidingOut ? distance * t * t * t
                : -distance * remaining * remaining * remaining * remaining
                    + (movingLine == 0 ? 16f : 32f) * Mathf.Sin(Mathf.PI * t) * remaining;
            var vertices = info.meshInfo[c.materialReferenceIndex].vertices;
            for (int j = c.vertexIndex; j < c.vertexIndex + 4; j++)
                vertices[j].x += offset + (vertices[j].y - c.baseLine) * .45f * remaining;
        }
    }

    private void SpawnCar(Vector3 start, float leadTime)
    {
        GameSoundEffects.Instance?.PlayCarApproach(leadTime + DriveTime);
        // The prefab faces local -X and its model is offset from the prefab pivot.
        Quaternion rotation = laneStop.rotation * Quaternion.Euler(0f, 90f, 0f);
        car = Instantiate(carPrefab, start, rotation).transform;
        BoxCollider bounds = car.GetComponent<BoxCollider>();
        Vector3 wheelLevel = bounds.center - Vector3.up * (bounds.size.y * 0.5f);
        car.position -= car.TransformPoint(wheelLevel) - car.position;
        bounds.enabled = false;
    }

    private IEnumerator Drive(bool arrivingAtStop)
    {
        if (!arrivingAtStop)
            GameSoundEffects.Instance?.PlayCarDeparture();
        Vector3 from = car.position;
        Vector3 to = from + LaneOffset;
        float elapsed = 0f;
        while (elapsed < DriveTime)
        {
            elapsed = Mathf.Min(elapsed + Time.unscaledDeltaTime, DriveTime);
            float progress = elapsed / DriveTime;
            float distance = arrivingAtStop ? 1f - Mathf.Pow(1f - progress, 2f) : progress * progress;
            car.position = Vector3.Lerp(from, to, distance);
            yield return null;
        }
        if (!arrivingAtStop)
            Destroy(car.gameObject);
    }

    private IEnumerator Walk(Vector3 target)
    {
        Vector3 direction = Vector3.ProjectOnPlane(target - player.transform.position, Vector3.up);
        if (direction.sqrMagnitude < 0.0025f)
            yield break;

        player.SetLocomotion(true, false);
        while ((target - player.transform.position).sqrMagnitude > 0.001f)
        {
            Quaternion turn = Quaternion.RotateTowards(
                player.transform.rotation, Quaternion.LookRotation(direction), 600f * Time.unscaledDeltaTime);
            Face(turn * Vector3.forward);
            player.transform.position = Vector3.MoveTowards(
                player.transform.position, target, WalkingSpeed * Time.unscaledDeltaTime);
            yield return null;
        }
        player.transform.position = target;
        player.SetLocomotion(false, false);
    }

    private IEnumerator StepIntoCar(bool enter)
    {
        Vector3 from = enter ? passengerDoor.position : Seat;
        Vector3 to = enter ? Seat : passengerDoor.position;
        Face(Vector3.ProjectOnPlane(to - from, Vector3.up));
        float progress = 0f;
        while (progress < 1f)
        {
            progress = Mathf.Min(progress + Time.unscaledDeltaTime / 0.32f, 1f);
            player.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, progress));
            yield return null;
        }
    }

    private void Face(Vector3 forward) => movement.FaceForCutscene(forward);

    private IEnumerator Blend(ICinemachineCamera from, ICinemachineCamera to)
    {
        float progress = 0f;
        while (progress < 1f)
        {
            SetCamera(from, to, Mathf.SmoothStep(0f, 1f, progress));
            yield return null;
            progress = Mathf.Min(progress + Time.unscaledDeltaTime / CameraBlendTime, 1f);
        }
        SetCamera(null, to, 1f);
        yield return null;
    }

    private void SetCamera(ICinemachineCamera from, ICinemachineCamera to, float weight)
    {
        cameraOverride = brain.SetCameraOverride(cameraOverride, 10, from, to, weight, Time.unscaledDeltaTime);
    }

    private IEnumerator FadeTo(float alpha)
    {
        while (!Mathf.Approximately(fade.alpha, alpha))
        {
            fade.alpha = Mathf.MoveTowards(fade.alpha, alpha, Time.unscaledDeltaTime / FadeTime);
            yield return null;
        }
    }

    private static string TravelText(District destination)
    {
        string districtName = destination switch
        {
            District.OldTown => "Old Town",
            District.HarbourDistrict => "Harbour District",
            _ => "Central District"
        };
        return "<color=#FFD184><size=50%><cspace=4>TRAVELLING TO</cspace></size></color>\n" + districtName;
    }
}
