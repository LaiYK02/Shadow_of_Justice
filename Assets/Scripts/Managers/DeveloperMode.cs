using System;
using UnityEngine;

[Flags]
internal enum DeveloperOption
{
    AllDistrictTravel = 1 << 0,
    GodMode = 1 << 1,
    FlashMode = 1 << 2,
    NoClip = 1 << 3,
    InfiniteEnergy = 1 << 4,
    OnePunchMan = 1 << 5,
    Millionaire = 1 << 6
}

internal static class DeveloperMode
{
    internal const int MillionaireBalance = 9_999_999;
    internal const float FlashSpeedMultiplier = 3f;

    internal static bool Enabled { get; private set; }
    private static DeveloperOption activeOptions;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        Enabled = false;
        activeOptions = 0;
    }

    internal static void ToggleEnabled()
    {
        Enabled = !Enabled;
        activeOptions = 0;
    }

    internal static bool Has(DeveloperOption option) => Enabled && (activeOptions & option) != 0;

    internal static void Toggle(DeveloperOption option)
    {
        if (Enabled)
            activeOptions ^= option;
    }

    internal static void RestoreStoryTravel() => activeOptions &= ~DeveloperOption.AllDistrictTravel;
}
