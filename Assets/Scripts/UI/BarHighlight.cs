using UnityEngine;
using UnityEngine.UI;

// The HUD uses horizontal Filled images, so their rects always span the full stat.
public sealed class BarHighlight : MonoBehaviour
{
    private Slider bar;
    private Image segment;
    private float start, end, changedAt;
    private bool refund;

    internal static void Show(Slider slider, float previous, bool restored)
    {
        if (!slider || !slider.fillRect || !slider.isActiveAndEnabled) return;
        float current = slider.normalizedValue;
        if (restored ? current <= previous : current >= previous) return;
        if (!slider.TryGetComponent(out BarHighlight effect))
        {
            effect = slider.gameObject.AddComponent<BarHighlight>();
            effect.bar = slider;
            effect.segment = new GameObject(restored ? "Energy restored" : "Recent damage",
                typeof(RectTransform)).AddComponent<Image>();
            effect.segment.transform.SetParent(slider.fillRect, false);
            effect.segment.raycastTarget = false;
            effect.segment.enabled = false;
        }

        effect.refund = restored;
        effect.changedAt = Time.time;
        effect.start = previous;
        // Consecutive strikes retain the unexpired portion of the previous loss.
        effect.end = restored ? current : Mathf.Max(previous,
            effect.segment.enabled ? effect.segment.rectTransform.anchorMax.x : 0f);
        effect.enabled = true;
        effect.LateUpdate();
    }

    private void LateUpdate()
    {
        float age = Time.time - changedAt;
        float current = bar.normalizedValue;
        float low = refund ? start : current;
        float high = refund ? Mathf.Min(end, current) : end;
        float progress = Mathf.InverseLerp(0.38f, 0.9f, age);
        if (progress >= 1f || high <= low)
        {
            enabled = false;
            return;
        }

        if (!refund) high = Mathf.Lerp(end, low, progress);
        segment.enabled = true;
        segment.color = refund ? new Color(.72f, 1f, .94f, 1f - progress) : new Color32(255, 218, 67, 255);
        var rect = segment.rectTransform;
        rect.anchorMin = new Vector2(low, 0);
        rect.anchorMax = new Vector2(high, 1);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private void OnDisable()
    {
        if (segment) segment.enabled = false;
        end = 0;
    }
}
