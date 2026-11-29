using Unity.Cinemachine;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DeathCameraShake : CinemachineExtension
{
    private const float AmplitudeDegrees = 1.35f;
    private const float NoiseSpeed = 2.75f;
    private const float FadeInTime = 0.08f;
    private const float FadeOutTime = 0.35f;

    private float startedAt;
    private float duration;

    internal void Play(float seconds)
    {
        startedAt = Time.unscaledTime;
        duration = seconds;
    }

    internal void Stop() => duration = 0f;

    protected override void PostPipelineStageCallback(
        CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        float elapsed = Time.unscaledTime - startedAt;
        if (stage != CinemachineCore.Stage.Finalize || elapsed >= duration)
            return;

        float fade = Mathf.Min(elapsed / FadeInTime, (duration - elapsed) / FadeOutTime);
        float amplitude = Mathf.SmoothStep(0f, AmplitudeDegrees, fade);
        float sample = elapsed * NoiseSpeed;
        float pitch = (Mathf.PerlinNoise(sample, 0.5f) * 2f - 1f) * amplitude;
        float yaw = (Mathf.PerlinNoise(sample, 11.5f) * 2f - 1f) * amplitude;
        state.OrientationCorrection *= Quaternion.Euler(pitch, yaw, 0f);
    }
}
