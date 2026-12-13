using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Keep the panel neutral until the player navigates. With no selected object
// Unity has no recipient for the first move, so supply one on that input only.
public sealed class PanelButtonFocus : MonoBehaviour
{
    private Button entry;
    private int openedFrame;

    public static void Begin(Button navigationEntry)
    {
        var events = EventSystem.current;
        if (events == null)
            return;

        events.SetSelectedGameObject(null);
        if (!events.TryGetComponent(out PanelButtonFocus focus))
            focus = events.gameObject.AddComponent<PanelButtonFocus>();

        focus.entry = navigationEntry;
        focus.openedFrame = Time.frameCount;
    }

    private void LateUpdate()
    {
        var events = EventSystem.current;
        if (!entry || !entry.isActiveAndEnabled || !entry.IsInteractable() ||
            events == null || events.currentSelectedGameObject != null ||
            Time.frameCount == openedFrame || !events.sendNavigationEvents)
            return;

        if (events.currentInputModule is InputSystemUIInputModule input &&
            input.move?.action?.WasPressedThisFrame() == true)
            entry.Select();
    }
}
