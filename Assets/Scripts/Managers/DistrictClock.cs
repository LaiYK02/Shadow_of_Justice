using UnityEngine;

[System.Serializable]
internal sealed class DistrictClock
{
    internal const float Cycle = 1200f;
    internal const float RainDuration = 300f;
    public double seconds;
    public float rainStart;
    public bool heavy;
    public int day;

    internal bool Valid => day > 0 && seconds >= 0 && seconds < Cycle &&
                           rainStart >= 0 && rainStart <= Cycle - RainDuration;

    internal static DistrictClock Morning()
    {
        var clock = new DistrictClock();
        clock.BeginDay();
        return clock;
    }

    private void BeginDay()
    {
        day++;
        rainStart = Random.Range(0f, Cycle - RainDuration);
        heavy = Random.value < .5f;
    }

    internal void Advance(float delta)
    {
        seconds += delta;
        while (seconds >= Cycle)
        {
            seconds -= Cycle;
            BeginDay();
        }
    }

    internal float Rain
    {
        get
        {
            float elapsed = (float)seconds - rainStart;
            return Mathf.SmoothStep(0, 1, Mathf.Min(elapsed, RainDuration - elapsed) / 6f);
        }
    }
}
