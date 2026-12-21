using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Keep overlay input in screen coordinates while fitting the HUD and cameras together.
[DefaultExecutionOrder(-500)]
public sealed class GameFrame : MonoBehaviour
{
    private static readonly Vector2 DesignSize = new Vector2(1920, 1080);
    private Camera[] cameras;
    private Vector2Int lastSize;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= FitScene;
        SceneManager.sceneLoaded += FitScene;
    }

    private static void FitScene(Scene scene, LoadSceneMode mode)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            if (!root.TryGetComponent<Canvas>(out var canvas) ||
                canvas.renderMode != RenderMode.ScreenSpaceOverlay ||
                !root.TryGetComponent<CanvasScaler>(out var scaler))
                continue;

            CreateContent(scaler);

            AddBar(root.transform, Vector2.zero, new Vector2(1, .5f), Vector2.zero, Vector2.down * 540);
            AddBar(root.transform, new Vector2(0, .5f), Vector2.one, Vector2.up * 540, Vector2.zero);
            AddBar(root.transform, Vector2.zero, new Vector2(.5f, 1), Vector2.zero, Vector2.left * 960);
            AddBar(root.transform, new Vector2(.5f, 0), Vector2.one, Vector2.right * 960, Vector2.zero);

            var controller = root.AddComponent<GameFrame>();
            controller.cameras = FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            controller.Update();
        }
    }

    internal static RectTransform CreateContent(CanvasScaler scaler, Vector2? referenceSize = null)
    {
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = referenceSize ?? DesignSize;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var content = new GameObject("16x9 Content", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(scaler.transform, false);
        content.sizeDelta = scaler.referenceResolution;
        // Keep authored anchors and sibling order, including hidden panels.
        while (scaler.transform.GetChild(0) != content)
            scaler.transform.GetChild(0).SetParent(content, false);
        return content;
    }

    private static void AddBar(Transform parent, Vector2 min, Vector2 max, Vector2 start, Vector2 end)
    {
        var image = new GameObject("Black bar", typeof(Image)).GetComponent<Image>();
        image.color = Color.black;
        var rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = start;
        rect.offsetMax = end;
    }

    private void Update()
    {
        var size = new Vector2Int(Screen.width, Screen.height);
        if (size == lastSize || size.x <= 0 || size.y <= 0) return;
        lastSize = size;
        float ratio = size.x * DesignSize.y / (size.y * DesignSize.x);
        float width = Mathf.Min(1, 1 / ratio);
        float height = Mathf.Min(1, ratio);
        var viewport = new Rect((1 - width) / 2, (1 - height) / 2, width, height);
        foreach (var camera in cameras)
            if (camera && camera.cameraType == CameraType.Game && !camera.targetTexture)
                camera.rect = viewport;
    }
}
