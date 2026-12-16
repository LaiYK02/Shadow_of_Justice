using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class SaveCombatTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private GameObject tooltip;

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (GetComponent<Button>().interactable)
            return;

        if (tooltip == null)
            CreateTooltip();
        tooltip.SetActive(true);
    }

    public void OnPointerExit(PointerEventData eventData) => Hide();
    private void OnDisable() => Hide();

    private void Hide()
    {
        if (tooltip != null)
            tooltip.SetActive(false);
    }

    private void CreateTooltip()
    {
        var label = GetComponentInChildren<TMP_Text>(true);
        tooltip = new GameObject("Combat Save Hint", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)tooltip.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(16f, 0f);
        var background = tooltip.GetComponent<Image>();
        background.color = new Color32(10, 22, 33, 245);
        background.raycastTarget = false;

        var text = Instantiate(label, rect, false);
        text.font = TMP_Settings.defaultFontAsset;
        text.text = "Cannot save during combat";
        text.enableAutoSizing = false;
        text.fontSize = 24f;
        text.color = new Color32(244, 248, 251, 255);
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
        rect.sizeDelta = text.GetPreferredValues() + new Vector2(36f, 22f);
    }
}
