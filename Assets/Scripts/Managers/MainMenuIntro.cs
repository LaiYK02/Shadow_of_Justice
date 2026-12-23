using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class MainMenuIntro : MonoBehaviour
{
    [SerializeField] private CanvasGroup overlay;
    [SerializeField] private CanvasGroup universityLogo;
    [SerializeField] private CanvasGroup facultyLogo;
    [SerializeField] private CanvasGroup projectCard;
    [SerializeField] private GameObject skipHint;
    [SerializeField] private CanvasGroup menuContent;

    [SerializeField, Min(0f)] private float cardFadeDuration = 0.5f;
    [SerializeField, Min(0f)] private float logoHoldDuration = 2f;
    [SerializeField, Min(0f)] private float projectHoldDuration = 35f;
    [SerializeField, Min(0f)] private float menuFadeDuration = 0.75f;
    [SerializeField, Min(0f)] private float hintDuration = 3f;

    private Action onFinished;
    private bool canSkip;
    private float hideHintAt;
    internal static bool SkipNextIntro { get; set; }

    public void Play(Action finished)
    {
        bool skip = SkipNextIntro;
        SkipNextIntro = false;

        if (overlay == null || universityLogo == null || facultyLogo == null ||
            projectCard == null || skipHint == null || menuContent == null)
        {
            Debug.LogError("MainMenuIntro: Assign the intro UI and menu content.", this);
            finished?.Invoke();
            return;
        }

        string keys = $"{GameControls.Label(Command.Dodge)} or {GameControls.Label(Command.Pause)}";
        foreach (var text in overlay.GetComponentsInChildren<TMPro.TMP_Text>(true))
            if (text.name == "SkipHint" || text.name == "ContinuePrompt")
            {
                text.text = text.name == "SkipHint" ? keys + " to skip" : "Press " + keys + " to continue";
                text.enableAutoSizing = true;
                text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            }
        onFinished = finished;
        menuContent.alpha = 0f;
        menuContent.interactable = false;
        menuContent.blocksRaycasts = false;
        overlay.alpha = 1f;
        universityLogo.alpha = 0f;
        facultyLogo.alpha = 0f;
        projectCard.alpha = 0f;
        universityLogo.gameObject.SetActive(false);
        facultyLogo.gameObject.SetActive(false);
        projectCard.gameObject.SetActive(false);
        skipHint.SetActive(false);
        overlay.gameObject.SetActive(true);
        canSkip = true;
        StartCoroutine(skip ? RevealMenu(skipFade: true) : PlayCards());
    }

    private void Update()
    {
        if (!canSkip)
            return;

        Keyboard keyboard = Keyboard.current;
        if (GameControls.Pressed(Command.Dodge) || GameControls.Pressed(Command.Pause))
        {
            StopAllCoroutines();
            StartCoroutine(RevealMenu());
            return;
        }

        // The project card has a persistent continue prompt of its own.
        if (projectCard.gameObject.activeSelf)
            return;

        Mouse mouse = Mouse.current;
        bool pointerActivity = mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 0f ||
            mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
        if (pointerActivity || (keyboard != null && keyboard.anyKey.wasPressedThisFrame))
        {
            hideHintAt = Time.unscaledTime + hintDuration;
            skipHint.SetActive(true);
        }
        else if (skipHint.activeSelf && Time.unscaledTime >= hideHintAt)
        {
            skipHint.SetActive(false);
        }
    }

    private IEnumerator PlayCards()
    {
        yield return ShowCard(universityLogo, logoHoldDuration);
        yield return ShowCard(facultyLogo, logoHoldDuration);
        skipHint.SetActive(false);
        yield return ShowCard(projectCard, projectHoldDuration);
        yield return RevealMenu();
    }

    private IEnumerator ShowCard(CanvasGroup card, float holdDuration)
    {
        card.gameObject.SetActive(true);
        yield return Fade(card, 1f, cardFadeDuration);
        yield return new WaitForSecondsRealtime(holdDuration);
        yield return Fade(card, 0f, cardFadeDuration);
        card.gameObject.SetActive(false);
    }

    private IEnumerator RevealMenu(bool skipFade = false)
    {
        canSkip = false;
        skipHint.SetActive(false);
        menuContent.alpha = 1f;
        if (!skipFade)
            yield return Fade(overlay, 0f, menuFadeDuration);

        overlay.gameObject.SetActive(false);
        universityLogo.gameObject.SetActive(false);
        facultyLogo.gameObject.SetActive(false);
        projectCard.gameObject.SetActive(false);
        menuContent.interactable = true;
        menuContent.blocksRaycasts = true;
        onFinished?.Invoke();
        onFinished = null;
    }

    private static IEnumerator Fade(CanvasGroup group, float target, float duration)
    {
        float start = group.alpha;
        for (float elapsed = 0f; elapsed < duration;)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, elapsed / duration));
        }
        group.alpha = target;
    }
}
