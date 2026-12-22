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
    [SerializeField] private GameObject rewardsTutorialContent;

    [Header("Display Settings")]
    [SerializeField, Min(0f)] private float firstDisplayDuration = 10f;
    [SerializeField, Min(0f)] private float delayBeforeSecondTutorial = 1f;
    [SerializeField, Min(0f)] private float secondDisplayDuration = 5f;
    [SerializeField, Min(0f)] private float thirdDisplayDuration = 6f;
    [SerializeField, Min(0f)] private float rewardsDisplayDuration = 6f;

    [Header("Transition Settings")]
    [SerializeField, Min(0.01f)] private float transitionDuration = 0.4f;
    [SerializeField] private float slideDistance = 40f;
    [SerializeField, Range(0.1f, 1f)] private float startingScale = 0.95f;

    private RectTransform panelRect;
    private GameObject hintTutorial;
    private Vector2 originalPosition;
    private Vector2 standardSize, standardPosition, standardAnchorMin, standardAnchorMax;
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
        standardPosition = originalPosition;
        standardSize = panelRect.sizeDelta;
        standardAnchorMin = panelRect.anchorMin;
        standardAnchorMax = panelRect.anchorMax;
        originalScale = panelRect.localScale;
        SetPanelAlpha(0f);
        tutorialPanel.SetActive(false);

        SetTutorialContent(firstTutorialContent);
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

    public void ShowChaseTutorial() => ShowSingleTutorial(thirdTutorialContent, thirdDisplayDuration);

    private void ConfigureChaseHint()
    {
        if (!thirdTutorialContent) return;
        foreach (Transform child in thirdTutorialContent.transform) child.gameObject.SetActive(false);
        if (!thirdTutorialContent.TryGetComponent<TMPro.TextMeshProUGUI>(out var hint))
            hint = thirdTutorialContent.AddComponent<TMPro.TextMeshProUGUI>();
        hint.font = PosterTypography.Display;
        hint.text = "Use a flying kick to hit the fleeing suspect.";
        hint.alignment = TMPro.TextAlignmentOptions.Center;
        hint.enableAutoSizing = true;
        hint.fontSizeMin = 14;
        hint.fontSizeMax = 23;
        hint.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        hint.raycastTarget = false;
        hint.rectTransform.anchorMin = Vector2.zero;
        hint.rectTransform.anchorMax = Vector2.one;
        hint.rectTransform.offsetMin = new Vector2(30, 0);
        hint.rectTransform.offsetMax = new Vector2(-30, 0);
    }

    internal void ShowRewardsTutorial() => ShowSingleTutorial(rewardsTutorialContent, rewardsDisplayDuration);

    private void ShowSingleTutorial(GameObject content, float duration)
    {
        if (content == null || !isActiveAndEnabled)
            return;
        if (tutorialCoroutine != null)
            StopCoroutine(tutorialCoroutine);

        tutorialCoroutine = StartCoroutine(PlaySingleTutorial(content, duration));
    }

    private IEnumerator PlaySingleTutorial(GameObject content, float duration)
    {
        SetTutorialContent(content);
        yield return ShowPanel();
        yield return WaitWhileVisible(duration);
        yield return HidePanel();

        content.SetActive(false);
        ResetPanel();
    }

    private IEnumerator PlayTutorialSequence()
    {
        SetTutorialContent(firstTutorialContent);
        yield return ShowPanel();
        yield return WaitWhileVisible(firstDisplayDuration);
        yield return HidePanel();
        tutorialPanel.SetActive(false);

        yield return WaitWhileVisible(delayBeforeSecondTutorial);

        SetTutorialContent(secondTutorialContent);
        yield return ShowPanel();
        yield return WaitWhileVisible(secondDisplayDuration);
        yield return HidePanel();

        if (rewardsTutorialContent)
        {
            if (!hintTutorial)
            {
                hintTutorial = Instantiate(rewardsTutorialContent, panelRect, false);
                hintTutorial.name = "Objective Hint Tutorial";
            }
            SetTutorialContent(hintTutorial);
            yield return ShowPanel();
            yield return WaitWhileVisible(6f);
            yield return HidePanel();
        }
        ResetPanel();
    }

    private void ResetPanel()
    {
        tutorialPanel.SetActive(false);
        panelRect.anchoredPosition = originalPosition;
        panelRect.localScale = originalScale;
        SetPanelAlpha(0f);
        tutorialCoroutine = null;
    }

    private void SetTutorialContent(GameObject content)
    {
        bool chase = thirdTutorialContent && content == thirdTutorialContent;
        bool hints = hintTutorial && content == hintTutorial;
        if (hintTutorial) hintTutorial.SetActive(hints);
        panelRect.anchorMin = chase ? new Vector2(.5f, 1f) : standardAnchorMin;
        panelRect.anchorMax = chase ? new Vector2(.5f, 1f) : standardAnchorMax;
        panelRect.sizeDelta = chase ? new Vector2(720f, 58f) : standardSize;
        if (hints)
        {
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(.5f, 1f);
            panelRect.sizeDelta = new Vector2(790f, 96f);
        }
        originalPosition = chase ? new Vector2(0f, -66f) : standardPosition;
        if (hints) originalPosition = new Vector2(0f, -115f);
        panelRect.anchoredPosition = originalPosition;
        if (firstTutorialContent != null)
            firstTutorialContent.SetActive(firstTutorialContent == content);

        if (secondTutorialContent != null)
            secondTutorialContent.SetActive(secondTutorialContent == content);
        if (thirdTutorialContent != null)
            thirdTutorialContent.SetActive(thirdTutorialContent == content);
        if (rewardsTutorialContent != null)
            rewardsTutorialContent.SetActive(rewardsTutorialContent == content);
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
        if (hintTutorial && hintTutorial.activeSelf)
        {
            var key = (RectTransform)hintTutorial.transform.Find("TabKey");
            key.sizeDelta = new Vector2(72, 64);
            key.anchoredPosition = new Vector2(-340, 0);
            key.GetComponentInChildren<TMPro.TMP_Text>().text = "Q";
            var label = hintTutorial.transform.Find("RewardsHint").GetComponent<TMPro.TMP_Text>();
            label.text = "Show objective markers for 10 seconds.";
            label.rectTransform.anchoredPosition = new Vector2(44, 0);
            label.enableAutoSizing = true;
            label.fontSizeMin = 18;
            label.fontSizeMax = 30;
            label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        }
        // TMP initializes its default wrapping and sizes on first activation.
        if (thirdTutorialContent && thirdTutorialContent.activeSelf) ConfigureChaseHint();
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
