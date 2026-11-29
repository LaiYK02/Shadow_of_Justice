using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerRecoveryOverlay : MonoBehaviour
{
    [SerializeField] private CanvasGroup deathBanner;
    [SerializeField] private CanvasGroup blackScreen;
    [SerializeField] private CanvasGroup healingEffect;

    private Coroutine healingAnimation;

    internal void ShowDeath(float alpha)
    {
        deathBanner.alpha = alpha;
        deathBanner.gameObject.SetActive(alpha > 0f);
    }

    internal void ShowBlack(float alpha)
    {
        blackScreen.alpha = alpha;
        blackScreen.gameObject.SetActive(alpha > 0f);
    }

    internal void PlayHealingEffect()
    {
        StopHealingEffect();
        healingAnimation = StartCoroutine(AnimateHealing());
    }

    internal void StopHealingEffect()
    {
        if (healingAnimation != null)
            StopCoroutine(healingAnimation);

        healingAnimation = null;
        healingEffect.gameObject.SetActive(false);
    }

    private IEnumerator AnimateHealing()
    {
        const float duration = 1.15f;
        healingEffect.gameObject.SetActive(true);
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float progress = elapsed / duration;
            healingEffect.alpha = 1f - Mathf.SmoothStep(0f, 1f, (progress - 0.34f) / 0.66f);
            yield return null;
        }

        healingEffect.gameObject.SetActive(false);
        healingAnimation = null;
    }
}
