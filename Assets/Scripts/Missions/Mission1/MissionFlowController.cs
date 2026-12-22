using System;
using System.Collections;
using TMPro;
using UnityEngine;
using System.Linq;

public class MissionFlowController : MonoBehaviour
{
    private const string TalkToOfficer = "Talk to the Fellow Officer";
    private const string CollectEvidence = "Collect the evidence";
    private const string ChaseSuspect = "Chase and hit the suspect";
    private const string DefeatSuspect = "Defeat the suspect";
    private const string ReturnToOfficer = "Talk to the Fellow Officer again";
    private const string TravelToOldTown = "Travel to Old Town via Grab Car Box";
    private const string HiddenObjective = "......";
    private const float CompletionBannerDuration = 3f;
    private const int ArrestRewardCoins = 200;
    private const int ArrestRewardReputation = 10;
    private const int ReleaseRewardCoins = 100;
    private const int ReleaseRewardReputation = -10;
    private const int DebriefReputation = 5;

    private enum Resolution { Pending, Completing, AwaitingDebrief, Debriefed }

    [Header("References")]
    [SerializeField] private OfficerInteraction fellowOfficer;
    [SerializeField] private DialogueManager dialogueManager;
    [SerializeField] private PlayerHUDController playerHUD;
    [SerializeField] private MissionTargetMarker officerMarker;
    [SerializeField] private MissionTargetMarker grabCarMarker;

    [Header("Mission Start Panel")]
    [SerializeField] private GameObject missionStartPanel;
    [SerializeField] private CanvasGroup missionStartCanvasGroup;
    [SerializeField] private TMP_Text missionNumberText;
    [SerializeField] private TMP_Text missionNameText;

    [Header("Mission Completed Panel")]
    [SerializeField] private CanvasGroup missionCompletedCanvasGroup;
    [SerializeField] private TMP_Text completionReputationText;

    [Header("Mission Objectives Panel")]
    [SerializeField] private GameObject missionPanel;
    [SerializeField] private GameObject missionTitle;
    [SerializeField] private GameObject missionTitleDivider;
    [SerializeField] private TMP_Text[] objectiveTexts;
    [SerializeField] private TMP_Text chaseObjectiveText;
    [SerializeField] private TreasureHunt treasureHunt;

    [Header("Mission Details")]
    [SerializeField] private string missionNumber = "MISSION 1";
    [SerializeField] private string missionName = "A MURDERER'S TRAIL";

    [Header("Fade Timing")]
    [SerializeField, Min(0.01f)] private float fadeInDuration = 0.5f;
    [SerializeField, Min(0f)] private float holdDuration = 2f;
    [SerializeField, Min(0.01f)] private float fadeOutDuration = 0.5f;

    private readonly string[] objectiveNames =
    {
        "Victim",
        "Bullet Casing",
        "Bloodstain",
        "Broken Phone"
    };

    private readonly string[] evidenceFindings =
    {
        "There’s a body here. I can’t tell who this is yet. I should look around for clues.",
        "A bullet casing. Someone may have fired a gun here.",
        "There’s blood on the ground. This could be where someone was hurt.",
        "The screen is broken. We might still be able to read what’s saved on this phone."
    };

    private readonly string[] objectiveIds =
    {
        "victim",
        "casing",
        "bloodstain",
        "phone"
    };

    private MissionObjectiveRow[] evidenceRows;
    private RectTransform storyRows;
    private MissionObjectiveRow sharedObjectiveRow;
    private bool[] objectivesCompleted;
    private bool showMissionTitle;
    private bool officerObjectiveActive;
    private bool missionStarted;
    private bool investigationCompleted;
    private bool evidenceInstructionActive;
    private bool readingEvidence;
    private bool evidenceDismissalRequested;
    private bool sequencePlaying;
    private Resolution resolution;
    private bool suspectArrested;
    private bool travelObjectiveActive;
    private MissionBanner banner;

    public bool CanInteract => missionStarted && !investigationCompleted;
    internal bool CanTalkToOfficer => !sequencePlaying && (playerHUD == null || playerHUD.IsVisible) &&
        (!investigationCompleted || resolution is Resolution.AwaitingDebrief or Resolution.Debriefed);
    internal bool IsDebriefAvailable => resolution == Resolution.AwaitingDebrief;
    internal bool SuspectArrested => suspectArrested;
    internal bool HasCompletedDebrief => resolution == Resolution.Debriefed;
    internal bool CanTalkToReleasedSuspect => !suspectArrested &&
        (IsDebriefAvailable || HasCompletedDebrief) && (playerHUD == null || playerHUD.IsVisible);
    public bool HasPendingChaseCompletion => sharedObjectiveRow?.IsDismissing == true;
    public bool HasPendingEvidenceCompletion
    {
        get
        {
            if (!investigationCompleted)
                return false;

            if (evidenceInstructionActive && sharedObjectiveRow?.HasContent == true)
                return true;

            foreach (var row in evidenceRows)
            {
                if (row?.HasContent == true)
                    return true;
            }

            return false;
        }
    }

    public event Action MissionCompleted;

    private GameSave.Data checkpoint;

    internal void CaptureFirstMission(GameSave.Data save)
    {
        save.firstStarted = missionStarted;
        save.awaitingOfficer = IsDebriefAvailable;
        save.arrested = suspectArrested;
        for (int i = 0; i < objectivesCompleted.Length; i++)
            if (objectivesCompleted[i])
                save.firstEvidence |= 1 << i;
    }

    private void Awake()
    {
        banner = new MissionBanner(playerHUD);
        objectivesCompleted = new bool[objectiveIds.Length];
        evidenceRows = new MissionObjectiveRow[objectiveIds.Length];

        checkpoint = GameSave.Loading;
        if (DistrictTravelSession.ArrestedFirstSuspect is bool arrested)
        {
            Array.Fill(objectivesCompleted, true);
            missionStarted = true;
            investigationCompleted = true;
            resolution = Resolution.Debriefed;
            suspectArrested = arrested;
        }

        if (missionStartPanel != null)
            missionStartPanel.SetActive(false);
        if (missionCompletedCanvasGroup != null)
            missionCompletedCanvasGroup.gameObject.SetActive(false);

        if (missionNumberText != null)
            missionNumberText.text = missionNumber;
        if (missionNameText != null)
            missionNameText.text = missionName;

        if (missionPanel == null)
            return;

        missionPanel.SetActive(false);
        if (objectiveTexts != null)
        {
            for (int i = 0; i < Mathf.Min(objectiveTexts.Length, evidenceRows.Length); i++)
                evidenceRows[i] = CreateRow(objectiveTexts[i]);
        }
        sharedObjectiveRow = CreateRow(chaseObjectiveText);
        if (chaseObjectiveText != null)
            storyRows = chaseObjectiveText.rectTransform.parent.parent as RectTransform;
    }

    private MissionTargetMarker[] evidenceMarkers = System.Array.Empty<MissionTargetMarker>();

    private void Start()
    {
        evidenceMarkers = FindObjectsByType<MissionObjectiveInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Select(clue => officerMarker.ForEvidence(clue)).ToArray();
        if (HasCompletedDebrief && DistrictTravelSession.NextDestination == District.OldTown)
        {
            travelObjectiveActive = true;
            sharedObjectiveRow?.Show(TravelToOldTown);
        }
        else if (!missionStarted && checkpoint?.firstStarted == true)
        {
            missionStarted = true;
            if (checkpoint.awaitingOfficer)
            {
                Array.Fill(objectivesCompleted, true);
                investigationCompleted = true;
                resolution = Resolution.AwaitingDebrief;
                suspectArrested = checkpoint.arrested;
                officerObjectiveActive = true;
                sharedObjectiveRow?.Show(ReturnToOfficer);
            }
            else
            {
                showMissionTitle = evidenceInstructionActive = true;
                sharedObjectiveRow?.Show(CollectEvidence);
                for (int i = 0; i < evidenceRows.Length; i++)
                {
                    bool done = (checkpoint.firstEvidence & (1 << i)) != 0;
                    objectivesCompleted[i] = done;
                    evidenceRows[i]?.Show(done ? objectiveNames[i] : HiddenObjective, done);
                }
                // Resume a chase from its introduction, never midway through navigation.
                if (Array.TrueForAll(objectivesCompleted, done => done))
                {
                    investigationCompleted = true;
                    sharedObjectiveRow?.MarkComplete(CollectEvidence);
                    MissionCompleted?.Invoke();
                }
            }
        }
        checkpoint = null;
        if (DistrictTravelSession.SkipCentralIntroduction && !missionStarted)
            ShowTalkToOfficerObjective();
    }

    private static MissionObjectiveRow CreateRow(TMP_Text label)
    {
        return label != null && label.transform.parent is RectTransform row
            ? new MissionObjectiveRow(label, row)
            : null;
    }

    private void OnEnable()
    {
        if (fellowOfficer != null)
            fellowOfficer.FirstConversationCompleted += StartMissionSequence;
        if (dialogueManager != null)
            dialogueManager.OpeningDialogueEnded += ShowTalkToOfficerObjective;
    }

    private void OnDisable()
    {
        if (fellowOfficer != null)
            fellowOfficer.FirstConversationCompleted -= StartMissionSequence;
        if (dialogueManager != null)
            dialogueManager.OpeningDialogueEnded -= ShowTalkToOfficerObjective;

        if (officerMarker != null)
            officerMarker.SetRequested(false);
        if (grabCarMarker != null)
            grabCarMarker.SetRequested(false);
        StopAllCoroutines();
        readingEvidence = false;
        banner.Close();
        sequencePlaying = false;
    }

    private void LateUpdate()
    {
        if (missionPanel == null || DistrictTravelSession.LastReportUnlocked)
            return;

        bool canShow = (playerHUD == null || playerHUD.IsVisible) &&
            (dialogueManager == null || !dialogueManager.IsPlaying) &&
            (missionStartPanel == null || !missionStartPanel.activeInHierarchy) &&
            (missionPanel.transform.parent == null ||
                missionPanel.transform.parent.gameObject.activeInHierarchy);

        foreach (var marker in evidenceMarkers)
            marker.SetRequested(canShow && CanInteract && !readingEvidence);
        if (officerMarker != null)
            officerMarker.SetRequested(canShow && officerObjectiveActive &&
                fellowOfficer != null && fellowOfficer.isActiveAndEnabled);
        if (grabCarMarker != null)
            grabCarMarker.SetRequested(canShow && travelObjectiveActive);

        float storyBottom = MissionPanelLayout.TopPadding;
        if (canShow)
        {
            float deltaTime = Time.unscaledDeltaTime;
            float nextRowY = 0f;
            if (sharedObjectiveRow?.HasContent == true)
                MissionPanelLayout.SizeObjective(chaseObjectiveText, travelObjectiveActive);
            bool sharedRowActive = AdvanceRow(sharedObjectiveRow, deltaTime, ref nextRowY);
            bool hasRows = sharedRowActive;
            evidenceInstructionActive &= sharedRowActive;
            foreach (var row in evidenceRows)
                hasRows |= AdvanceRow(row, deltaTime, ref nextRowY);

            DismissCompletedEvidence();

            bool showMainTitle = hasRows && showMissionTitle;
            if (missionTitle != null)
                missionTitle.SetActive(showMainTitle);
            if (missionTitleDivider != null)
                missionTitleDivider.SetActive(showMainTitle);

            if (hasRows && storyRows != null)
            {
                float storyTop = MissionPanelLayout.StoryTop(showMainTitle);
                MissionPanelLayout.SetTop(storyRows, storyTop);
                storyBottom = storyTop - nextRowY - MissionPanelLayout.RowGap;
            }
        }
        MissionPanelLayout.Present((RectTransform)missionPanel.transform, treasureHunt, canShow, storyBottom);
    }

    private static bool AdvanceRow(MissionObjectiveRow row, float deltaTime, ref float nextRowY)
    {
        if (row?.HasContent != true)
            return false;

        row.SetListPosition(nextRowY);
        row.Advance(deltaTime);
        if (!row.HasContent)
            return false;

        nextRowY -= row.Height + MissionPanelLayout.RowGap;
        return true;
    }

    private void DismissCompletedEvidence()
    {
        if (!investigationCompleted || evidenceDismissalRequested)
            return;

        if (evidenceInstructionActive && !sharedObjectiveRow.IsShowingCompletion)
            return;

        // Give every completed item the same time on screen before clearing the checklist.
        foreach (var row in evidenceRows)
        {
            if (row != null && !row.IsShowingCompletion)
                return;
        }

        evidenceDismissalRequested = true;
        if (evidenceInstructionActive)
            sharedObjectiveRow.Dismiss();
        foreach (var row in evidenceRows)
            row?.Dismiss();
    }

    private void ShowTalkToOfficerObjective()
    {
        if (missionStarted || sequencePlaying)
            return;

        officerObjectiveActive = true;
        sharedObjectiveRow?.Show(TalkToOfficer);
    }

    public void StartMissionSequence()
    {
        if (sequencePlaying || missionStarted)
            return;

        officerObjectiveActive = false;
        sequencePlaying = true;
        StartCoroutine(MissionStartRoutine());
    }

    private IEnumerator MissionStartRoutine()
    {
        sharedObjectiveRow?.MarkComplete(TalkToOfficer);
        sharedObjectiveRow?.Dismiss();
        while (sharedObjectiveRow?.IsDismissing == true)
            yield return null;

        if (missionStartPanel != null)
            yield return banner.Play(missionStartPanel, missionStartCanvasGroup, fadeInDuration, holdDuration, fadeOutDuration);

        showMissionTitle = true;
        evidenceInstructionActive = sharedObjectiveRow != null;
        sharedObjectiveRow?.Show(CollectEvidence);
        foreach (var row in evidenceRows)
            row?.Show(HiddenObjective);

        missionStarted = true;
        sequencePlaying = false;
    }

    internal void CompleteMission(bool arrested, Action afterBanner = null)
    {
        if (resolution != Resolution.Pending)
            return;

        resolution = Resolution.Completing;
        suspectArrested = arrested;
        StartCoroutine(PlayMissionCompletion(afterBanner));
    }

    private IEnumerator PlayMissionCompletion(Action afterBanner)
    {
        if (suspectArrested)
            yield return DismissSharedObjective(DefeatSuspect);

        int coins = suspectArrested ? ArrestRewardCoins : ReleaseRewardCoins;
        int reputation = suspectArrested ? ArrestRewardReputation : ReleaseRewardReputation;
        if (missionCompletedCanvasGroup != null)
        {
            if (completionReputationText != null)
                completionReputationText.text = reputation > 0 ? "REPUTATION+" : "REPUTATION-";

            float holdTime = Mathf.Max(0f, CompletionBannerDuration - fadeInDuration - fadeOutDuration);
            yield return banner.Play(missionCompletedCanvasGroup.gameObject, missionCompletedCanvasGroup, fadeInDuration, holdTime, fadeOutDuration);
        }

        if (playerHUD != null)
        {
            playerHUD.AddRewards(coins, reputation);
            playerHUD.GetComponentInParent<TutorialPanelController>()?.ShowRewardsTutorial();
        }

        showMissionTitle = false;
        officerObjectiveActive = true;
        sharedObjectiveRow?.Show(ReturnToOfficer);
        resolution = Resolution.AwaitingDebrief;
        afterBanner?.Invoke();
        GameSave.Autosave();
    }

    internal void CompleteDebrief()
    {
        if (!IsDebriefAvailable)
            return;

        resolution = Resolution.Debriefed;
        DistrictTravelSession.ArrestedFirstSuspect = suspectArrested;
        DistrictTravelSession.NextDestination = District.OldTown;
        officerObjectiveActive = false;
        if (playerHUD != null)
            playerHUD.AddRewards(0, suspectArrested ? DebriefReputation : -DebriefReputation);

        StartCoroutine(BeginTravelObjective());
    }

    private IEnumerator BeginTravelObjective()
    {
        yield return DismissSharedObjective(ReturnToOfficer);
        sharedObjectiveRow?.Show(TravelToOldTown);
        travelObjectiveActive = true;
    }

    private IEnumerator DismissSharedObjective(string objective)
    {
        sharedObjectiveRow?.MarkComplete(objective);
        sharedObjectiveRow?.Dismiss();
        while (sharedObjectiveRow?.IsDismissing == true)
            yield return null;
    }

    internal bool CanInspectEvidence(string objectiveId)
    {
        if (!CanInteract || readingEvidence || dialogueManager.IsPlaying || !playerHUD.IsVisible)
            return false;

        int index = Array.IndexOf(objectiveIds, objectiveId);
        return index >= 0 && !objectivesCompleted[index];
    }

    internal void InspectEvidence(string objectiveId, Collider clue)
    {
        if (!CanInspectEvidence(objectiveId))
            return;

        StartCoroutine(ReadEvidence(objectiveId, Array.IndexOf(objectiveIds, objectiveId), clue));
    }

    private IEnumerator ReadEvidence(string objectiveId, int index, Collider clue)
    {
        readingEvidence = true;
        if (objectiveId == "victim")
            GameSoundEffects.Instance?.PlayPlayerIncidentReaction();
        dialogueManager.StartEvidenceDialogue(evidenceFindings[index], clue);
        while (dialogueManager.IsPlaying)
            yield return null;

        readingEvidence = false;
        CompleteObjective(objectiveId);
    }

    public void CompleteObjective(string objectiveId)
    {
        if (!CanInteract)
            return;

        int index = Array.IndexOf(objectiveIds, objectiveId);
        if (index < 0)
        {
            Debug.LogWarning("Unknown mission objective ID: " + objectiveId, this);
            return;
        }

        if (objectivesCompleted[index])
            return;

        objectivesCompleted[index] = true;
        GameSoundEffects.Instance?.PlayEvidenceCollected();
        evidenceRows[index]?.MarkComplete(objectiveNames[index]);
        Debug.Log("Objective completed: " + objectiveNames[index]);

        foreach (bool completed in objectivesCompleted)
        {
            if (!completed)
                return;
        }

        investigationCompleted = true;
        if (evidenceInstructionActive)
            sharedObjectiveRow.MarkComplete(CollectEvidence);
        MissionCompleted?.Invoke();
    }

    public void ActivateChaseObjective() => sharedObjectiveRow?.Show(ChaseSuspect);
    internal void ActivateDefeatObjective() => sharedObjectiveRow?.Show(DefeatSuspect);
    internal void RestartChaseObjective() => sharedObjectiveRow?.Replace(ChaseSuspect);

    public void CompleteChaseObjective()
    {
        sharedObjectiveRow?.MarkComplete(ChaseSuspect);
        sharedObjectiveRow?.Dismiss();
    }
}
