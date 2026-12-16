using TMPro;
using UnityEngine;

// Both lines share the same glint position in title-local space.
[RequireComponent(typeof(TextMeshProUGUI))]
public sealed class TitleSweep : MonoBehaviour
{
    private TextMeshProUGUI label;
    private float start;
    private bool resting;

    private void Awake() => label = GetComponent<TextMeshProUGUI>();

    private void LateUpdate()
    {
        if (!label.canvas || label.canvasRenderer.GetInheritedAlpha() < 0.01f)
        {
            start = Time.unscaledTime;
            return;
        }

        float phase = (Time.unscaledTime - start) % 5.2f;
        bool idle = phase > 1.55f;
        if (idle && resting) return;
        resting = idle;
        float center = Mathf.Lerp(-510, 510, phase / 1.55f);
        var info = label.textInfo;
        for (int i = 0; i < info.characterCount; i++)
        {
            var ch = info.characterInfo[i];
            if (!ch.isVisible) continue;
            var mesh = info.meshInfo[ch.materialReferenceIndex];
            for (int v = ch.vertexIndex; v < ch.vertexIndex + 4; v++)
            {
                Vector3 p = label.transform.localPosition + mesh.vertices[v];
                float distance = Mathf.Abs(p.x - p.y * 0.42f - center);
                float shine = Mathf.SmoothStep(1, 0, distance / 124f);
                Color32 silver = v - ch.vertexIndex is 1 or 2
                    ? new Color32(242, 245, 255, 255) : new Color32(145, 146, 159, 255);
                mesh.colors32[v] = Color32.Lerp(silver, new Color32(255, 255, 255, 255), shine);
            }
        }
        label.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
    }
}
