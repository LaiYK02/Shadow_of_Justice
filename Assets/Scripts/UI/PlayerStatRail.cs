using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PlayerStatRail : HudRail
{
    private enum Part { Health, Energy, Coins, EndCaps }
    private Part part;

    internal static void Build(CanvasGroup coins, TMP_Text amount)
    {
        if (!coins) return;
        var hud = coins.transform.parent;
        BuildBar(hud.Find("HPBar"), Part.Health);
        BuildBar(hud.Find("EnergyBar"), Part.Energy);
        if (coins.TryGetComponent<Image>(out var oldPanel)) oldPanel.enabled = false;
        AddLayer(coins.transform, Part.Coins).SetAsFirstSibling();
        if (amount)
        {
            amount.rectTransform.offsetMin = new Vector2(44, 3);
            amount.rectTransform.offsetMax = new Vector2(-17, -3);
            amount.color = new Color32(255, 222, 146, 255);
        }
    }

    private static void BuildBar(Transform root, Part stat)
    {
        if (!root || !root.TryGetComponent<Slider>(out var slider) || !slider.fillRect) return;
        var background = root.Find("Background");
        if (background) background.gameObject.SetActive(false);
        AddLayer(root, stat).SetAsFirstSibling();
        // Keep the original filled image, exhaustion shader and temporary highlights.
        var area = (RectTransform)slider.fillRect.parent;
        area.offsetMin = new Vector2(42, 9);
        area.offsetMax = new Vector2(-14, -9);
        AddLayer(area, Part.EndCaps);
    }

    private static RectTransform AddLayer(Transform parent, Part part)
    {
        var layer = new GameObject(part.ToString(), typeof(RectTransform), typeof(CanvasRenderer))
            .AddComponent<PlayerStatRail>();
        layer.part = part;
        layer.raycastTarget = false;
        var rect = layer.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float width = rectTransform.rect.width;
        if (part == Part.EndCaps)
        {
            var gap = new Color32(19, 24, 34, 255);
            Strip(mesh, -width / 2 - 6, -8, 6, 16, 6, gap, gap);
            Strip(mesh, width / 2 - 6, -8, 6, 16, 6, gap, gap);
            return;
        }

        Frame(mesh, 15);
        float x = 20 - width / 2;
        Vector2 badge = rectTransform.rect.center + Vector2.right * x;
        Color32 accent = part == Part.Health ? new Color32(255, 102, 97, 255)
            : new Color32(255, 207, 101, 255);
        Polygon(mesh, badge, 6, 20, 20, new Color32(12, 24, 33, 255));
        Polygon(mesh, badge, 6, 16.5f, 16.5f, accent);
        Polygon(mesh, badge, 6, 13.5f, 13.5f, new Color32(33, 43, 57, 255));
        switch (part)
        {
            case Part.Health:
                Strip(mesh, x - 9, -2.5f, 18, 5, 0, accent, accent);
                Strip(mesh, x - 2.5f, -9, 5, 18, 0, accent, accent);
                break;
            case Part.Energy:
                Strip(mesh, x - 8, -2, 8, 12, 6, accent, accent);
                int first = mesh.currentVertCount;
                mesh.AddVert(badge + new Vector2(-5, -12), accent, Vector2.zero);
                mesh.AddVert(badge + new Vector2(-1, 2), accent, Vector2.zero);
                mesh.AddVert(badge + new Vector2(8, 2), accent, Vector2.zero);
                mesh.AddTriangle(first, first + 1, first + 2);
                break;
            case Part.Coins:
                Polygon(mesh, badge, 8, 11, 11, new Color32(238, 161, 49, 255));
                Polygon(mesh, badge + Vector2.up, 8, 10, 10, accent);
                Polygon(mesh, badge + Vector2.up, 4, 5, 5, new Color32(139, 81, 19, 255));
                break;
        }
    }
}
