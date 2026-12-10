using System.Collections.Generic;
using UnityEngine;

internal enum District
{
    CentralDistrict,
    OldTown,
    HarbourDistrict
}

internal enum StoryMission { MurderersTrail, MissingVan, WrongManifest, WitnessOnRecord, LastReport }

internal static class DistrictTravelSession
{
    internal static bool? ArrestedFirstSuspect { get; set; }
    internal static District? NextDestination { get; set; }
    internal static bool HasVisitedOldTown { get; private set; }
    internal static bool HasDeveloperCheckpoint { get; private set; }
    internal static bool SkipCentralIntroduction => HasVisitedOldTown || HasDeveloperCheckpoint || returningToCentralDistrict;
    internal static MissingVanStage MissingVanProgress { get; set; }
    internal static int MissingVanEvidence { get; set; }
    internal static bool RecordedVanTheft { get; set; }
    internal static ManifestStage ManifestProgress { get; set; }
    internal static int ManifestEvidence { get; set; }
    internal static bool SubmittedBothManifests { get; set; }
    internal static bool WitnessUnlocked => ManifestProgress == ManifestStage.Complete;
    internal static bool WitnessVisitStarted { get; set; }
    internal static WitnessStage WitnessProgress { get; set; }
    internal static int WitnessEvidence { get; set; }
    internal static bool SubmittedOriginalStatement { get; set; }
    internal static bool WitnessEscortDeparted { get; private set; }
    internal static bool WitnessReturnedToCentral { get; private set; }
    internal static bool LastReportUnlocked => WitnessProgress == WitnessStage.Travel;
    internal static LastReportStage LastReportProgress { get; set; }
    internal static int LastReportEvidence { get; set; }
    internal static bool? FiledFullReport { get; set; }
    internal static readonly Dictionary<string, HashSet<string>> CollectedTreasures = new();

    private static (District destination, PlayerTravelProgress.State player, bool byGrabCar)? journey;
    private static bool returningToCentralDistrict;

    internal static District LatestStoryDistrict => MissingVanProgress == MissingVanStage.Travel
        ? District.HarbourDistrict
        : ArrestedFirstSuspect.HasValue ? District.OldTown : District.CentralDistrict;

    internal static StoryMission LatestStoryMission => LastReportUnlocked ? StoryMission.LastReport
        : WitnessUnlocked ? StoryMission.WitnessOnRecord
        : MissingVanProgress == MissingVanStage.Travel ? StoryMission.WrongManifest
        : ArrestedFirstSuspect.HasValue ? StoryMission.MissingVan : StoryMission.MurderersTrail;

    internal static District DistrictFor(StoryMission mission) => mission switch
    {
        StoryMission.MissingVan or StoryMission.WitnessOnRecord => District.OldTown,
        StoryMission.WrongManifest => District.HarbourDistrict,
        _ => District.CentralDistrict
    };

    internal static bool IsStoryAvailable(District district) => !DeveloperMode.Enabled || district <= LatestStoryDistrict;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void Reset()
    {
        ArrestedFirstSuspect = null;
        NextDestination = null;
        HasVisitedOldTown = false;
        HasDeveloperCheckpoint = false;
        returningToCentralDistrict = false;
        MissingVanProgress = MissingVanStage.Briefing;
        MissingVanEvidence = 0;
        RecordedVanTheft = false;
        ManifestProgress = ManifestStage.Briefing;
        ManifestEvidence = 0;
        SubmittedBothManifests = false;
        ResetWitness();
        CollectedTreasures.Clear();
        MerchantShop.ResetUpgrades();
        journey = null;
    }

    internal static void Depart(District origin, District destination, PlayerTravelProgress.State player)
    {
        journey = (destination, player, true);
        if (origin == District.OldTown && WitnessProgress == WitnessStage.Travel && SubmittedOriginalStatement)
            WitnessEscortDeparted = true;
        if (destination == District.CentralDistrict)
            returningToCentralDistrict = true;
        if (NextDestination == destination)
            NextDestination = null;
    }

    internal static bool CanTravel(District from, District to)
    {
        if (from == to)
            return false;
        if (DeveloperMode.Has(DeveloperOption.AllDistrictTravel))
            return true;
        if (WitnessUnlocked && from == District.HarbourDistrict && to == District.OldTown)
            return true;
        if (WitnessProgress == WitnessStage.Travel && from == District.OldTown && to == District.CentralDistrict)
            return true;
        if (HasDeveloperCheckpoint || (DeveloperMode.Enabled && from > LatestStoryDistrict))
            return to <= LatestStoryDistrict;
        if (NextDestination == to)
            return to != District.HarbourDistrict || from == District.OldTown;

        return HasVisitedOldTown &&
            (from == District.CentralDistrict && to == District.OldTown ||
             from == District.OldTown && to == District.CentralDistrict);
    }

    internal static bool IsArriving(District district) => journey is { byGrabCar: true } trip && trip.destination == district;

    internal static void JumpToMission(StoryMission mission, PlayerTravelProgress.State player)
    {
        bool skipFirst = mission >= StoryMission.MissingVan;
        bool skipSecond = mission >= StoryMission.WrongManifest;
        bool skipThird = mission >= StoryMission.WitnessOnRecord;
        bool skipFourth = mission >= StoryMission.LastReport;
        bool secondWasFinished = MissingVanProgress == MissingVanStage.Travel;
        bool thirdWasFinished = ManifestProgress is ManifestStage.Report or ManifestStage.Complete;
        bool originalStatement = WitnessProgress is not (WitnessStage.Report or WitnessStage.Travel) ||
            SubmittedOriginalStatement;

        HasDeveloperCheckpoint = true;
        ArrestedFirstSuspect = skipFirst ? ArrestedFirstSuspect ?? true : null;
        HasVisitedOldTown = skipFirst;
        MissingVanProgress = skipSecond ? MissingVanStage.Travel : MissingVanStage.Briefing;
        MissingVanEvidence = skipSecond ? MissingVanMission.AllEvidence : 0;
        RecordedVanTheft = skipSecond && (!secondWasFinished || RecordedVanTheft);
        ManifestProgress = skipThird ? ManifestStage.Complete : ManifestStage.Briefing;
        ManifestEvidence = skipThird ? WrongManifestMission.AllEvidence : 0;
        SubmittedBothManifests = skipThird && (!thirdWasFinished || SubmittedBothManifests);
        ResetWitness();
        if (skipFourth)
        {
            WitnessVisitStarted = true;
            WitnessProgress = WitnessStage.Travel;
            WitnessEvidence = WitnessMission.AllEvidence;
            SubmittedOriginalStatement = originalStatement;
            WitnessEscortDeparted = originalStatement;
        }
        NextDestination = null;
        journey = (DistrictFor(mission), player, false);
        DeveloperMode.RestoreStoryTravel();
    }

    internal static bool TryArrive(District district, out PlayerTravelProgress.State player)
    {
        if (journey is { } trip && trip.destination == district)
        {
            player = trip.player;
            journey = null;
            if (district == District.OldTown && ArrestedFirstSuspect.HasValue)
                HasVisitedOldTown = true;
            if (district == District.CentralDistrict && WitnessProgress == WitnessStage.Travel)
                WitnessReturnedToCentral = true;
            return true;
        }

        player = default;
        return false;
    }

    private static void ResetWitness()
    {
        WitnessVisitStarted = false;
        WitnessProgress = WitnessStage.Briefing;
        WitnessEvidence = 0;
        SubmittedOriginalStatement = false;
        WitnessEscortDeparted = false;
        WitnessReturnedToCentral = false;
        LastReportProgress = LastReportStage.Briefing;
        LastReportEvidence = 0;
        FiledFullReport = null;
    }
}
