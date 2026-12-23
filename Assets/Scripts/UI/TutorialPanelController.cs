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
                var copiedStatus = hintTutorial.transform.Find("Keycap Status");
                if (copiedStatus) copiedStatus.gameObject.SetActive(false);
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
        originalPosition = chase ? new Vector2(0f, -66f) : standardPosition;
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

    private int keyRevision = -1;

    private void LateUpdate()
    {
        if (tutorialPanel && tutorialPanel.activeInHierarchy && keyRevision != GameControls.Revision)
            RefreshKeycaps();
    }

    private void RefreshKeycaps()
    {
        keyRevision = GameControls.Revision;
        if (firstTutorialContent && firstTutorialContent.activeSelf)
        {
            var group = firstTutorialContent.transform;
            group.Find("WASDKey").gameObject.SetActive(false);
            var text = group.Find("TutorialText1").GetComponent<TMPro.TMP_Text>();
            text.rectTransform.anchoredPosition = new Vector2(-170, 0);
            text.rectTransform.sizeDelta = new Vector2(390, 100);
            text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            text.enableAutoSizing = true;
            text.fontSizeMin = 17;
            for (int i = 0; i < 4; i++)
            {
                var action = (Command)i;
                float x = i == 0 ? -553 : -553 + (i - 2) * 117;
                Keycap(group, action, x, i == 0 ? 33 : -33, 110, 58);
            }
        }
        if (secondTutorialContent && secondTutorialContent.activeSelf)
            Hint(secondTutorialContent.transform, "EKey", "TutorialText1", Command.Interact);
        if (rewardsTutorialContent && rewardsTutorialContent.activeSelf)
            Hint(rewardsTutorialContent.transform, "TabKey", "RewardsHint", Command.Status);
        if (hintTutorial && hintTutorial.activeSelf)
            Hint(hintTutorial.transform, "TabKey", "RewardsHint", Command.Hints);
    }

    private static void Hint(Transform group, string icon, string name, Command action)
    {
        group.Find(icon).gameObject.SetActive(false);
        var text = group.Find(name).GetComponent<TMPro.TMP_Text>();
        if (action == Command.Hints) text.text = "Show objective markers for 10 seconds.";
        text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        text.enableAutoSizing = true;
        text.fontSizeMin = 18;
        text.fontSizeMax = 36;
        float width = Mathf.Clamp(GameControls.Label(action).Length * 23 + 72, 90, 328);
        float words = Mathf.Min(1040, text.GetPreferredValues(text.text, 1200, 100).x + 14);
        Keycap(group, action, -(words + 26) / 2, 0, width, 80);
        text.rectTransform.sizeDelta = new Vector2(words, 100);
        text.rectTransform.anchoredPosition = new Vector2((width + 26) / 2, 0);
    }

    private static void Keycap(Transform group, Command action, float x, float y, float width, float height)
    {
        string name = "Keycap " + action;
        var cap = group.Find(name) as RectTransform;
        if (!cap)
        {
            cap = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            cap.SetParent(group, false);
            cap.gameObject.layer = group.gameObject.layer;
            var face = cap.gameObject.AddComponent<UnityEngine.UI.Image>();
            face.raycastTarget = false;
            face.color = new Color32(240, 244, 250, 255);
            var shadow = cap.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectDistance = new Vector2(0, -5);
            shadow.effectColor = new Color32(121, 134, 154, 255);
            var label = new GameObject("Binding", typeof(RectTransform)).AddComponent<TMPro.TextMeshProUGUI>();
            label.transform.SetParent(cap, false);
            label.gameObject.layer = cap.gameObject.layer;
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(7, 2);
            label.rectTransform.offsetMax = new Vector2(-7, -2);
            label.font = PosterTypography.Display;
            label.color = new Color32(17, 24, 36, 255);
            label.alignment = TMPro.TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 10;
            label.fontSizeMax = height * .52f;
            label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            label.richText = false;
        }
        cap.anchoredPosition = new Vector2(x, y);
        cap.sizeDelta = new Vector2(width, height);
        cap.GetComponentInChildren<TMPro.TMP_Text>(true).text = GameControls.Label(action);
    }

    private IEnumerator ShowPanel()
    {
        tutorialPanel.SetActive(true);
        RefreshKeycaps();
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
