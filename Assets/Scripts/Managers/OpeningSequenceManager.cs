using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class OpeningSequenceManager : MonoBehaviour,
    IPointerClickHandler
{
    [Header("UI References")]
    [SerializeField] private GameObject openingPanel;
    [SerializeField] private CanvasGroup openingFade;
    [SerializeField] private TMP_Text openingText;
    [SerializeField] private TMP_Text skipHintText;
    [SerializeField] private TypewriterEffect typewriter;
    [SerializeField] private PlayerHUDController playerHUD;

    [Header("Timing")]
    [SerializeField, Min(0f)]
    private float paragraphDelay = 3f;

    [SerializeField, Min(0f)]
    private float hintDisplayDuration = 3f;

    [SerializeField, Min(0f)]
    private float fadeOutDuration = 0.75f;

    [Header("Opening Story")]
    [SerializeField, TextArea(3, 6)]
    private string[] openingParagraphs =
    {
        "SERI SENTOSA\n\nA busy city with many chances and secrets.",

        "You’re a new police officer in Seri Sentosa.\nYour job is to protect people and uphold the law.",

        "Crime is growing in the city.\nCases that seem separate may be connected.",

        "Look for clues and find out what happened.\nThe same laws apply to everyone, including the rich and powerful.",

        "Your first day starts now.\nWelcome to SHADOW OF JUSTICE."
    };

    [Header("Events")]
    [SerializeField] private UnityEvent onOpeningFinished;

    private int currentParagraph;
    private bool sequenceFinished;

    private float paragraphTimer;
    private float hintTimer;

    private bool hintVisible;

    private void Start()
    {
        if (DistrictTravelSession.SkipCentralIntroduction)
        {
            sequenceFinished = true;
            openingPanel.SetActive(false);
            return;
        }

        if (openingPanel == null ||
            openingText == null ||
            typewriter == null)
        {
            Debug.LogError(
                "OpeningSequenceManager: Assign all required UI references."
            );

            enabled = false;
            return;
        }

        if (openingParagraphs == null ||
            openingParagraphs.Length == 0)
        {
            Debug.LogError(
                "OpeningSequenceManager: No opening paragraphs assigned."
            );

            enabled = false;
            return;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        if (playerHUD != null)
            playerHUD.SetCutsceneActive(true);

        openingPanel.SetActive(true);
        if (openingFade != null)
            openingFade.alpha = 1f;

        currentParagraph = 0;
        sequenceFinished = false;
        paragraphTimer = 0f;

        SetHintVisible(false);
        ShowCurrentParagraph();
    }

    private void Update()
    {
        if (sequenceFinished)
            return;

        // Space skips the entire introduction.
        if (SpacePressed())
        {
            FinishOpening();
            return;
        }

        // Any other keyboard key shows the skip hint.
        if (OtherKeyPressed())
        {
            ShowSkipHint();
        }

        UpdateSkipHint();
        UpdateParagraphProgression();
    }

    private void UpdateParagraphProgression()
    {
        // Start counting only after typing has finished.
        if (typewriter.IsTyping)
        {
            paragraphTimer = 0f;
            return;
        }

        paragraphTimer += Time.unscaledDeltaTime;

        if (paragraphTimer >= paragraphDelay)
        {
            AdvanceParagraph();
        }
    }

    private void AdvanceParagraph()
    {
        paragraphTimer = 0f;

        currentParagraph++;

        if (currentParagraph < openingParagraphs.Length)
        {
            ShowCurrentParagraph();
        }
        else
        {
            FinishOpening();
        }
    }

    private void ShowCurrentParagraph()
    {
        openingText.alignment = TextAlignmentOptions.Center;

        typewriter.StartTyping(
            openingParagraphs[currentParagraph]
        );
    }

    private void ShowSkipHint()
    {
        if (skipHintText == null)
            return;

        hintVisible = true;
        hintTimer = 0f;

        skipHintText.gameObject.SetActive(true);
    }

    private void UpdateSkipHint()
    {
        if (!hintVisible)
            return;

        hintTimer += Time.unscaledDeltaTime;

        if (hintTimer >= hintDisplayDuration)
        {
            SetHintVisible(false);
        }
    }

    private void SetHintVisible(bool visible)
    {
        hintVisible = visible;
        hintTimer = 0f;

        if (skipHintText != null)
        {
            skipHintText.gameObject.SetActive(visible);
        }
    }

    private bool SpacePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null &&
            Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            return true;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Space))
        {
            return true;
        }
#endif

        return false;
    }

    private bool OtherKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null &&
            Keyboard.current.anyKey.wasPressedThisFrame &&
            !Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            return true;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.anyKeyDown &&
            !Input.GetKeyDown(KeyCode.Space))
        {
            return true;
        }
#endif

        return false;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (sequenceFinished)
            return;

        if (eventData.button == PointerEventData.InputButton.Left)
        {
            // Clicking shows the hint but does not skip the story.
            ShowSkipHint();
        }
    }

    private void FinishOpening()
    {
        if (sequenceFinished)
            return;

        sequenceFinished = true;
        SetHintVisible(false);
        typewriter.CompleteTyping();
        openingText.enabled = false;
        StartCoroutine(FadeOutOpening());
    }

    private IEnumerator FadeOutOpening()
    {
        if (openingFade != null && fadeOutDuration > 0f)
        {
            float elapsed = 0f;
            while (elapsed < fadeOutDuration)
            {
                yield return null;
                elapsed += Time.unscaledDeltaTime;
                openingFade.alpha = 1f - Mathf.Clamp01(elapsed / fadeOutDuration);
            }
        }

        openingPanel.SetActive(false);

        onOpeningFinished?.Invoke();
    }
}
