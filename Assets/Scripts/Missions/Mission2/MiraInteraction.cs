using UnityEngine;

[DisallowMultipleComponent]
public sealed class MiraInteraction : PlayerInteractable
{
    [SerializeField] private MissingVanMission mission;
    [SerializeField] private WitnessMission witnessMission;
    private bool WitnessVisit => witnessMission != null && witnessMission.IsAvailable;
    public override bool CanInteract => WitnessVisit ? witnessMission.CanTalkToMira : mission != null && mission.CanTalkToMira;
    public override void Interact()
    {
        if (WitnessVisit)
            witnessMission.TalkToMira();
        else if (CanInteract)
            mission.TalkToMira();
    }
}
