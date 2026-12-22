using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class WrongManifestInteraction : PlayerInteractable
{
    internal const int Officer = -2;
    internal const int Idris = -1;

    [SerializeField] private WrongManifestMission mission;
    [Tooltip("Use -2 for the Fellow Officer, -1 for Idris, and 0–3 for the evidence.")]
    [SerializeField] private int target;
    [Tooltip("Colliders belonging to the surface immediately under this evidence.")]
    [SerializeField] private Collider[] supportingSurfaces = Array.Empty<Collider>();

    internal bool IsEvidence => target >= 0;
    public override bool CanInteract => mission != null && mission.CanUse(target);

    internal override bool AllowsSightPast(Collider obstruction) =>
        Array.IndexOf(supportingSurfaces, obstruction) >= 0;

    public override void Interact()
    {
        if (CanInteract)
            mission.Use(target, TargetCollider);
    }
}
