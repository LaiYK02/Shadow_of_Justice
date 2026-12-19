using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Slider))]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class ReputationMeter : HudRail
{
    private const float TrackWidth = 400f;

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float standing = GetComponent<Slider>().normalizedValue;
        var center = rectTransform.rect.center;
        Frame(mesh);
        void GradientHalf(float x, Color left, Color right)
        {
            int first = mesh.currentVertCount;
            float end = x + TrackWidth / 2;
            mesh.AddVert(center + new Vector2(x - 3, -8), Color.Lerp(left, Color.black, .28f), Vector2.zero);
            mesh.AddVert(center + new Vector2(x + 3, 8), left, Vector2.up);
            mesh.AddVert(center + new Vector2(end + 3, 8), right, Vector2.one);
            mesh.AddVert(center + new Vector2(end - 3, -8), Color.Lerp(right, Color.black, .28f), Vector2.right);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
        GradientHalf(-TrackWidth / 2, new Color32(243, 73, 69, 255), new Color32(156, 78, 88, 255));
        GradientHalf(0, new Color32(55, 115, 142, 255), new Color32(80, 226, 196, 255));

        // Draw the shield and star separately so only the metal changes colour.
        Vector2 badge = center + Vector2.right * ((standing - .5f) * TrackWidth);
        Color gold = new Color32(255, 218, 139, 255);
        Color metal = standing < .5f
            ? Color.Lerp(new Color32(255, 46, 44, 255), gold, standing * 2)
            : Color.Lerp(gold, Color.white, standing * 2 - 1);
        Polygon(mesh, badge, 6, 22, 22, new Color32(12, 24, 33, 255));
        Polygon(mesh, badge, 6, 18, 18, metal);
        Polygon(mesh, badge, 6, 14.5f, 14.5f, new Color32(48, 67, 79, 255));
        Polygon(mesh, badge, 10, 11.5f, 5.3f, metal);
    }
}
