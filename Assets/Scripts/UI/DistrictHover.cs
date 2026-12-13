using UnityEngine;
using UnityEngine.EventSystems;

public sealed class DistrictHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    internal DistrictMapFocus map;
    internal District district;
    public void OnPointerEnter(PointerEventData data) => map.Focus(district);
    public void OnPointerExit(PointerEventData data) => map.Focus(null);
}
