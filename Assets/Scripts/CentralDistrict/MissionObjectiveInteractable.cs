using UnityEngine;

public class MissionObjectiveInteractable : PlayerInteractable
{
    [SerializeField] private MissionFlowController missionFlow;
    [SerializeField] private string objectiveId = "victim";
    public override bool CanInteract => missionFlow != null && missionFlow.CanInspectEvidence(objectiveId);

    protected override void Start()
    {
        base.Start();
        if (missionFlow == null) Debug.LogError($"{name}: Assign MissionFlowController.", this);
    }

    public override void Interact()
    {
        if (CanInteract)
            missionFlow.InspectEvidence(objectiveId, TargetCollider);
    }
}
