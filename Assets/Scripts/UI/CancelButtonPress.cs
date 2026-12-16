using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class CancelButtonPress : MonoBehaviour, IPointerUpHandler
{
    private bool clearOnClick;

    internal static void ClearMouseFocusAfterClick(Button button)
    {
        if (!button.TryGetComponent<CancelButtonPress>(out var handler))
            handler = button.gameObject.AddComponent<CancelButtonPress>();
        handler.clearOnClick = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= Attach;
        SceneManager.sceneLoaded += Attach;
    }

    private static void Attach(Scene scene, LoadSceneMode mode)
    {
        // Include hidden panels and buttons created during Awake. Later clones inherit this handler.
        foreach (var root in scene.GetRootGameObjects())
            foreach (var button in root.GetComponentsInChildren<Button>(true))
                if (!button.TryGetComponent<CancelButtonPress>(out _))
                    button.gameObject.AddComponent<CancelButtonPress>();
    }

    public void OnPointerUp(PointerEventData data)
    {
        // Selectable takes focus on press, even if the release won't produce a click.
        if (data.button != PointerEventData.InputButton.Left || data.selectedObject != gameObject)
            return;

        var hit = data.pointerCurrentRaycast.gameObject;
        // Shop buttons stay visible after clicks. Let hover alone drive their mouse highlight.
        if (clearOnClick || ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) != gameObject)
            data.selectedObject = null;
    }
}
