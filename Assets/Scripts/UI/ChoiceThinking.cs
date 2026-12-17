using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

// The shared panel's lifetime also covers cancelled and restored choices.
[DisallowMultipleComponent]
public sealed class ChoiceThinking : MonoBehaviour
{
    private static readonly int Thinking = Animator.StringToHash("IsThinking");
    private Animator player;
    private TypewriterEffect thought;
    private Texture2D vignette, fade;
    private readonly Button[] buttons = new Button[2];
    private readonly TMP_Text[] labels = new TMP_Text[2];
    private readonly RawImage[] bands = new RawImage[2];
    private GameObject thoughtStrip;
    private readonly string[] thoughts = new string[2];
    private int displayed = -1;
    private int hovered = -1;

    internal static void Show(GameObject panel, Button left, Button right, string leftThought, string rightThought)
    {
        PanelButtonFocus.Begin(left);
        panel.SetActive(true);
        var choice = panel.GetComponent<ChoiceThinking>();
        if (!choice.thought) choice.Build(left, right);
        choice.thoughts[0] = leftThought;
        choice.thoughts[1] = rightThought;
        choice.hovered = choice.displayed = -1;
        choice.thoughtStrip.SetActive(false);
    }

    private void Build(Button left, Button right)
    {
        // Keep the centre clear so both actors stay visible against bright scenery.
        GetComponent<Image>().enabled = false;
        transform.SetAsLastSibling();
        vignette = Gradient(true);
        fade = Gradient(false);
        var edges = Layer("Vignette", transform, vignette, Vector2.zero, Vector2.one);
        edges.transform.SetAsFirstSibling();
        Layout(0, left);
        Layout(1, right);

        var strip = Layer("Inner voice", transform, fade, new Vector2(.12f,.81f), new Vector2(.88f,.92f));
        thoughtStrip = strip.gameObject;
        strip.color = new Color(.025f, .035f, .055f, .88f);
        var text = new GameObject("Thought", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        text.transform.SetParent(strip.transform, false);
        Stretch(text.rectTransform, new Vector2(.09f,.05f), new Vector2(.91f,.95f));
        Format(text, 29);
        text.color = new Color32(255, 233, 190, 255);
        thought = text.gameObject.AddComponent<TypewriterEffect>();
    }

    private void Layout(int index, Button button)
    {
        buttons[index] = button;
        Stretch((RectTransform)button.transform, new Vector2(index * .5f, 0), new Vector2((index+1)*.5f, 1));
        button.transition = Selectable.Transition.None;
        button.image.sprite = null;
        button.image.overrideSprite = null;
        button.image.color = Color.clear;
        button.image.raycastTarget = true;
        if (button.TryGetComponent<Outline>(out var outline)) outline.enabled = false;
        var label = labels[index] = button.GetComponentInChildren<TMP_Text>(true);
        var band = bands[index] = Layer("Option", button.transform, fade,
            new Vector2(.015f,.095f), new Vector2(.985f,.205f));
        band.transform.SetAsFirstSibling();
        Stretch(label.rectTransform, new Vector2(.09f,.105f), new Vector2(.91f,.195f));
        Format(label, 37);
        Highlight(index, false, 1);
    }

    private static void Format(TMP_Text text, float size)
    {
        text.font = PosterTypography.Display;
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMin = 17;
        text.fontSizeMax = size;
        text.raycastTarget = false;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static RawImage Layer(string label, Transform parent, Texture texture, Vector2 min, Vector2 max)
    {
        var layer = new GameObject(label, typeof(RectTransform)).AddComponent<RawImage>();
        layer.transform.SetParent(parent, false);
        Stretch(layer.rectTransform, min, max);
        layer.texture = texture;
        layer.raycastTarget = false;
        return layer;
    }

    private static Texture2D Gradient(bool radial)
    {
        const int width = 256;
        int height = radial ? 144 : 48;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float u = Mathf.Abs(2f*x/(width-1)-1), v = Mathf.Abs(2f*y/(height-1)-1);
            float alpha = radial
                ? Mathf.SmoothStep(0, .9f, Mathf.InverseLerp(.2f, 1.35f, Mathf.Sqrt(u*u+v*v)))
                : Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.55f, 1, u)) *
                  Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.5f, 1, v));
            texture.SetPixel(x, y, radial ? new Color(.01f,.015f,.035f,alpha) : new Color(1,1,1,alpha));
        }
        texture.Apply(false, true);
        return texture;
    }

    private void LateUpdate()
    {
        if (!thought) return;
        // Unlocking the cursor can place it over a half without any player input.
        var mouse = Mouse.current;
        if (mouse != null)
        {
            var position = mouse.position.ReadValue();
            if (mouse.delta.ReadValue().sqrMagnitude > 0 || mouse.leftButton.wasPressedThisFrame)
            {
                hovered = RectTransformUtility.RectangleContainsScreenPoint(
                    (RectTransform)transform, position) ? (position.x < Screen.width * .5f ? 0 : 1) : -1;
            }
        }
        var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
        int focus = selected == buttons[0].gameObject ? 0 :
                    selected == buttons[1].gameObject ? 1 : hovered;
        float blend = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
        for (int i = 0; i < 2; i++)
            Highlight(i, focus == i, blend);

        if (focus == displayed) return;
        displayed = focus;
        thoughtStrip.SetActive(focus >= 0);
        if (focus >= 0) thought.StartTyping(thoughts[focus], .022f);
    }

    private void Highlight(int index, bool focus, float blend)
    {
        var tint = focus ? new Color(.48f,.045f,.09f,.92f) : new Color(.02f,.03f,.05f,.7f);
        bands[index].color = Color.Lerp(bands[index].color, tint, blend);
        labels[index].color = Color.Lerp(labels[index].color, focus ? new Color(1,.84f,.5f) : Color.white, blend);
    }

    private void OnDestroy()
    {
        if (vignette) Destroy(vignette);
        if (fade) Destroy(fade);
    }

    private void OnEnable()
    {
        hovered = -1;
        if (thought)
            for (int i = 0; i < 2; i++) Highlight(i, false, 1);
        var appearance = FindFirstObjectByType<PlayerCharacterAppearance>();
        if (appearance == null)
            return;

        player = appearance.GetComponentInChildren<Animator>();
        if (player != null)
            player.SetBool(Thinking, true);
    }

    private void OnDisable()
    {
        if (player != null)
            player.SetBool(Thinking, false);
        player = null;
    }
}
