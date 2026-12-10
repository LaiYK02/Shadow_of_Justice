using UnityEngine;

[DisallowMultipleComponent]
public sealed class PanelPopUpSound : MonoBehaviour
{
    private enum Cue { PanelPopUp, MissionStart, MissionCompleted }

    [SerializeField] private Cue cue;

    private void OnEnable()
    {
        var sounds = GameSoundEffects.Instance;
        switch (cue)
        {
            case Cue.MissionStart:
                sounds?.PlayMissionStart();
                break;
            case Cue.MissionCompleted:
                sounds?.PlayMissionCompleted();
                break;
            default:
                sounds?.PlayPanelPopUp();
                break;
        }
    }
}
