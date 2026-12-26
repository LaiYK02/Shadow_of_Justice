using UnityEngine;
using UnityEngine.Rendering;

// The floor shares the portrait camera, depth buffer and rotation pivot with the officer.
public sealed class PortraitShadow : MonoBehaviour
{
    private Transform left, right;
    private Material floor;

    internal void Initialize(Animator officer)
    {
        left = officer.GetBoneTransform(HumanBodyBones.LeftFoot);
        right = officer.GetBoneTransform(HumanBodyBones.RightFoot);
        var surface = new GameObject("Graphite floor", typeof(MeshFilter), typeof(MeshRenderer));
        surface.transform.SetParent(transform, false);
        surface.transform.localRotation = Quaternion.Euler(90, 0, 0);
        // The higher sole sits up to 9.5 mm above the pivot on the two idle rigs.
        surface.transform.localPosition = Vector3.up * .010f;
        surface.transform.localScale = Vector3.one * 1.2f;
        surface.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var renderer = surface.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        floor = new Material(Resources.Load<Shader>("UI/PortraitFloor"));
        renderer.sharedMaterial = floor;
    }

    private void LateUpdate()
    {
        var a = transform.InverseTransformPoint(left.position);
        var b = transform.InverseTransformPoint(right.position);
        floor.SetVector("_Feet", new Vector4(a.x, a.z, b.x, b.z));
    }

    private void OnDestroy()
    {
        if (floor) Destroy(floor);
    }
}
