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
    internal static DistrictClock Clock { get; private set; }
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

    internal static int SeenLessons;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void Reset()
    {
        Clock = DistrictClock.Morning();
        GameSave.Loading = null;
        SeenLessons = 0;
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
        // NextDestination guides the objective. Completed story milestones keep routes open.
        return from != to && (to <= LatestStoryDistrict || DeveloperMode.Has(DeveloperOption.AllDistrictTravel));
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

    [System.Serializable]
    internal sealed class Story
    {
        public int suspectDecision, reportDecision, nextDistrict;
        public bool HasVisitedOldTown;
        public bool HasDeveloperCheckpoint;
        public MissingVanStage MissingVanProgress;
        public int SeenLessons;
        public int MissingVanEvidence;
        public bool RecordedVanTheft;
        public ManifestStage ManifestProgress;
        public int ManifestEvidence;
        public bool SubmittedBothManifests;
        public bool WitnessVisitStarted;
        public WitnessStage WitnessProgress;
        public int WitnessEvidence;
        public bool SubmittedOriginalStatement;
        public bool WitnessEscortDeparted;
        public bool WitnessReturnedToCentral;
        public LastReportStage LastReportProgress;
        public int LastReportEvidence;
        public List<TreasureList> treasures = new();
    }

    [System.Serializable]
    internal sealed class TreasureList
    {
        public string scene;
        public string[] pickups;
    }

    internal static Story CaptureStory()
    {
        var story = new Story
        {
            suspectDecision = Encode(ArrestedFirstSuspect),
            reportDecision = Encode(FiledFullReport),
            nextDistrict = NextDestination.HasValue ? (int)NextDestination.Value : -1,
            HasVisitedOldTown = HasVisitedOldTown,
            HasDeveloperCheckpoint = HasDeveloperCheckpoint,
            MissingVanProgress = MissingVanProgress,
            SeenLessons = SeenLessons,
            MissingVanEvidence = MissingVanEvidence,
            RecordedVanTheft = RecordedVanTheft,
            ManifestProgress = ManifestProgress,
            ManifestEvidence = ManifestEvidence,
            SubmittedBothManifests = SubmittedBothManifests,
            WitnessVisitStarted = WitnessVisitStarted,
            WitnessProgress = WitnessProgress,
            WitnessEvidence = WitnessEvidence,
            SubmittedOriginalStatement = SubmittedOriginalStatement,
            WitnessEscortDeparted = WitnessEscortDeparted,
            WitnessReturnedToCentral = WitnessReturnedToCentral,
            LastReportProgress = LastReportProgress,
            LastReportEvidence = LastReportEvidence,
        };
        foreach (var pair in CollectedTreasures)
            story.treasures.Add(new TreasureList { scene = pair.Key, pickups = new List<string>(pair.Value).ToArray() });
        return story;
    }

    // Zero preserves the distinction between an unanswered choice and a negative answer.
    private static int Encode(bool? choice) => choice == null ? 0 : choice.Value ? 1 : -1;
    private static bool? Decode(int value) => value == 0 ? null : value > 0;

    internal static void RestoreStory(GameSave.Data save)
    {
        Reset();
        if (save.clock != null && save.clock.Valid)
            Clock = save.clock;
        var story = save.story;
        SeenLessons = story.SeenLessons;
        ArrestedFirstSuspect = Decode(story.suspectDecision);
        FiledFullReport = Decode(story.reportDecision);
        NextDestination = story.nextDistrict < 0 ? null : (District)story.nextDistrict;
        HasVisitedOldTown = story.HasVisitedOldTown;
        HasDeveloperCheckpoint = story.HasDeveloperCheckpoint;
        MissingVanProgress = story.MissingVanProgress;
        MissingVanEvidence = story.MissingVanEvidence;
        RecordedVanTheft = story.RecordedVanTheft;
        ManifestProgress = story.ManifestProgress;
        ManifestEvidence = story.ManifestEvidence;
        SubmittedBothManifests = story.SubmittedBothManifests;
        WitnessVisitStarted = story.WitnessVisitStarted;
        WitnessProgress = story.WitnessProgress;
        WitnessEvidence = story.WitnessEvidence;
        SubmittedOriginalStatement = story.SubmittedOriginalStatement;
        WitnessEscortDeparted = story.WitnessEscortDeparted;
        WitnessReturnedToCentral = story.WitnessReturnedToCentral;
        LastReportProgress = story.LastReportProgress;
        LastReportEvidence = story.LastReportEvidence;
        foreach (var list in story.treasures)
            CollectedTreasures[list.scene] = new HashSet<string>(list.pickups);
        MerchantShop.RestoreUpgrades(save.upgrades);
        PlayerCharacterAppearance.SelectedCharacter = save.character;
        returningToCentralDistrict = true;
        journey = (save.district, save.player, false);
        GameSave.Loading = save;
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
