using UnityEngine;

internal enum NpcGreeting { None, MaleHello1, MaleHello2, FemaleHello1, FemaleHello2 }

[DisallowMultipleComponent]
public sealed class GameSoundEffects : MonoBehaviour
{
    private static readonly int Moving = Animator.StringToHash("IsMoving");
    private static readonly int Sprinting = Animator.StringToHash("IsSprinting");

    [Header("Sources")]
    [SerializeField] private AudioSource oneShots;
    [SerializeField] private AudioSource locomotion;
    [SerializeField] private AudioSource typing;
    [SerializeField] private AudioSource car;

    [Header("Clips")]
    [SerializeField] private AudioClip hover;
    [SerializeField] private AudioClip press;
    [SerializeField] private AudioClip coinAdded;
    [SerializeField] private AudioClip dyingMale;
    [SerializeField] private AudioClip dyingFemale;
    [SerializeField] private AudioClip panelPopUp;
    [SerializeField] private AudioClip purchase;
    [SerializeField] private AudioClip hit;
    [SerializeField] private AudioClip footstep;
    [SerializeField] private AudioClip sprint;
    [SerializeField] private AudioClip evidenceCollected;
    [SerializeField] private AudioClip healing;
    [SerializeField] private AudioClip missionStart;
    [SerializeField] private AudioClip missionCompleted;
    [SerializeField] private AudioClip travelSweep;
    [SerializeField] private AudioClip travelArrival;
    [SerializeField] private AudioClip carApproach;
    [SerializeField] private AudioClip carDeparture;
    [SerializeField] private AudioClip hello1Male;
    [SerializeField] private AudioClip hello2Male;
    [SerializeField] private AudioClip hello1Female;
    [SerializeField] private AudioClip hello2Female;
    [SerializeField] private AudioClip ohNoMale;
    [SerializeField] private AudioClip ohNoFemale;

    [SerializeField] private Transform player;

    internal static GameSoundEffects Instance { get; private set; }
    internal DistrictScore Score { get; private set; }
    private AudioClip reputationUp, reputationDown, perfectBlock, perfectDodge;

    private Animator animator;
    private CharacterController controller;
    private Vector3 previousPosition;
    private TypewriterEffect typingOwner;

    private void Awake()
    {
        reputationUp = Resources.Load<AudioClip>("Score/ReputationUp");
        reputationDown = Resources.Load<AudioClip>("Score/ReputationDown");
        perfectBlock = Resources.Load<AudioClip>("Score/PerfectBlock");
        perfectDodge = Resources.Load<AudioClip>("Score/PerfectDodge");
        var music = GameObject.Find("District Music");
        if (music && music.TryGetComponent(out AudioSource source))
            Score = new DistrictScore(source);
    }

    private void OnEnable() => Instance = this;

    private void Start()
    {
        if (player == null)
            return;

        animator = player.GetComponentInChildren<Animator>(true);
        controller = player.GetComponent<CharacterController>();
        previousPosition = player.position;
    }

    private void LateUpdate()
    {
        Score?.Update();
        if (player == null)
            return;

        Vector3 displacement = player.position - previousPosition;
        previousPosition = player.position;
        displacement.y = 0f;
        float minimumStep = 0.08f * Time.deltaTime;
        bool playingSteps = Time.timeScale > 0f && animator != null && animator.isActiveAndEnabled &&
            displacement.sqrMagnitude > minimumStep * minimumStep &&
            (controller == null || !controller.enabled || controller.isGrounded) &&
            animator.GetBool(Moving);

        if (!playingSteps)
        {
            if (locomotion.isPlaying)
                locomotion.Stop();
            return;
        }

        bool running = animator.GetBool(Sprinting);
        AudioClip clip = running ? sprint : footstep;
        if (locomotion.clip == clip && locomotion.isPlaying)
            return;

        locomotion.Stop();
        locomotion.clip = clip;
        locomotion.volume = running ? 0.9f : 0.5f;
        // Start just before the first step in each recording.
        locomotion.time = running ? 0.065f : 0.16f;
        locomotion.Play();
    }

    internal void PlayHover() => oneShots.PlayOneShot(hover);
    internal void PlayPress() => oneShots.PlayOneShot(press);
    internal void PlayCoinAdded() => oneShots.PlayOneShot(coinAdded, 0.55f);
    internal void PlayDying()
    {
        AudioClip clip = PlayerCharacterAppearance.SelectedCharacter == PlayableCharacter.Female ? dyingFemale : dyingMale;
        oneShots.PlayOneShot(clip, 0.8f);
    }

    internal void PlayPanelPopUp() => oneShots.PlayOneShot(panelPopUp, 0.6f);
    internal void PlayPurchase() => oneShots.PlayOneShot(purchase, 0.8f);
    internal void PlayHit() => oneShots.PlayOneShot(hit, 0.8f);
    internal void PlayReputation(bool gain) => oneShots.PlayOneShot(gain ? reputationUp : reputationDown, .65f);
    internal void PlayPerfectBlock() => oneShots.PlayOneShot(perfectBlock, .75f);
    internal void PlayPerfectDodge() => oneShots.PlayOneShot(perfectDodge, .75f);

    internal void PlayEvidenceCollected() => PlayCue(evidenceCollected, 0.65f);
    internal void PlayHealing() => PlayCue(healing, 0.75f);
    internal void PlayMissionStart() => PlayCue(missionStart, 0.8f);
    internal void PlayMissionCompleted() => PlayCue(missionCompleted, 0.8f);
    internal void PlayTravelSweep(bool destination) => PlayCue(destination ? travelArrival : travelSweep, 0.7f);

    internal void PlayCarApproach(float secondsToStop)
    {
        if (!car || !carApproach)
            return;

        // The stop in the recording lands at 4.3 seconds, before the quiet tail.
        car.clip = carApproach;
        car.time = Mathf.Max(0f, 4.3f - secondsToStop);
        car.Play();
    }

    internal void PlayCarDeparture() => PlayCue(carDeparture, 1f);

    internal void PlayGreeting(NpcGreeting greeting) => PlayCue(greeting switch
    {
        NpcGreeting.MaleHello1 => hello1Male,
        NpcGreeting.MaleHello2 => hello2Male,
        NpcGreeting.FemaleHello1 => hello1Female,
        NpcGreeting.FemaleHello2 => hello2Female,
        _ => null
    }, 0.8f);

    internal void PlayPlayerIncidentReaction() => PlayCue(
        PlayerCharacterAppearance.SelectedCharacter == PlayableCharacter.Female ? ohNoFemale : ohNoMale, 0.8f);

    private void PlayCue(AudioClip clip, float volume)
    {
        if (clip != null)
            oneShots.PlayOneShot(clip, volume);
    }

    internal void StartTyping(TypewriterEffect owner)
    {
        typingOwner = owner;
        typing.time = 0.06f;
        typing.Play();
    }

    internal void StopTyping(TypewriterEffect owner)
    {
        if (typingOwner != owner)
            return;

        typingOwner = null;
        typing.Stop();
    }

    private void OnDisable()
    {
        if (Instance == this)
            Instance = null;

        typingOwner = null;
        if (typing != null)
            typing.Stop();
        if (locomotion != null)
            locomotion.Stop();
        if (oneShots != null)
            oneShots.Stop();
    }
}
