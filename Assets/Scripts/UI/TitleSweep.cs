using UnityEngine;
using UnityEngine.UI;

// The tapered red stroke below JUSTICE scales with the title's RectTransform.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class TitleSweep : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = GetPixelAdjustedRect();
        void Point(float x, float y) =>
            mesh.AddVert(new Vector3(rect.xMin + x * rect.width, rect.yMin + y * rect.height), color, Vector2.zero);

        const int segments = 32;
        for (int i = 0; i <= segments; i++)
        {
            float x = i / (float)segments;
            float y = 3.6f * x * (1 - x);
            Point(x, y);
            Point(x, y * 0.48f);
            if (i == 0) continue;
            int v = i * 2;
            mesh.AddTriangle(v - 2, v, v - 1);
            mesh.AddTriangle(v - 1, v, v + 1);
        }
        Point(0.56f, 0.6f);
        Point(0.73f, 0.57f);
        Point(0.44f, -0.18f);
        int end = mesh.currentVertCount;
        mesh.AddTriangle(end - 3, end - 2, end - 1);
    }
}
