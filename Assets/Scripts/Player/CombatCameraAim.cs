using Unity.Cinemachine;
using UnityEngine;

// Preserve the movement axis when Cinemachine shortens the boom against a wall.
internal sealed class CombatCameraAim : CinemachineExtension
{
    internal float Weight { get; set; }
    internal PlayerCombatLockOn Lock { get; set; }
    private float wallLift;
    private float focusRange;

    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam,
        CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Aim || !Lock || !vcam.Follow)
            return;

        bool locked = Lock.IsCombatLock;
        if (!locked && wallLift <= 0) return;
        Vector3 pivot = Lock.transform.position + Vector3.up;
        Vector3 position = state.GetFinalPosition();
        float distance = Vector3.Distance(position, vcam.Follow.position);

        // Gain height instead of swapping shoulders or reversing left and right.
        // On unlock keep the clearance until the free camera has space to lower.
        if (locked)
        {
            wallLift = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3.9f, 1.6f, distance)) * Weight;
            focusRange = Mathf.Min(4f, Vector3.Distance(pivot, Lock.AimPoint));
        }
        else
            wallLift = Mathf.Min(wallLift, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3f, 1.6f, distance)));
        float lift = wallLift;
        if (lift <= 0) return;
        Vector3 raised = Vector3.Lerp(position, pivot + Vector3.up * 4.1f, lift);
        if (!Lock.ClearView(raised)) return;
        state.PositionCorrection += raised - position;

        Vector3 forward = Vector3.ProjectOnPlane(state.RawOrientation * Vector3.forward, Vector3.up).normalized;
        // Frame the two sight lines, even when the wall puts the player much closer.
        float PitchTo(Vector3 offset) =>
            Mathf.Atan2(-offset.y, Mathf.Max(.1f, Vector3.Dot(forward, offset))) * Mathf.Rad2Deg;
        float near = PitchTo(pivot - raised);
        float far = PitchTo((locked ? Lock.AimPoint : pivot + forward * focusRange) - raised);
        float pitch = Mathf.Min(80f, (near + far) * .5f);
        float correction = Mathf.DeltaAngle(state.RawOrientation.eulerAngles.x, pitch);
        float blend = Mathf.SmoothStep(0, 1, lift * 5f);
        state.OrientationCorrection *= Quaternion.Euler(correction * blend, 0, 0);
        var lens = state.Lens;
        float required = Mathf.Min(85f, Mathf.Abs(near - far) + 32f);
        lens.FieldOfView = Mathf.Lerp(lens.FieldOfView, Mathf.Max(lens.FieldOfView, required), blend);
        state.Lens = lens;
    }
}
