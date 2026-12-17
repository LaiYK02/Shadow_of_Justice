using UnityEngine;

internal enum LastReportTarget { Transcript, Register, Authorization, Payouts, Sheriff, FellowOfficer, Malik }

[DisallowMultipleComponent]
public sealed class LastReportInteraction : PlayerInteractable
{
    [SerializeField] private LastReportMission mission;
    [SerializeField] private LastReportTarget target;

    public override bool CanInteract => mission != null && mission.CanUse(target);

    public override void Interact()
    {
        if (CanInteract)
            mission.Use(target, TargetCollider);
    }
}
