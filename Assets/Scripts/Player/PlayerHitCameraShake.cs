using Unity.Cinemachine;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerHitCameraShake : CinemachineExtension
{
    private const float AmplitudeDegrees = 2.25f;
    private const float NoiseSpeed = 17f;
    private const float Duration = 0.24f;
    private const float FadeInTime = 0.035f;
    private const float FadeOutTime = 0.18f;

    private float startedAt = float.NegativeInfinity;

    internal void Play() => startedAt = Time.unscaledTime;

    internal void Stop() => startedAt = float.NegativeInfinity;

    protected override void PostPipelineStageCallback(
        CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        float elapsed = Time.unscaledTime - startedAt;
        if (stage != CinemachineCore.Stage.Finalize || elapsed >= Duration)
            return;

        float fade = Mathf.Min(elapsed / FadeInTime, (Duration - elapsed) / FadeOutTime);
        float amplitude = Mathf.SmoothStep(0f, AmplitudeDegrees, fade);
        float sample = elapsed * NoiseSpeed;
        float pitch = (Mathf.PerlinNoise(sample, 0.5f) * 2f - 1f) * amplitude;
        float yaw = (Mathf.PerlinNoise(sample, 11.5f) * 2f - 1f) * amplitude;
        state.OrientationCorrection *= Quaternion.Euler(pitch, yaw, 0f);
    }
}
