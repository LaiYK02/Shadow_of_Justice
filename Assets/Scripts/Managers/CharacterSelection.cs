using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class CharacterSelection : MonoBehaviour
{
    private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
    private static readonly int Salute = Animator.StringToHash("Base Layer.Salute");
    private static readonly int Talking = Animator.StringToHash("IsTalking");
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorProperty = Shader.PropertyToID("_Color");
    private static readonly Color RegularPlate = new(0.06f, 0.11f, 0.16f, 0.96f);
    private static readonly Color FocusedPlate = new(1f, 0.8f, 0.43f);

    [Serializable]
    private sealed class Preview
    {
        public Animator animator;
        public Renderer body;
        public Image plate;
        public Image accent;

        private Vector3 originalScale;
        private float emphasis;
        private bool selected;

        public void Initialize()
        {
            originalScale = animator.transform.localScale;
            animator.gameObject.SetActive(false);
        }

        public void AnimateFocus()
        {
            float target = selected ? 1f : 0f;
            if (emphasis == target) return;
            emphasis = Mathf.MoveTowards(emphasis, target, Time.unscaledDeltaTime / 0.18f);
            float t = Mathf.SmoothStep(0f, 1f, emphasis);
            animator.transform.localScale = originalScale * (1f + 0.045f * t);
            plate.transform.localScale = Vector3.one * (1f + 0.08f * t);
        }

        public void Focus(bool focused, bool talk, bool dim = false)
        {
            selected = focused;
            animator.SetBool(Talking, focused && talk);
            plate.color = focused ? FocusedPlate : RegularPlate;
            plate.GetComponentInChildren<TMPro.TMP_Text>().color = focused ? RegularPlate : Color.white;
            accent.color = RegularPlate;
            accent.enabled = focused;

            var materials = body.sharedMaterials;
            var properties = new MaterialPropertyBlock();
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (!material) continue;
                int colorId = material.HasProperty(BaseColor) ? BaseColor : ColorProperty;
                if (!material.HasProperty(colorId)) continue;

                body.GetPropertyBlock(properties, i);
                Color original = material.GetColor(colorId);
                Color tint = focused ? Color.Lerp(original, Color.white, 0.22f) : original;
                if (dim) tint *= new Color(0.52f, 0.52f, 0.52f, 1f);
                properties.SetColor(colorId, tint);
                body.SetPropertyBlock(properties, i);
            }
        }
    }

    [SerializeField] private GameObject menuContent;
    [SerializeField] private GameObject selectionPanel;
    [SerializeField] private CanvasGroup blackScreen;
    [SerializeField] private Camera menuCamera;
    [SerializeField] private Camera selectionCamera;
    [SerializeField] private AudioListener menuListener;
    [SerializeField] private AudioListener selectionListener;
    [SerializeField] private Preview male;
    [SerializeField] private Preview female;
    [SerializeField, Min(0.1f)] private float fadeDuration = 0.45f;

    private Action loadGame;
    private PlayableCharacter? hovered;
    private Vector2 lastPointerPosition;
    private bool choosing;

    private void Awake()
    {
        selectionCamera.enabled = false;
        selectionListener.enabled = false;
        selectionPanel.SetActive(false);
        blackScreen.alpha = 0f;
        blackScreen.gameObject.SetActive(false);
        male.Initialize();
        female.Initialize();
    }

    public void Show(Action onConfirmed)
    {
        if (loadGame != null)
            return;

        loadGame = onConfirmed;
        StartCoroutine(RevealSelection());
    }

    private IEnumerator RevealSelection()
    {
        yield return FadeBlackScreen(1f);

        menuContent.SetActive(false);
        menuCamera.enabled = false;
        menuListener.enabled = false;
        selectionCamera.enabled = true;
        selectionListener.enabled = true;
        selectionPanel.SetActive(true);
        ResetPreview(male);
        ResetPreview(female);

        yield return null;
        yield return FadeBlackScreen(0f);
        blackScreen.gameObject.SetActive(false);
        lastPointerPosition = Mouse.current?.position.ReadValue() ?? Vector2.zero;
        choosing = true;
    }

    private static void ResetPreview(Preview preview)
    {
        preview.animator.gameObject.SetActive(true);
        preview.animator.Play(Idle, 0, 0f);
        preview.Focus(false, false);
    }

    private void Update()
    {
        if (!selectionPanel.activeInHierarchy)
            return;
        male.AnimateFocus();
        female.AnimateFocus();
        Mouse mouse = Mouse.current;
        if (!choosing || mouse == null)
            return;

        Vector2 position = mouse.position.ReadValue();
        bool clicked = mouse.leftButton.wasPressedThisFrame;
        if (position == lastPointerPosition && !clicked)
            return;

        lastPointerPosition = position;
        Rect viewport = selectionCamera.pixelRect;
        PlayableCharacter? next = viewport.Contains(position)
            ? position.x < viewport.center.x ? PlayableCharacter.Male : PlayableCharacter.Female
            : null;
        if (hovered != next)
        {
            hovered = next;
            male.Focus(hovered == PlayableCharacter.Male, true, hovered == PlayableCharacter.Female);
            female.Focus(hovered == PlayableCharacter.Female, true, hovered == PlayableCharacter.Male);
            if (hovered.HasValue)
                GameSoundEffects.Instance?.PlayHover();
        }

        if (clicked && next.HasValue)
            StartCoroutine(Confirm(next.Value));
    }

    private IEnumerator Confirm(PlayableCharacter choice)
    {
        choosing = false;
        GameSoundEffects.Instance?.PlayPress();
        bool isFemale = choice == PlayableCharacter.Female;
        male.Focus(!isFemale, false, isFemale);
        female.Focus(isFemale, false, !isFemale);
        Animator animator = isFemale ? female.animator : male.animator;
        PlayerCharacterAppearance.SelectedCharacter = choice;

        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.CrossFadeInFixedTime(Salute, 0.12f, 0, 0f);
        yield return null;
        // Follow the selected officer's clip through the blend and the full hand return.
        while (animator.isActiveAndEnabled)
        {
            var state = animator.IsInTransition(0)
                ? animator.GetNextAnimatorStateInfo(0)
                : animator.GetCurrentAnimatorStateInfo(0);
            if (state.fullPathHash != Salute || state.normalizedTime >= 1f) break;
            yield return null;
        }
        yield return FadeBlackScreen(1f);
        yield return null;
        loadGame?.Invoke();
    }

    private IEnumerator FadeBlackScreen(float targetAlpha)
    {
        float startAlpha = blackScreen.alpha;
        blackScreen.gameObject.SetActive(true);
        for (float elapsed = 0; elapsed < fadeDuration; elapsed += Time.unscaledDeltaTime)
        {
            blackScreen.alpha = Mathf.SmoothStep(startAlpha, targetAlpha, elapsed / fadeDuration);
            yield return null;
        }

        blackScreen.alpha = targetAlpha;
    }
}
