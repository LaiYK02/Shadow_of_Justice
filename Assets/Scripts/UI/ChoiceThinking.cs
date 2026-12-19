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
    [SerializeField] private TypewriterEffect thought;
    [SerializeField] private Button[] buttons = new Button[2];
    [SerializeField] private TMP_Text[] labels = new TMP_Text[2];
    [SerializeField] private RawImage[] bands = new RawImage[2];
    [SerializeField] private GameObject thoughtStrip;
    private readonly string[] thoughts = new string[2];
    private int displayed = -1;
    private int hovered = -1;

    internal static void Show(GameObject panel, Button left, Button right, string leftThought, string rightThought)
    {
        PanelButtonFocus.Begin(left);
        panel.SetActive(true);
        var choice = panel.GetComponent<ChoiceThinking>();
        panel.transform.SetAsLastSibling();
        choice.thoughts[0] = leftThought;
        choice.thoughts[1] = rightThought;
        choice.hovered = choice.displayed = -1;
        choice.thoughtStrip.SetActive(false);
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
