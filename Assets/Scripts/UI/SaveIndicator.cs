using UnityEngine;
using UnityEngine.UI;
using TMPro;

public sealed class SaveIndicator : MonoBehaviour
{
    internal const float SpinDuration = 1.65f;
    internal static void Show() => Create(false);
    internal static void ShowError() => Create(true);

    private RectTransform icon;
    private CanvasGroup group;
    private float elapsed;
    private float duration;

    private static void Create(bool error)
    {
        var existing = FindFirstObjectByType<SaveIndicator>();
        if (existing != null)
            Destroy(existing.gameObject);

        var root = new GameObject("Save Status", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var indicator = root.AddComponent<SaveIndicator>();
        indicator.group = root.GetComponent<CanvasGroup>();
        indicator.group.blocksRaycasts = false;
        indicator.group.alpha = 0;
        indicator.duration = error ? 3f : SpinDuration;
        var rect = new GameObject("Status", typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(root.transform, false);
        rect.anchorMin = rect.anchorMax = Vector2.right;
        if (error)
        {
            rect.sizeDelta = new Vector2(400, 64);
            rect.anchoredPosition = new Vector2(-232, 64);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = PosterTypography.Display;
            text.text = "Save failed. Please retry.";
            text.fontSize = 28;
            text.alignment = TextAlignmentOptions.Center;
            text.outlineWidth = 0.25f;
        }
        else
        {
            indicator.icon = rect;
            rect.sizeDelta = new Vector2(60, 60);
            rect.anchoredPosition = new Vector2(-72, 72);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = Resources.Load<Texture2D>("SaveBadge");
            image.raycastTarget = false;
        }
    }

    private void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        float progress = Mathf.Clamp01(elapsed / duration);
        group.alpha = 0.84f * Mathf.Clamp01(Mathf.Min(elapsed / 0.15f, (duration - elapsed) / 0.32f));
        if (icon != null)
            icon.localRotation = Quaternion.Euler(0, 0, -360f * Mathf.SmoothStep(0, 1, progress));
        if (progress >= 1f)
            Destroy(gameObject);
    }
}
