using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Style once after Awake, including the pause, developer and load buttons built there.
internal static class PosterTypography
{
    internal static TMP_FontAsset Display => Resources.Load<TMP_FontAsset>("UI/Sentosa Display");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= Apply;
        SceneManager.sceneLoaded += Apply;
    }

    private static void Apply(Scene scene, LoadSceneMode mode)
    {
        var font = Display;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var image in root.GetComponentsInChildren<Image>(true))
                if (IsScreenUI(image))
                    PosterPanels.Apply(image);
            foreach (var text in root.GetComponentsInChildren<TextMeshProUGUI>(true))
                if (IsScreenUI(text))
                    StyleText(text, font);
        }
    }

    // Inactive interaction prompts use a dedicated world-space font and overlay material.
    private static bool IsScreenUI(Graphic graphic)
    {
        var canvas = graphic.GetComponentInParent<Canvas>(true);
        return canvas && canvas.rootCanvas.renderMode != RenderMode.WorldSpace;
    }

    private static void StyleText(TMP_Text text, TMP_FontAsset font)
    {
        if (text.name is "TitleFirstLine" or "TitleSecondLine")
        {
            if (!text.TryGetComponent<TitleSweep>(out _))
                text.gameObject.AddComponent<TitleSweep>();
            return;
        }
        bool heading = text.name.EndsWith("Title", System.StringComparison.Ordinal) ||
                       text.name.EndsWith("Heading", System.StringComparison.Ordinal) ||
                       text.name is "MissionNameText" or "MissionNumberText" or "MissionCompletedText"
                           or "Travel Status" or "You Dead Text" or "Action" or "Stat Name"
                           or "Male Label" or "Female Label" or "Current Caption" or "After Upgrade Caption";
        text.font = font;
        text.fontStyle &= ~(FontStyles.Bold | FontStyles.Italic);
        text.characterSpacing = heading || text.GetComponentInParent<Button>(true) ? 2 : 1;
        if (text.name == "DialogueText")
        {
            text.lineSpacing = 8;
            text.wordSpacing = 4;
        }
        if (text.name is "MissionNameText" or "MissionTitle" or "Treasure Hunt Title")
            text.color = new Color32(255, 245, 90, 255);
        if (text.name is "MissionNumberText" or "MissionNameText" or "MissionCompletedText"
            or "ReputationText" or "NoEnoughEnergyHint")
        {
            // These labels used to overflow a small centered placeholder. Keep their
            // vertical offsets and the warning's animated position and scale.
            var rect = text.rectTransform;
            rect.anchorMin = new Vector2(.06f, .5f);
            rect.anchorMax = new Vector2(.94f, .5f);
            rect.sizeDelta = new Vector2(0, 148);
            text.alignment = TextAlignmentOptions.Midline;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.fontSizeMax = text.name switch
            {
                "MissionNameText" => 108f,
                "MissionCompletedText" => 100f,
                "NoEnoughEnergyHint" => text.fontSize,
                _ => 76f
            };
            text.fontSizeMin = 36f;
            text.enableAutoSizing = true;
            text.outlineColor = new Color32(12, 14, 22, 255);
            text.outlineWidth = .16f;
            return;
        }
        if (text.name is "TutorialText1" or "TutorialText2" or "RewardsHint")
            text.textWrappingMode = TextWrappingModes.NoWrap;
        float size = text.enableAutoSizing ? text.fontSizeMax : text.fontSize;
        if (text.name == "SpeakerName")
        {
            text.rectTransform.sizeDelta = new Vector2(1120f, 64f);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            size = 46f;
        }
        text.fontSizeMax = size;
        text.fontSizeMin = Mathf.Min(text.fontSizeMin, size * 0.65f);
        text.enableAutoSizing = true;
        text.margin += new Vector4(0, 0, size * 0.19f, 0);
    }
}
