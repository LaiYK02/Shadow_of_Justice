using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public sealed class DistrictMapFocus : MonoBehaviour
{
    [SerializeField] private Shader mapShader;
    [SerializeField] private Sprite malePortrait;
    [SerializeField] private Sprite femalePortrait;
    private Material material;
    private Vector4 focus;
    private Vector4 locked;
    private District current;
    private District? hovered;

    // Normalized hit areas on the 16:9 map, measured from the lower left.
    internal static Rect Region(District district) => district switch
    {
        District.CentralDistrict => Rect.MinMaxRect(.05f,.54f,.435f,.92f),
        District.OldTown => Rect.MinMaxRect(.265f,.07f,.62f,.445f),
        District.HarbourDistrict => Rect.MinMaxRect(.59f,.52f,.98f,.915f),
        _ => default
    };

    internal void Show(District here)
    {
        if (material == null)
        {
            material = new Material(mapShader);
            GetComponent<Image>().material = material;
        }
        current = here;
        hovered = null;
        focus = locked = Vector4.zero;
        var portrait = PlayerCharacterAppearance.SelectedCharacter == PlayableCharacter.Female
            ? femalePortrait : malePortrait;
        material.SetTexture("_Portrait", portrait.texture);
        var center = Region(here).center;
        material.SetVector("_Pin", new Vector4(center.x, 1f-center.y-.025f, 0, 0));
        material.SetVector("_Focus", focus);
    }

    internal void SetLocked(District district, bool unavailable)
    {
        locked[(int)district] = unavailable ? 1 : 0;
        material.SetVector("_Locked", locked);
    }

    internal void Focus(District? district) => hovered = district == current ? null : district;

    private void Update()
    {
        if (material == null) return;
        Vector4 target = Vector4.zero;
        if (hovered.HasValue) target[(int)hovered.Value] = 1;
        focus = Vector4.MoveTowards(focus, target, Time.unscaledDeltaTime * 7);
        material.SetVector("_Focus", focus);
        material.SetFloat("_Clock", Time.unscaledTime);
    }

    private void OnDestroy()
    {
        if (material != null) Destroy(material);
    }
}
