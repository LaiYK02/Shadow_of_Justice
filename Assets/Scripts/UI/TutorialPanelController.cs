using System.Collections;
using UnityEngine;

public class TutorialPanelController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private DialogueManager dialogueManager;
    [SerializeField] private GameObject tutorialPanel;
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Tutorial Content")]
    [SerializeField] private GameObject firstTutorialContent;
    [SerializeField] private GameObject secondTutorialContent;
    [SerializeField] private GameObject thirdTutorialContent;

    [Header("Display Settings")]
    [SerializeField, Min(0f)] private float firstDisplayDuration = 10f;
    [SerializeField, Min(0f)] private float delayBeforeSecondTutorial = 1f;
    [SerializeField, Min(0f)] private float secondDisplayDuration = 5f;
    [SerializeField, Min(0f)] private float thirdDisplayDuration = 6f;

    [Header("Transition Settings")]
    [SerializeField, Min(0.01f)] private float transitionDuration = 0.4f;
    [SerializeField] private float slideDistance = 40f;
    [SerializeField, Range(0.1f, 1f)] private float startingScale = 0.95f;

    private RectTransform panelRect;
    private Vector2 originalPosition;
    private Vector3 originalScale;
    private Coroutine tutorialCoroutine;
    private float panelAlpha;
    private bool pauseMenuActive;
    private bool travelActive;
    private bool respawnActive;

    private bool IsObscured => pauseMenuActive || travelActive || respawnActive;

    internal void SetPauseMenuActive(bool active)
    {
        pauseMenuActive = active;
        SetPanelAlpha(panelAlpha);
    }

    internal void SetRespawnActive(bool active)
    {
        respawnActive = active;
        SetPanelAlpha(panelAlpha);
    }

    internal void SetTravelActive(bool active)
    {
        travelActive = active;
        SetPanelAlpha(panelAlpha);
    }

    private void SetPanelAlpha(float alpha)
    {
        panelAlpha = alpha;
        if (canvasGroup != null)
            canvasGroup.alpha = IsObscured ? 0f : panelAlpha;
    }

    private void Awake()
    {
        if (tutorialPanel == null || canvasGroup == null)
        {
            Debug.LogError(
                "TutorialPanelController: Assign Tutorial Panel and Canvas Group."
            );
            enabled = false;
            return;
        }

        panelRect = tutorialPanel.GetComponent<RectTransform>();
        if (panelRect == null)
        {
            Debug.LogError("TutorialPanelController: Tutorial Panel needs a RectTransform.");
            enabled = false;
            return;
        }

        originalPosition = panelRect.anchoredPosition;
        originalScale = panelRect.localScale;
        SetPanelAlpha(0f);
        tutorialPanel.SetActive(false);

        if (firstTutorialContent != null)
            firstTutorialContent.SetActive(true);

        if (secondTutorialContent != null)
            secondTutorialContent.SetActive(false);

        if (thirdTutorialContent != null)
            thirdTutorialContent.SetActive(false);
    }

    private void OnEnable()
    {
        if (dialogueManager != null)
            dialogueManager.OpeningDialogueEnded += ShowTutorial;
    }

    private void OnDisable()
    {
        if (dialogueManager != null)
            dialogueManager.OpeningDialogueEnded -= ShowTutorial;

        if (tutorialCoroutine != null)
        {
            StopCoroutine(tutorialCoroutine);
            tutorialCoroutine = null;
        }
    }

    private void ShowTutorial()
    {
        if (tutorialCoroutine != null)
            StopCoroutine(tutorialCoroutine);

        tutorialCoroutine = StartCoroutine(PlayTutorialSequence());
    }

    public void ShowChaseTutorial()
    {
        if (thirdTutorialContent == null || tutorialPanel == null || canvasGroup == null)
        {
            Debug.LogWarning("TutorialPanelController: Assign the third tutorial content.", this);
            return;
        }

        if (tutorialCoroutine != null)
            StopCoroutine(tutorialCoroutine);

        tutorialCoroutine = StartCoroutine(PlayChaseTutorial());
    }

    private IEnumerator PlayChaseTutorial()
    {
        if (firstTutorialContent != null)
            firstTutorialContent.SetActive(false);
        if (secondTutorialContent != null)
            secondTutorialContent.SetActive(false);
        thirdTutorialContent.SetActive(true);

        yield return ShowPanel();
        yield return WaitWhileVisible(thirdDisplayDuration);
        yield return HidePanel();

        tutorialPanel.SetActive(false);
        thirdTutorialContent.SetActive(false);
        panelRect.anchoredPosition = originalPosition;
        panelRect.localScale = originalScale;
        SetPanelAlpha(0f);
        tutorialCoroutine = null;
    }

    private IEnumerator PlayTutorialSequence()
    {
        SetTutorialContent(true);
        yield return ShowPanel();
        yield return WaitWhileVisible(firstDisplayDuration);
        yield return HidePanel();
        tutorialPanel.SetActive(false);

        yield return WaitWhileVisible(delayBeforeSecondTutorial);

        SetTutorialContent(false);
        yield return ShowPanel();
        yield return WaitWhileVisible(secondDisplayDuration);
        yield return HidePanel();

        tutorialPanel.SetActive(false);
        panelRect.anchoredPosition = originalPosition;
        panelRect.localScale = originalScale;
        SetPanelAlpha(0f);
        tutorialCoroutine = null;
    }

    private void SetTutorialContent(bool showFirst)
    {
        if (firstTutorialContent != null)
            firstTutorialContent.SetActive(showFirst);

        if (secondTutorialContent != null)
            secondTutorialContent.SetActive(!showFirst);
    }

    private IEnumerator WaitWhileVisible(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            yield return null;
            if (!IsObscured)
                elapsed += Time.unscaledDeltaTime;
        }
    }

    private IEnumerator ShowPanel()
    {
        tutorialPanel.SetActive(true);
        panelRect.anchoredPosition = originalPosition + Vector2.up * slideDistance;
        panelRect.localScale = originalScale * startingScale;
        SetPanelAlpha(0f);

        yield return AnimatePanel(
            0f, 1f,
            originalPosition + Vector2.up * slideDistance,
            originalPosition,
            startingScale, 1f
        );
    }

    private IEnumerator HidePanel()
    {
        yield return AnimatePanel(
            1f, 0f,
            originalPosition,
            originalPosition + Vector2.up * slideDistance,
            1f, startingScale
        );
    }

    private IEnumerator AnimatePanel(
        float startAlpha, float endAlpha,
        Vector2 startPosition, Vector2 endPosition,
        float startScale, float endScale)
    {
        float elapsed = 0f;

        while (elapsed < transitionDuration)
        {
            if (!pauseMenuActive)
                elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / transitionDuration);
            float eased = Mathf.SmoothStep(0f, 1f, progress);

            SetPanelAlpha(Mathf.Lerp(startAlpha, endAlpha, eased));
            panelRect.anchoredPosition = Vector2.Lerp(startPosition, endPosition, eased);
            panelRect.localScale = originalScale * Mathf.Lerp(startScale, endScale, eased);

            yield return null;
        }

        SetPanelAlpha(endAlpha);
        panelRect.anchoredPosition = endPosition;
        panelRect.localScale = originalScale * endScale;
    }
}
