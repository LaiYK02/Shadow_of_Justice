using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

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
        var content = GameFrame.CreateContent(scaler);
        // Credits enter and leave outside the frame on this higher-order canvas.
        content.gameObject.AddComponent<RectMask2D>();
        var titles = content.gameObject.AddComponent<EndingTitles>();
        titles.black = titles.Panel("Fade", Color.clear);
        var rect = titles.black.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        titles.strip = titles.Panel("Walk prompt", new Color32(8, 20, 32, 226));
        titles.strip.rectTransform.sizeDelta = new Vector2(710, 76);
        titles.strip.gameObject.SetActive(false);
        titles.text = new GameObject("Titles", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        titles.text.transform.SetParent(content, false);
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

    private const string Team =
        "<color=#FFD174><size=34>DESIGNED BY</size></color>\n\n" +
        "Lai Yong Kang\nTheneswaran A/L Vijian\nNik Muhammad Yusri Bin Muhammad\n" +
        "Fatin Aqilah Binti Mohamad Fadilah\n\n\n\n" +
        "<color=#FFD174><size=34>BITU 3923</size></color>\n\nWorkshop 2\n" +
        "Universiti Teknikal Malaysia Melaka\n\n\n\n" +
        "<color=#FFD174>KEDAULATAN UNDANG-UNDANG</color>\nThe Rule of Law";

    private TextMeshProUGUI hint;
    private float previousSpace = float.NegativeInfinity;
    private float hintUntil;
    private bool skip;

    private void Update()
    {
        if (!hint || skip) return;
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        float now = Time.unscaledTime;
        if (GameControls.Pressed(Command.Dodge))
        {
            skip = now - previousSpace <= .45f;
            previousSpace = now;
            hintUntil = now + 3f;
        }
        else if ((keyboard != null && keyboard.anyKey.wasPressedThisFrame) ||
                 (mouse != null && (mouse.leftButton.wasPressedThisFrame ||
                  mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame)))
        {
            previousSpace = float.NegativeInfinity;
            hintUntil = now + 3f;
        }
        hint.alpha = skip ? 0 : Mathf.Clamp01((hintUntil - now) * 4f);
    }

    private TextMeshProUGUI Label(Transform parent, string message, float size, Vector2 bounds)
    {
        var label = new GameObject(message, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.font = text.font;
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.rectTransform.sizeDelta = bounds;
        label.text = message;
        return label;
    }

    private CanvasGroup GameTitle()
    {
        var title = new GameObject("Game title", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<CanvasGroup>();
        title.transform.SetParent(transform, false);
        title.alpha = 0;
        var upper = Label(title.transform, "SHADOW OF", 76, new Vector2(720, 90));
        upper.characterSpacing = 3;
        upper.rectTransform.anchoredPosition = new Vector2(8, 62);
        var lower = Label(title.transform, "JUSTICE", 151, new Vector2(720, 164));
        lower.rectTransform.anchoredPosition = new Vector2(-12, -24);
        upper.gameObject.AddComponent<TitleSweep>();
        lower.gameObject.AddComponent<TitleSweep>();
        return title;
    }

    private IEnumerator FadeGroup(CanvasGroup group, float target, float duration)
    {
        float initial = group.alpha;
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / duration)
        {
            if (skip && target > 0) yield break;
            group.alpha = Mathf.SmoothStep(initial, target, t);
            yield return null;
        }
        group.alpha = target;
    }

    private IEnumerator Card(CanvasGroup group, float hold)
    {
        yield return FadeGroup(group, 1, .85f);
        for (float t = 0; t < hold && !skip; t += Time.unscaledDeltaTime)
            yield return null;
        yield return FadeGroup(group, 0, skip ? .25f : .8f);
    }

    internal IEnumerator Credits(bool good)
    {
        // Keep a fully black frame between the station fade and the first card.
        Prompt(null);
        yield return new WaitForSecondsRealtime(.4f);
        text.font = PosterTypography.Display;
        text.fontStyle = FontStyles.Normal;
        text.fontSize = 68;
        var rect = text.rectTransform;
        var canvas = (RectTransform)transform;
        rect.sizeDelta = new Vector2(canvas.rect.width * .92f, 240);
        rect.anchoredPosition = Vector2.zero;
        var group = text.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0;
        hint = Label(transform, $"Double-tap {GameControls.Label(Command.Dodge)} to skip", 27, new Vector2(530, 56));
        var corner = hint.rectTransform;
        corner.anchorMin = corner.anchorMax = corner.pivot = Vector2.one;
        corner.anchoredPosition = new Vector2(-48, -28);
        hint.alignment = TextAlignmentOptions.Right;
        hint.alpha = 0;

        text.text = good ? "<color=#FFD174>JUSTICE ABOVE ALL</color>" : "<color=#FF796D>THE LAW BETRAYED</color>";
        yield return Card(group, 2.3f);
        if (!skip)
        {
            var title = GameTitle();
            yield return Card(title, 2f);
            Destroy(title.gameObject);
        }
        if (!skip)
        {
            text.fontSize = 42;
            text.lineSpacing = 16;
            text.text = Team;
            float height = text.preferredHeight;
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
            float edge = (canvas.rect.height + height) * .5f + 40;
            group.alpha = 1;
            for (float y = -edge; y < edge && !skip; y += Time.unscaledDeltaTime * 96f)
            {
                rect.anchoredPosition = Vector2.up * y;
                yield return null;
            }
            if (skip) yield return FadeGroup(group, 0, .25f);
            group.alpha = 0;
        }

        Destroy(hint.gameObject);
        hint = null;
        skip = false;
        yield return new WaitForSecondsRealtime(.55f);
        rect.anchoredPosition = Vector2.zero;
        text.fontSize = 68;
        text.lineSpacing = 0;
        text.text = "THANKS FOR PLAYING";
        GameSoundEffects.Instance?.Score?.FadeOut();
        yield return Card(group, 2f);
        yield return new WaitForSecondsRealtime(.4f);
    }
}
