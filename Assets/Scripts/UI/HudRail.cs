using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public abstract class HudRail : MaskableGraphic
{
    protected void Strip(VertexHelper mesh, float x, float y, float width, float height, float slant, Color32 bottom, Color32 top)
    {
        int i = mesh.currentVertCount;
        Vector2 p = rectTransform.rect.center + new Vector2(x, y);
        mesh.AddVert(p, bottom, Vector2.zero);
        mesh.AddVert(p + new Vector2(slant, height), top, Vector2.up);
        mesh.AddVert(p + new Vector2(width + slant, height), top, Vector2.one);
        mesh.AddVert(p + new Vector2(width, 0), bottom, Vector2.right);
        mesh.AddTriangle(i, i + 1, i + 2);
        mesh.AddTriangle(i, i + 2, i + 3);
    }

    protected void Frame(VertexHelper mesh, float leftInset = 0)
    {
        float width = rectTransform.rect.width;
        float left = -width / 2 + leftInset;
        Strip(mesh, left, -17, width - leftInset - 10, 34, 10, new Color32(68, 80, 99, 255), new Color32(157, 172, 185, 255));
        Strip(mesh, left + 2, -15, width - leftInset - 14, 30, 10, new Color32(12, 16, 24, 255), new Color32(38, 46, 59, 255));
    }

    protected static void Polygon(VertexHelper mesh, Vector2 center, int sides,
        float outer, float inner, Color32 tint)
    {
        int first = mesh.currentVertCount;
        mesh.AddVert(center, tint, Vector2.zero);
        for (int i = 0; i < sides; i++)
        {
            float angle = i * 2f * Mathf.PI / sides;
            float radius = i % 2 == 0 ? outer : inner;
            Vector2 point = center + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
            mesh.AddVert(point, tint, Vector2.zero);
        }
        for (int i = 0; i < sides; i++)
            mesh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % sides);
    }
}
