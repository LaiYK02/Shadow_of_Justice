using Unity.Cinemachine;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerHitCameraShake : CinemachineExtension
{
    private const float AmplitudeDegrees = 2.25f;
    private const float AttackAmplitudeDegrees = 0.9f;
    private const float FlyingKickAmplitudeDegrees = 1.6f;
    private const float DropKickAmplitudeDegrees = 2.6f;
    private const float GuardAmplitudeDegrees = .8f;
    private const float PerfectBlockAmplitudeDegrees = 1.85f;
    private const float NoiseSpeed = 17f;
    private const float Duration = 0.24f;
    private const float FadeInTime = 0.035f;
    private const float FadeOutTime = 0.18f;

    private float startedAt = float.NegativeInfinity;
    private float strength;

    internal void Play() => StartShake(AmplitudeDegrees);

    internal void PlayAttackImpact(bool flyingKick, bool dropKick) =>
        PlayImpact(dropKick ? DropKickAmplitudeDegrees :
            flyingKick ? FlyingKickAmplitudeDegrees : AttackAmplitudeDegrees);

    internal void PlayBlockImpact(bool perfect) =>
        PlayImpact(perfect ? PerfectBlockAmplitudeDegrees : GuardAmplitudeDegrees);

    private void PlayImpact(float amplitude)
    {
        if (Time.unscaledTime - startedAt >= Duration || strength <= amplitude)
            StartShake(amplitude);
    }

    private void StartShake(float degrees)
    {
        strength = degrees;
        startedAt = Time.unscaledTime;
    }

    internal void Stop() => startedAt = float.NegativeInfinity;

    protected override void PostPipelineStageCallback(
        CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        float elapsed = Time.unscaledTime - startedAt;
        if (stage != CinemachineCore.Stage.Finalize || elapsed >= Duration)
            return;

        float fade = Mathf.Min(elapsed / FadeInTime, (Duration - elapsed) / FadeOutTime);
        float amplitude = Mathf.SmoothStep(0f, strength, fade);
        float sample = elapsed * NoiseSpeed;
        float pitch = (Mathf.PerlinNoise(sample, 0.5f) * 2f - 1f) * amplitude;
        float yaw = (Mathf.PerlinNoise(sample, 11.5f) * 2f - 1f) * amplitude;
        state.OrientationCorrection *= Quaternion.Euler(pitch, yaw, 0f);
    }
}
