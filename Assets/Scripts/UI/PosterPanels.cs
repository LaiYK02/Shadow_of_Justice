using UnityEngine;
using UnityEngine.UI;

// Shared nine-slice frames keep the angled corners at a fixed size on wide panels.
internal static class PosterPanels
{
    private static readonly Color Red = new Color32(234, 55, 67, 255);
    private static readonly Color Steel = new Color32(116, 123, 139, 255);
    private static Sprite panel, normal, hover, pressed, mapNormal, mapHover;

    private static Sprite Frame(string name, Color top, Color bottom, Color edge, int stripe, bool squareLeft = false)
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int right = size - 1 - x, up = size - 1 - y;
            int cut = (squareLeft ? right + up : Mathf.Min(x + y, right + up)) - 13;
            Color color = Color.Lerp(bottom, top, y / 63f);
            if (x < 2 || right < 2 || up < 2 || y < 2 || cut < 3) color = edge;
            if (stripe > 0 && (x < stripe || (x + y < 13 + stripe && x < 14))) color = Red;
            if (cut < 0) color = Color.clear;
            texture.SetPixel(x, y, color);
        }
        texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f,
            100, 0, SpriteMeshType.FullRect, new Vector4(18, 18, 18, 18));
        sprite.name = name;
        return sprite;
    }

    private static void Set(Image image, Sprite sprite, float alpha = 1f)
    {
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.color = new Color(1, 1, 1, alpha);
    }

    internal static void Card(Image image, float opacity = .97f)
    {
        if (!panel) panel = Frame("Graphite panel", new Color32(31, 34, 44, 255),
            new Color32(10, 11, 18, 255), Steel, 0);
        Set(image, panel, opacity);
    }

    private static void StyleButton(Button button, Image image)
    {
        if (!normal)
        {
            normal = Frame("Silver edge", new Color32(45, 49, 60, 255), new Color32(15, 17, 25, 255), Steel, 5);
            hover = Frame("Focused", new Color32(131, 37, 53, 255), new Color32(58, 18, 31, 255), Red, 6);
            pressed = Frame("Pressed", new Color32(83, 17, 30, 255), new Color32(32, 12, 19, 255), Red, 6);
        }
        // DistrictNavigationPanel supplies the single status stripe on each map label.
        bool mapLabel = image.name.EndsWith(" Map Label", System.StringComparison.Ordinal);
        if (mapLabel && !mapNormal)
        {
            mapNormal = Frame("Map label", new Color32(45, 49, 60, 255), new Color32(15, 17, 25, 255), Steel, 0, true);
            mapHover = Frame("Map focus", new Color32(52, 83, 94, 255), new Color32(22, 38, 51, 255), Steel, 0, true);
        }
        var idle = mapLabel ? mapNormal : normal;
        var focus = mapLabel ? mapHover : hover;
        Set(image, idle);
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = focus, pressedSprite = mapLabel ? idle : pressed, selectedSprite = focus, disabledSprite = idle
        };
        image.canvasRenderer.SetColor(Color.white);
    }

    internal static void SetTabActive(Button button, bool active)
    {
        // Initialization can run before the scene theme has built its sprites.
        if (normal && button.image)
            button.image.sprite = active ? hover : normal;
    }

    internal static void Apply(Image image)
    {
        if (image.sprite && image.sprite.name == "SettingsRow")
        {
            Card(image, .92f);
            return;
        }
        if (image.TryGetComponent<Button>(out var button) && button.targetGraphic == image &&
            image.color.a > 0 && image.name != "Handle")
        {
            StyleButton(button, image);
            return;
        }

        switch (image.name)
        {
            case "DialoguePanel":
                Card(image, 1f);
                image.color = new Color32(106, 115, 140, 250);
                break;
            case "TutorialPanel": case "Treasure Found Panel":
            case "Panel Surface": case "SettingsBackground": case "Card": case "Panel":
            case "Developer Mode Status": case "Header": case "Comparison Surface":
                Card(image);
                break;
            case "MissionBackdrop":
                Card(image, .84f);
                break;
            case "Frame": case "CardFrame": case "Shop Window": case "SettingsBackgroundBorder":
                image.color = Color.clear;
                break;
            case "MissionStartPanel": case "MissionCompletedPanel": case "ChoicePanel":
            case "SettingsPanel": case "CombatTutorialPanel": case "MerchantShopPanel":
                image.color = new Color(.035f, .028f, .06f, Mathf.Max(.64f, image.color.a));
                break;
            case "ActiveTabRule":
            case "TitleAccent":
            case "Gold Accent" when image.transform.parent.name == "Treasure Found Panel":
            case "Center Band":
            case "Title Accent": case "HeaderAccent": case "Heading Accent":
                image.enabled = false;
                break;
            case "Selected Accent":
                image.color = Red;
                break;
            case "WhiteLine": case "HeaderRule": case "FooterRule": case "Header Rule":
            case "Header Divider": case "Detail Divider": case "Comparison Divider": case "Rule":
                image.color = Steel;
                break;
            case "GameplaySettingsPanel": case "AudioSettingsPanel": case "Panel Fill":
            case "InputWell": case "Surface":
                image.color = new Color32(25, 27, 36, 245);
                break;
            case "Fill" when image.sprite && image.sprite.name == "SettingsSliderFill":
                image.sprite = null;
                image.color = Red;
                break;
        }
    }
}
