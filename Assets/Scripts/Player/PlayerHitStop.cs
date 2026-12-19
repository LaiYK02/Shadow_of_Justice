using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-1000)]
internal sealed class PlayerHitStop : MonoBehaviour
{
    private const double MeleeDuration = 0.06;
    private const double FlyingKickDuration = 0.10;
    private const double GuardDuration = 0.05;
    private static PlayerHitStop active;

    private float resumeScale;
    private double resumeAt;

    internal static bool IsActive => active != null;

    internal void Play(bool flyingKick) => Freeze(flyingKick ? FlyingKickDuration : MeleeDuration);

    internal void PlayGuardImpact() => Freeze(GuardDuration);

    private void Freeze(double duration)
    {
        if (active != null || Time.timeScale <= 0f)
            return;

        active = this;
        resumeScale = Time.timeScale;
        resumeAt = Time.realtimeSinceStartupAsDouble + duration;
        Time.timeScale = 0f;
    }

    private void Update()
    {
        if (active == this && Time.realtimeSinceStartupAsDouble >= resumeAt)
            Stop();
    }

    // Release the temporary freeze before another sequence captures the gameplay speed.
    internal static void ReleaseForTimeScaleChange()
    {
        if (active != null)
            active.Stop();
    }

    internal void Stop()
    {
        if (active != this)
            return;

        active = null;
        if (Time.timeScale == 0f)
            Time.timeScale = resumeScale;
    }

    private void OnDisable() => Stop();
}
