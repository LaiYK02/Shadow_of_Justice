using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class PlayerHealthBarShake : MonoBehaviour
{
    private const float Duration = 0.26f;
    private const float Distance = 8f;

    private RectTransform barRect;
    private Vector2 restingPosition;
    private float shakeEndsAt;

    private void Awake() => barRect = (RectTransform)transform;

    internal void Play()
    {
        if (!isActiveAndEnabled)
            return;

        if (shakeEndsAt == 0f)
            restingPosition = barRect.anchoredPosition;

        shakeEndsAt = Time.unscaledTime + Duration;
        barRect.anchoredPosition = restingPosition + Vector2.right * Distance;
    }

    private void LateUpdate()
    {
        if (shakeEndsAt == 0f)
            return;

        float remaining = Mathf.Clamp01((shakeEndsAt - Time.unscaledTime) / Duration);
        float offset = Mathf.Cos((1f - remaining) * Mathf.PI * 6f) * remaining * Distance;
        barRect.anchoredPosition = restingPosition + Vector2.right * offset;
        if (remaining == 0f)
            shakeEndsAt = 0f;
    }

    private void OnDisable()
    {
        if (shakeEndsAt == 0f)
            return;

        barRect.anchoredPosition = restingPosition;
        shakeEndsAt = 0f;
    }
}
