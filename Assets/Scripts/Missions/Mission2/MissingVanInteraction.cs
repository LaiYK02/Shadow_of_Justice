using UnityEngine;

[DisallowMultipleComponent]
public sealed class MissingVanInteraction : PlayerInteractable
{
    [SerializeField] private MissingVanMission mission;
    [Tooltip("Evidence index in the mission. Use -1 for Farid.")]
    [SerializeField] private int evidenceIndex = -1;
    [Tooltip("Coarse prop collider overlapping the clue’s visible surface.")]
    [SerializeField] private Collider overlappingProp;
    internal bool IsEvidence => evidenceIndex >= 0;
    public override bool CanInteract => mission != null && mission.CanInspect(evidenceIndex);
    internal override bool AllowsSightPast(Collider obstruction) => obstruction == overlappingProp;
    public override void Interact()
    {
        if (CanInteract)
            mission.Inspect(evidenceIndex, TargetCollider);
    }
}
