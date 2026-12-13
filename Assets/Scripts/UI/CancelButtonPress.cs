using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class CancelButtonPress : MonoBehaviour, IPointerUpHandler
{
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
        if (ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) != gameObject)
            data.selectedObject = null;
    }
}
