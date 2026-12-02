using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class MenuUIAudioFeedback : MonoBehaviour,
    IPointerEnterHandler,
    IPointerDownHandler
{
    private Selectable control;

    private void Awake() => control = GetComponent<Selectable>();

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (control == null || control.IsInteractable())
            GameSoundEffects.Instance?.PlayHover();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left &&
            (control == null || control.IsInteractable()))
            GameSoundEffects.Instance?.PlayPress();
    }
}
