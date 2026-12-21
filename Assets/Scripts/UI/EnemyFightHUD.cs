using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class EnemyFightHUD
{
    private const float ComboWindow = 1.5f;
    private const float FadeDuration = .25f;
    private const float FinalHitDuration = .65f;
    private readonly CharacterCombat combat;
    private readonly PlayerHUDController hud;
    private readonly Canvas marker;
    private readonly RectTransform bar;
    private readonly TextMeshProUGUI warning;
    private readonly TextMeshProUGUI damage;
    private float damageTotal;
    private float lastHit;
    internal bool ShowingFinalHit => damageTotal > 0 && combat && combat.IsDefeated;

    internal EnemyFightHUD(string enemyName, CharacterCombat enemy, Canvas overhead, Transform parent)
    {
        combat = enemy;
        marker = overhead;
        hud = Object.FindFirstObjectByType<PlayerHUDController>();
        var slider = enemy.HealthBar;
        slider.interactable = false;
        slider.transition = Selectable.Transition.None;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        bar = (RectTransform)slider.transform;
        bar.SetParent(parent, false);
        bar.localRotation = Quaternion.identity;
        bar.localScale = Vector3.one;
        bar.anchorMin = new Vector2(.22f, 0);
        bar.anchorMax = new Vector2(.78f, 0);
        // Leave the lower strip free for the reputation meter.
        bar.offsetMin = new Vector2(0, 104);
        bar.offsetMax = new Vector2(0, 130);
        foreach (var graphic in bar.GetComponentsInChildren<Graphic>())
            graphic.raycastTarget = false;
        var plate = new GameObject("Name plate", typeof(RectTransform)).AddComponent<Image>();
        plate.transform.SetParent(bar, false);
        plate.color = new Color32(12, 19, 29, 218);
        plate.raycastTarget = false;
        var title = Label("Opponent", plate.transform, 32);
        title.text = enemyName == "SuspiciousPerson" ? "Suspicious Person" : enemyName;
        title.alignment = TextAlignmentOptions.MidlineLeft;
        var rect = plate.rectTransform;
        rect.anchorMin = rect.anchorMax = Vector2.up;
        rect.pivot = rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(title.preferredWidth + 36, 44);
        title.rectTransform.anchorMin = Vector2.zero;
        title.rectTransform.anchorMax = Vector2.one;
        title.rectTransform.offsetMin = new Vector2(12, 0);
        title.rectTransform.offsetMax = Vector2.zero;

        damage = Label("Damage total", bar, 38);
        damage.alignment = TextAlignmentOptions.MidlineRight;
        damage.color = new Color32(255, 217, 121, 255);
        var number = damage.rectTransform;
        number.anchorMin = number.anchorMax = Vector2.one;
        number.pivot = Vector2.right;
        number.anchoredPosition = new Vector2(-4, 4);
        number.sizeDelta = new Vector2(180, 48);
        damage.gameObject.SetActive(false);

        warning = Label("Attack warning", parent, 68);
        warning.text = "!";
        warning.alignment = TextAlignmentOptions.Center;
        warning.rectTransform.sizeDelta = new Vector2(100, 100);
        warning.gameObject.SetActive(false);
    }

    private static TextMeshProUGUI Label(string name, Transform parent, int size)
    {
        var text = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        text.transform.SetParent(parent, false);
        text.font = PosterTypography.Display;
        text.fontSize = size;
        text.raycastTarget = false;
        text.outlineColor = new Color32(15, 18, 25, 255);
        text.outlineWidth = .25f;
        return text;
    }

    internal void ShowDamage(float amount)
    {
        if (Time.time - lastHit >= ComboWindow)
            damageTotal = 0;
        damageTotal += amount;
        lastHit = Time.time;
        damage.SetText("{0}", Mathf.RoundToInt(damageTotal));
        damage.alpha = 1;
        damage.gameObject.SetActive(true);
    }

    internal void Refresh(bool visible)
    {
        visible &= !hud || hud.IsVisible;
        if (damageTotal > 0)
        {
            float age = Time.time - lastHit;
            float remaining = (ShowingFinalHit ? FinalHitDuration : ComboWindow) - age;
            // Let the finishing number linger briefly unless a mission overlay takes over.
            if (ShowingFinalHit && (!visible || remaining <= 0))
            {
                Hide();
                return;
            }
            if (remaining <= 0)
            {
                damageTotal = 0;
                damage.gameObject.SetActive(false);
            }
            else
            {
                damage.alpha = Mathf.Clamp01(remaining / FadeDuration);
                damage.rectTransform.localScale = Vector3.one * Mathf.SmoothStep(1.16f, 1f, age / .14f);
            }
        }
        bar.gameObject.SetActive(visible);
        var camera = marker.worldCamera;
        if (!visible || !combat.IsAttacking || !camera)
        {
            warning.gameObject.SetActive(false);
            return;
        }
        Vector3 point = camera.WorldToScreenPoint(marker.transform.position);
        warning.gameObject.SetActive(point.z > 0);
        var rect = warning.rectTransform;
        rect.position = new Vector3(point.x, point.y, 0);
        bool danger = combat.IsAttackHitWindowOpen() || combat.IsRangedAttackAtReleaseFrame();
        rect.localScale = Vector3.one * (danger ? 1.28f : 1f);
        warning.color = danger ? new Color32(255, 37, 26, 255) : new Color32(222, 48, 55, 255);
    }

    internal void Hide()
    {
        damageTotal = 0;
        if (damage) damage.gameObject.SetActive(false);
        if (bar) bar.gameObject.SetActive(false);
        if (warning) warning.gameObject.SetActive(false);
    }
}
