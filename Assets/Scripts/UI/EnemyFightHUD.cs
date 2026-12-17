using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class EnemyFightHUD
{
    private readonly CharacterCombat combat;
    private readonly PlayerHUDController hud;
    private readonly Canvas marker;
    private readonly RectTransform bar;
    private readonly TextMeshProUGUI warning;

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

    internal void Refresh(bool visible)
    {
        visible &= !hud || hud.IsVisible;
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
        if (bar) bar.gameObject.SetActive(false);
        if (warning) warning.gameObject.SetActive(false);
    }
}
