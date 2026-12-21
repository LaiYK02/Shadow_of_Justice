using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PlayerRecoveryOverlay : MonoBehaviour
{
    [SerializeField] private CanvasGroup deathBanner;
    [SerializeField] private CanvasGroup blackScreen;
    [SerializeField] private CanvasGroup healingEffect;
    [SerializeField] private CanvasGroup damageVignette;

    private Coroutine healingAnimation;
    private Coroutine damageAnimation;

    // This overlay lives under the respawn manager, outside the scene HUD.
    private void Awake() => GameFrame.CreateContent(GetComponent<CanvasScaler>());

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

    internal void PlayDamageVignette()
    {
        if (damageVignette == null)
            return;

        if (damageAnimation != null)
            StopCoroutine(damageAnimation);
        damageAnimation = StartCoroutine(AnimateDamageVignette());
    }

    internal void StopDamageVignette()
    {
        if (damageAnimation != null)
            StopCoroutine(damageAnimation);
        damageAnimation = null;

        if (damageVignette != null)
            damageVignette.gameObject.SetActive(false);
    }

    private IEnumerator AnimateDamageVignette()
    {
        const float holdTime = 0.08f;
        const float fadeTime = 0.42f;
        damageVignette.alpha = 1f;
        damageVignette.gameObject.SetActive(true);
        double start = Time.realtimeSinceStartupAsDouble;
        for (float elapsed = 0f; elapsed < holdTime + fadeTime;
             elapsed = (float)(Time.realtimeSinceStartupAsDouble - start))
        {
            damageVignette.alpha = 1f - Mathf.SmoothStep(0f, 1f, (elapsed - holdTime) / fadeTime);
            yield return null;
        }

        damageVignette.gameObject.SetActive(false);
        damageAnimation = null;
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
