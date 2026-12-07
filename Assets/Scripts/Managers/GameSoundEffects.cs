using UnityEngine;

[DisallowMultipleComponent]
public sealed class GameSoundEffects : MonoBehaviour
{
    private static readonly int Moving = Animator.StringToHash("IsMoving");
    private static readonly int Sprinting = Animator.StringToHash("IsSprinting");

    [Header("Sources")]
    [SerializeField] private AudioSource oneShots;
    [SerializeField] private AudioSource locomotion;
    [SerializeField] private AudioSource typing;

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

    [SerializeField] private Transform player;

    internal static GameSoundEffects Instance { get; private set; }

    private Animator animator;
    private CharacterController controller;
    private Vector3 previousPosition;
    private TypewriterEffect typingOwner;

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
