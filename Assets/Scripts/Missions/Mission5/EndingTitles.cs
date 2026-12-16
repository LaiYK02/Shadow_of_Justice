using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class EndingTitles : MonoBehaviour
{
    private Image black;
    private TextMeshProUGUI text;
    private Image strip;

    internal static EndingTitles Create(TMP_FontAsset font)
    {
        var root = new GameObject("Finale", typeof(Canvas), typeof(CanvasScaler));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 31000;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var titles = root.AddComponent<EndingTitles>();
        titles.black = titles.Panel("Fade", Color.clear);
        var rect = titles.black.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        titles.strip = titles.Panel("Walk prompt", new Color32(8, 20, 32, 226));
        titles.strip.rectTransform.sizeDelta = new Vector2(710, 76);
        titles.strip.gameObject.SetActive(false);
        titles.text = new GameObject("Titles", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        titles.text.transform.SetParent(root.transform, false);
        titles.text.font = font;
        titles.text.alignment = TextAlignmentOptions.Center;
        titles.text.raycastTarget = false;
        titles.text.fontSize = 35;
        titles.text.fontStyle = FontStyles.Bold;
        titles.text.rectTransform.sizeDelta = new Vector2(700, 76);
        titles.text.text = "";
        return titles;
    }

    private Image Panel(string label, Color color)
    {
        var image = new GameObject(label, typeof(RectTransform)).AddComponent<Image>();
        image.transform.SetParent(transform, false);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    internal void Prompt(string message)
    {
        strip.gameObject.SetActive(message != null);
        var pos = Vector2.down * (((RectTransform)transform).rect.height * 0.38f);
        strip.rectTransform.anchoredPosition = text.rectTransform.anchoredPosition = pos;
        text.text = message?.Replace(" W ", " <color=#FFD174>W</color> ") ?? "";
    }

    internal IEnumerator Fade(float alpha, float seconds)
    {
        var initial = black.color.a;
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / seconds)
        {
            black.color = new Color(0, 0, 0, Mathf.SmoothStep(initial, alpha, t));
            yield return null;
        }
        black.color = new Color(0, 0, 0, alpha);
    }

    internal IEnumerator Credits(bool good)
    {
        text.font = PosterTypography.Display;
        var rect = text.rectTransform;
        var size = ((RectTransform)transform).rect.size;
        rect.sizeDelta = new Vector2(size.x * 0.92f, 1550);
        rect.anchoredPosition = Vector2.zero;
        text.fontStyle = FontStyles.Normal;
        text.fontSize = 38;
        text.text = "<color=#FFD174><size=64>" + (good ? "JUSTICE ABOVE ALL" : "THE LAW BETRAYED") + "</size></color>";
        for (float t = 0; t < 1; t += Time.deltaTime)
        {
            text.alpha = t;
            yield return null;
        }
        yield return new WaitForSeconds(2.3f);
        text.alpha = 1;
        text.text += "\n\n\n\n<size=54>SHADOW OF JUSTICE</size>\n\n\n" +
            "<color=#FFD174>DESIGNED BY</color>\n\nLai Yong Kang\nTheneswaran A/L Vijian\n" +
            "Nik Muhammad Yusri Bin Muhammad\nFatin Aqilah Binti Mohamad Fadilah\n\n\n" +
            "<color=#FFD174>BITU 3923</color>\nWorkshop 2\nUniversiti Teknikal Malaysia Melaka\n\n\n" +
            "<color=#FFD174>KEDAULATAN UNDANG-UNDANG</color>\nThe Rule of Law\n\n\nThank you for playing";
        float height = text.preferredHeight;
        rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
        for (float y = 0; y < size.y / 2 + height + 60; y += Time.deltaTime * 72)
        {
            rect.anchoredPosition = Vector2.up * (y - height / 2 + 40);
            yield return null;
        }
        yield return new WaitForSeconds(1);
    }
}
