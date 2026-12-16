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
        foreach (var text in root.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            bool heading = text.name.EndsWith("Title", System.StringComparison.Ordinal) ||
                           text.name.EndsWith("Heading", System.StringComparison.Ordinal) ||
                           text.name is "MissionNameText" or "MissionNumberText" or "MissionCompletedText"
                               or "Travel Status" or "You Dead Text" or "Action" or "Stat Name"
                               or "Male Label" or "Female Label" or "Current Caption" or "After Upgrade Caption";
            if (!heading && !text.GetComponentInParent<Button>(true))
                continue;

            text.font = font;
            text.fontStyle &= ~(FontStyles.Bold | FontStyles.Italic);
            text.characterSpacing = 2;
            float size = text.enableAutoSizing ? text.fontSizeMax : text.fontSize;
            text.fontSizeMax = size;
            text.fontSizeMin = Mathf.Min(text.fontSizeMin, size * 0.65f);
            text.enableAutoSizing = true;
            text.margin += new Vector4(0, 0, size * 0.19f, 0);
        }
    }
}
