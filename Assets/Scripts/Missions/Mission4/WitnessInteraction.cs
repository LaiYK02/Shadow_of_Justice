using UnityEngine;

[DisallowMultipleComponent]
public sealed class WitnessInteraction : PlayerInteractable
{
    internal const int Azlan = -1;
    internal const int EscortOfficer = -2;

    [SerializeField] private WitnessMission mission;
    [SerializeField] private int target;
    [SerializeField] private Collider supportingSurface;

    public override bool CanInteract => mission != null && mission.CanUse(target);

    internal override bool AllowsSightPast(Collider obstruction) => obstruction == supportingSurface;

    public override void Interact()
    {
        if (CanInteract)
            mission.Use(target, TargetCollider);
    }
}
