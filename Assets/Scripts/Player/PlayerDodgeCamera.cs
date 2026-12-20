using Unity.Cinemachine;
using UnityEngine;

[DisallowMultipleComponent]
internal sealed class PlayerDodgeCamera : CinemachineExtension
{
    private Transform player;
    private Vector3 strike;
    private float start;
    private bool rolling;
    private bool counter;
    private float counterStartWeight;

    internal static PlayerDodgeCamera FindFor(Transform target)
    {
        foreach (var cam in FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
        {
            if (cam.Follow != target || !cam.TryGetComponent<CinemachineThirdPersonFollow>(out _))
                continue;
            return cam.TryGetComponent<PlayerDodgeCamera>(out var effect)
                ? effect : cam.gameObject.AddComponent<PlayerDodgeCamera>();
        }
        return null;
    }

    internal void FrameRoll(Transform subject, float started)
    {
        counter = false;
        player = subject;
        rolling = true;
        start = started;
    }

    internal void Focus(Transform subject, CharacterCombat attacker, SpearProjectile spear)
    {
        counter = false;
        player = subject;
        rolling = false;
        start = Time.time;
        // Cache the strike before the swing closes or the projectile despawns.
        strike = attacker.transform.position + Vector3.up;
        if (spear)
            strike = spear.transform.position;
        else if (attacker.AttackHitbox && attacker.AttackHitbox.TryGetComponent<BoxCollider>(out var box) && box.enabled)
            strike = box.bounds.center;
    }

    internal void StopFocus() => player = null;

    private static float DodgeWeight(float elapsed) =>
        Mathf.SmoothStep(0f, 1f, Mathf.Min(elapsed / .085f, (.72f - elapsed) / .4f));

    internal void FrameCounter(Transform subject, Vector3 contact)
    {
        counterStartWeight = DodgeWeight(Time.time - start);
        start = Time.time;
        player = subject;
        counter = true;
        rolling = false;
        strike = contact;
    }

    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam,
        CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        // Aim the counter before Finalize so it cannot overwrite the impact shake.
        if (!player || stage != (counter ? CinemachineCore.Stage.Noise : CinemachineCore.Stage.Finalize))
            return;
        float elapsed = Time.time - start;
        if (rolling)
        {
            // Keep the tucked pose clear of the bottom HUD without changing the player's aim.
            Vector3 local = Quaternion.Inverse(state.GetCorrectedOrientation()) *
                (player.position + Vector3.up * .45f - state.GetFinalPosition());
            float pitch = Mathf.Atan2(-local.y, local.z) * Mathf.Rad2Deg;
            float correction = Mathf.Clamp(pitch - state.Lens.FieldOfView * .22f, 0, 14);
            float blend = Mathf.SmoothStep(0, 1, Mathf.Min((elapsed - .1f) / .17f, (.82f - elapsed) / .3f));
            state.OrientationCorrection *= Quaternion.Euler(correction * blend, 0, 0);
            return;
        }
        float weight = DodgeWeight(elapsed);
        float zoom = .32f;
        if (counter)
        {
            // Drop Kick frames 38–46 land at .56–.74s. Hold through contact, then reveal the stagger.
            float push = Mathf.SmoothStep(0f, 1f, elapsed / .24f);
            weight = Mathf.Lerp(counterStartWeight, 1f, push)
                * (1f - Mathf.SmoothStep(0f, 1f, (elapsed - .76f) / .42f));
            zoom = Mathf.Lerp(zoom, .46f, push);
            if (elapsed >= 1.18f)
                StopFocus();
        }
        if (weight <= 0f) return;

        // Adjust only this frame's output, leaving follow distance and collision handling intact.
        Vector3 focus = Vector3.Lerp(player.position + Vector3.up * 1.1f, strike, .4f);
        Vector3 direction = focus - state.GetFinalPosition();
        if (direction.sqrMagnitude < .01f) return;
        Quaternion aim = Quaternion.Inverse(state.RawOrientation) * Quaternion.LookRotation(direction);
        state.OrientationCorrection = Quaternion.Slerp(state.OrientationCorrection, aim, weight);
        var lens = state.Lens;
        // Leave room for both fighters if camera collision has already pushed us in.
        float room = Mathf.InverseLerp(1.6f, 3.2f, direction.magnitude);
        lens.FieldOfView *= 1f - zoom * weight * room;
        state.Lens = lens;
    }
}
