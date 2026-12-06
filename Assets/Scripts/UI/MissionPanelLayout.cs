using TMPro;
using UnityEngine;

internal static class MissionPanelLayout
{
    internal const float TopPadding = 12f;
    internal const float RowGap = 6f;
    private const float HeadingHeight = 48f;
    private const float SectionGap = 16f;
    private const float BottomPadding = 14f;

    internal static float StoryTop(bool showHeading) =>
        TopPadding + (showHeading ? HeadingHeight + RowGap : 0f);

    internal static float ArrangeStory(TMP_Text objective, MissionObjectiveRow[] evidenceRows,
        bool showStory, bool showHeading, bool showEvidence, bool longObjective)
    {
        var row = (RectTransform)objective.transform.parent;
        if (row.gameObject.activeSelf != showStory)
            row.gameObject.SetActive(showStory);
        if (!showStory)
            return TopPadding;

        float top = StoryTop(showHeading);
        SetTop(row, top);
        float bottom = top + SizeObjective(objective, longObjective);
        if (showEvidence)
        {
            foreach (MissionObjectiveRow item in evidenceRows)
            {
                if (!item.HasContent)
                    continue;
                item.SetListPosition(-(bottom + RowGap));
                bottom += RowGap + item.Height;
            }
        }
        return bottom;
    }

    internal static void Present(RectTransform panel, TreasureHunt hunt, bool hudVisible, float storyBottom)
    {
        bool hasStory = storyBottom > TopPadding;
        bool hasTreasure = hunt != null && hunt.HasObjective;
        float bottom = hunt != null
            ? hunt.LayoutObjective(storyBottom + (hasStory && hasTreasure ? SectionGap : 0f))
            : storyBottom;
        bool visible = hudVisible && (hasStory || hasTreasure);
        if (panel.gameObject.activeSelf != visible)
            panel.gameObject.SetActive(visible);
        if (visible)
            SetHeight(panel, bottom + BottomPadding);
    }

    internal static void SetTop(RectTransform rect, float top)
    {
        if (!Mathf.Approximately(rect.anchoredPosition.y, -top))
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -top);
    }

    internal static float SizeObjective(TMP_Text objective, bool longObjective)
    {
        float height = longObjective ? 76f : 52f;
        SetHeight((RectTransform)objective.transform.parent, height);
        SetHeight(objective.rectTransform, height);
        return height;
    }

    private static void SetHeight(RectTransform rect, float height)
    {
        if (!Mathf.Approximately(rect.rect.height, height))
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
    }
}
