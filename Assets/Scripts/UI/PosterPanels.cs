using UnityEngine;
using UnityEngine.UI;

// Runtime popups and tabs use the same sliced artwork as the saved panels.
internal static class PosterPanels
{
    internal static void Card(Image image, float opacity = .97f)
    {
        image.sprite = Resources.Load<Sprite>("UI/Graphite panel");
        image.type = Image.Type.Sliced;
        image.color = new Color(1, 1, 1, opacity);
    }

    internal static void SetTabActive(Button button, bool active)
    {
        button.image.sprite = active ? button.spriteState.highlightedSprite : button.spriteState.disabledSprite;
    }
}
