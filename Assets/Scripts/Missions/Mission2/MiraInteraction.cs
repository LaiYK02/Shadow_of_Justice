using UnityEngine;

[DisallowMultipleComponent]
public sealed class MiraInteraction : PlayerInteractable
{
    [SerializeField] private MissingVanMission mission;
    public override bool CanInteract => mission != null && mission.CanTalkToMira;
    public override void Interact()
    {
        if (CanInteract)
            mission.TalkToMira();
    }
}
