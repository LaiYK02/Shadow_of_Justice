using UnityEngine;

[DisallowMultipleComponent]
public sealed class PanelPopUpSound : MonoBehaviour
{
    private void OnEnable() => GameSoundEffects.Instance?.PlayPanelPopUp();
}
