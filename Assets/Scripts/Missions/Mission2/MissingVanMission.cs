using System;
using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

internal enum MissingVanStage { Briefing, Evidence, Question, Combat, Choice, Report, Travel }

[DisallowMultipleComponent]
public sealed class MissingVanMission : MonoBehaviour
{
    internal const int AllEvidence = (1 << 4) - 1;
    private const float FadeTime = 0.5f;
    private const float BannerHold = 2f;

    private static readonly string[] EvidenceNames =
        { "Imran’s delivery receipt", "Broken van key cover", "Harbour directions", "Empty pouch" };
    private static readonly string[] Discoveries =
    {
        "Imran Salleh booked this van to deliver documents to Central District. He’s the victim from my first case.",
        "The van’s key cover is broken. The van was taken before it was due to leave.",
        "Someone sent the van to Harbour District. The note says Gate C-17.",
        "This empty pouch has a label from Imran’s office at the harbour. The papers he was taking to the station are gone."
    };
    private static readonly DialogueLine[] Briefing = Lines("Mira",
        "Officer? I’m Mira. My delivery van disappeared from this spot yesterday.",
        "Imran Salleh booked it to take a sealed pouch to the police station. He kept records at the harbour and always called if a delivery was late.",
        "A mechanic saw my van at the workshop down the road. Please check what’s still inside.");
    private static readonly DialogueLine[] Question = Lines("Farid",
        "Someone paid me to move the van. They said two people had booked it.",
        "Then they told me to take the pouch to Gate C-17 and leave the van here. By then I knew it was wrong.",
        "If you put my name in that report, they’ll come looking for me.");
    private static readonly DialogueLine[] Offer = Lines("Farid",
        "You’ve got the van and the route. Write that it was returned on time. I’ll give you what they paid me.");
    private static readonly DialogueLine HarbourLead = Line("Mira",
        "The note says Gate C-17 at the harbour. Look for the pouch there.");

    [Header("Actors")]
    [SerializeField] private DialogueManager dialogue;
    [SerializeField] private PlayerHUDController hud;
    [SerializeField] private CharacterCombat player;
    [SerializeField] private CharacterCombat mira;
    [SerializeField] private CharacterCombat farid;
    [SerializeField] private EnemyCombatController faridEnemy;
    [SerializeField] private Behaviour[] controls;

    [Header("Mission UI")]
    [SerializeField] private RectTransform missionPanel;
    [SerializeField] private GameObject missionTitle;
    [SerializeField] private TMP_Text objectiveLabel;
    [SerializeField] private TMP_Text[] evidenceLabels;
    [SerializeField] private TMP_Text treasureHuntObjectiveText;
    [SerializeField] private MissionTargetMarker miraMarker;
    [SerializeField] private MissionTargetMarker faridMarker;
    [SerializeField] private MissionTargetMarker travelMarker;
    [SerializeField] private CanvasGroup startPanel;
    [SerializeField] private CanvasGroup completedPanel;
    [SerializeField] private TMP_Text reputationText;
    [SerializeField] private GameObject choicePanel;
    [SerializeField] private Button recordButton;
    [SerializeField] private Button falsifyButton;

    [Header("Cameras")]
    [SerializeField] private CinemachineBrain brain;
    [SerializeField] private CinemachineVirtualCameraBase travelCamera;

    private MissingVanStage stage;
    private MissionBanner banner;
    private MissionObjectiveRow[] evidenceRows;
    private MissionObjectiveRow treasureHuntRow;
    private float missionPanelBaseHeight;
    private bool busy;
    private bool controlsLocked;
    private bool[] controlsWereEnabled;
    private int cameraOverride = -1;
    private Vector3 faridStartPosition;
    private Quaternion faridStartRotation;

    private bool CanInteract => StoryAvailable && !busy && !dialogue.IsPlaying && hud.IsVisible && !player.IsDead;
    private static bool StoryAvailable => DistrictTravelSession.IsStoryAvailable(District.OldTown);
    internal bool CanTalkToMira => CanInteract && stage is MissingVanStage.Briefing or MissingVanStage.Report;

    private void Awake()
    {
        banner = new MissionBanner(hud);
        evidenceRows = Array.ConvertAll(evidenceLabels, label => new MissionObjectiveRow(label, (RectTransform)label.transform.parent));
        if (treasureHuntObjectiveText != null && treasureHuntObjectiveText.transform.parent is RectTransform treasureRow)
            treasureHuntRow = new MissionObjectiveRow(treasureHuntObjectiveText, treasureRow);
        controlsWereEnabled = new bool[controls.Length];
        startPanel.gameObject.SetActive(false);
        completedPanel.gameObject.SetActive(false);
        choicePanel.SetActive(false);
        faridStartPosition = farid.transform.position;
        faridStartRotation = farid.transform.rotation;
        farid.SetDamageable(false);
    }

    private void OnEnable()
    {
        recordButton.onClick.AddListener(RecordTheft);
        falsifyButton.onClick.AddListener(FalsifyRecord);
        dialogue.DialogueLineShown += ShowTravelCamera;
    }

    private void Start()
    {
        MissingVanStage saved = DistrictTravelSession.MissingVanProgress;
        SetStage(saved == MissingVanStage.Combat ? MissingVanStage.Question : saved);
        if (stage == MissingVanStage.Evidence && DistrictTravelSession.MissingVanEvidence == AllEvidence)
            Run(FinishInvestigation());
        if (stage == MissingVanStage.Choice)
            Run(OfferChoice());
    }

    private void LateUpdate()
    {
        if (stage == MissingVanStage.Combat && farid.IsDefeated && !player.IsDead && !busy)
        {
            SetStage(MissingVanStage.Choice);
            Run(OfferChoice());
        }

        bool visible = StoryAvailable && hud.IsVisible && !dialogue.IsPlaying;
        if (missionPanel.gameObject.activeSelf != visible)
            missionPanel.gameObject.SetActive(visible);
        if (visible && stage == MissingVanStage.Evidence)
            foreach (var row in evidenceRows)
                row.Advance(Time.unscaledDeltaTime);
        if (treasureHuntRow?.HasContent == true)
        {
            treasureHuntRow.SetListPosition(7f - missionPanelBaseHeight);
            if (visible)
                treasureHuntRow.Advance(Time.unscaledDeltaTime);
        }
        FitMissionPanel();
        miraMarker.SetRequested(CanTalkToMira);
        faridMarker.SetRequested(CanInteract && stage == MissingVanStage.Question);
        travelMarker.SetRequested(CanInteract && stage == MissingVanStage.Travel &&
            DistrictTravelSession.NextDestination == District.HarbourDistrict);
    }

    private void OnDisable()
    {
        if (dialogue != null)
            dialogue.DialogueLineShown -= ShowTravelCamera;
        if (recordButton != null)
            recordButton.onClick.RemoveListener(RecordTheft);
        if (falsifyButton != null)
            falsifyButton.onClick.RemoveListener(FalsifyRecord);
        StopAllCoroutines();
        busy = false;
        banner?.Close();
        ReleaseCamera();
        UnlockControls();
        if (choicePanel != null)
            choicePanel.SetActive(false);
        if (hud != null)
        {
            hud.SetChoiceActive(false);
            hud.SetCutsceneActive(false);
        }
    }

    internal bool CanInspect(int index) => CanInteract && (index == -1
        ? stage == MissingVanStage.Question
        : stage == MissingVanStage.Evidence && index >= 0 && index < EvidenceNames.Length && !HasEvidence(index));

    internal void Inspect(int index)
    {
        if (CanInspect(index))
            Run(index == -1 ? ConfrontFarid() : Investigate(index));
    }

    internal void TalkToMira()
    {
        if (CanTalkToMira)
            Run(stage == MissingVanStage.Briefing ? BeginInvestigation() : Report());
    }

    private void Run(IEnumerator action)
    {
        busy = true;
        StartCoroutine(Play(action));
    }

    private IEnumerator Play(IEnumerator action)
    {
        yield return action;
        busy = false;
    }

    private IEnumerator BeginInvestigation()
    {
        yield return Speak(mira, Briefing);
        yield return banner.Play(startPanel.gameObject, startPanel, FadeTime, BannerHold, FadeTime);
        SetStage(MissingVanStage.Evidence);
    }

    private IEnumerator Investigate(int index)
    {
        yield return Speak(player, Lines("You", Discoveries[index]));
        DistrictTravelSession.MissingVanEvidence |= 1 << index;
        evidenceRows[index].MarkComplete(EvidenceNames[index]);
        if (DistrictTravelSession.MissingVanEvidence == AllEvidence)
            yield return FinishInvestigation();
    }

    private IEnumerator FinishInvestigation()
    {
        foreach (var row in evidenceRows)
            row.Dismiss();
        while (Array.Exists(evidenceRows, row => row.IsDismissing))
            yield return null;
        SetStage(MissingVanStage.Question);
    }

    private IEnumerator ConfrontFarid()
    {
        yield return Speak(farid, Question);
        if (faridEnemy.TryBeginFight(player))
        {
            farid.SetDamageable(true);
            SetStage(MissingVanStage.Combat);
        }
    }

    internal void RetryAfterPlayerDeath()
    {
        if (stage != MissingVanStage.Combat)
            return;

        faridEnemy.EndFight();
        farid.transform.SetPositionAndRotation(faridStartPosition, faridStartRotation);
        farid.ResetForRecovery();
        farid.SetDamageable(false);
        SetStage(MissingVanStage.Question);
    }

    private IEnumerator OfferChoice()
    {
        LockControls();
        hud.SetCutsceneActive(true);
        while (farid.IsHitReacting)
            yield return null;
        FacePlayer();
        yield return Speak(farid, Offer);
        hud.SetChoiceActive(true);
        hud.SetCutsceneActive(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        choicePanel.SetActive(true);
        recordButton.Select();
    }

    private void RecordTheft() => Choose(true);
    private void FalsifyRecord() => Choose(false);

    private void Choose(bool record)
    {
        if (busy || stage != MissingVanStage.Choice || !choicePanel.activeSelf)
            return;
        choicePanel.SetActive(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Run(CompleteMission(record));
    }

    private IEnumerator CompleteMission(bool record)
    {
        reputationText.text = record ? "REPUTATION+" : "REPUTATION-";
        yield return banner.Play(completedPanel.gameObject, completedPanel, FadeTime, BannerHold, FadeTime);
        hud.AddRewards(record ? 160 : 240, record ? 10 : -10);
        DistrictTravelSession.RecordedVanTheft = record;
        SetStage(MissingVanStage.Report);
        hud.SetChoiceActive(false);
        UnlockControls();
    }

    private IEnumerator Report()
    {
        string response = DistrictTravelSession.RecordedVanTheft
            ? "Thanks for reporting the theft. If Imran was sending those papers to the station, someone must have known what he found."
            : "Returned on time? I reported that van missing. I’ll keep my copy of the report.";
        yield return Speak(mira, Line("Mira", response), HarbourLead);
        ReleaseCamera();
        DistrictTravelSession.NextDestination = District.HarbourDistrict;
        SetStage(MissingVanStage.Travel);
    }

    private IEnumerator Speak(CharacterCombat speaker, params DialogueLine[] lines)
    {
        dialogue.StartDialogue(lines, speaker);
        while (dialogue.IsPlaying)
            yield return null;
    }

    private void ShowTravelCamera(DialogueLine shown)
    {
        if (shown != HarbourLead)
            return;
        travelCamera.gameObject.SetActive(true);
        cameraOverride = brain.SetCameraOverride(cameraOverride, 0, null, travelCamera, 1, -1);
    }

    private void SetStage(MissingVanStage value)
    {
        stage = value;
        DistrictTravelSession.MissingVanProgress = value;
        bool evidence = stage == MissingVanStage.Evidence;
        bool travel = stage == MissingVanStage.Travel;
        bool showHeading = stage is MissingVanStage.Evidence or MissingVanStage.Question
            or MissingVanStage.Combat or MissingVanStage.Choice;
        missionTitle.SetActive(showHeading);
        var objectiveRow = (RectTransform)objectiveLabel.transform.parent;
        objectiveRow.anchoredPosition = new Vector2(16f, showHeading ? -58f : -7f);
        float objectiveHeight = travel ? 76f : 55f;
        objectiveRow.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, objectiveHeight);
        objectiveLabel.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, objectiveHeight);
        float panelHeight = objectiveHeight + (showHeading ? 70f : 15f);
        missionPanelBaseHeight = panelHeight + (evidence ? 42f * evidenceRows.Length : 0f);
        FitMissionPanel();
        objectiveLabel.text = stage switch
        {
            MissingVanStage.Briefing => "Talk to Mira outside the print shop",
            MissingVanStage.Evidence => "Collect the evidence",
            MissingVanStage.Question => "Talk to Farid at the workshop",
            MissingVanStage.Combat => "Defeat Farid",
            MissingVanStage.Report => "Talk to Mira again",
            MissingVanStage.Travel => "Travel to Harbour District via Grab Car Box",
            _ => ""
        };
        if (evidence)
            for (int i = 0; i < evidenceRows.Length; i++)
                evidenceRows[i].Show(HasEvidence(i) ? EvidenceNames[i] : "......", HasEvidence(i));
        else
            foreach (var label in evidenceLabels)
                label.transform.parent.gameObject.SetActive(false);
    }

    internal IEnumerator ShowTreasureHuntCompletion() =>
        TreasureHunt.ShowCompletionRow(treasureHuntRow, this, missionPanel.gameObject);

    private void FitMissionPanel()
    {
        float height = missionPanelBaseHeight;
        if (treasureHuntRow?.HasContent == true)
            height += treasureHuntRow.Height;
        if (!Mathf.Approximately(missionPanel.rect.height, height))
            missionPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
    }

    private static bool HasEvidence(int index) => (DistrictTravelSession.MissingVanEvidence & (1 << index)) != 0;

    private void FacePlayer()
    {
        Vector3 direction = Vector3.ProjectOnPlane(player.transform.position - farid.transform.position, Vector3.up);
        if (direction.sqrMagnitude > 0.01f)
            farid.transform.rotation = Quaternion.LookRotation(direction);
    }

    private void LockControls()
    {
        controlsLocked = true;
        for (int i = 0; i < controls.Length; i++)
        {
            controlsWereEnabled[i] = controls[i].enabled;
            controls[i].enabled = false;
        }
        player.CancelActions();
    }

    private void UnlockControls()
    {
        if (!controlsLocked)
            return;
        controlsLocked = false;
        for (int i = 0; i < controls.Length; i++)
            if (controls[i] != null)
                controls[i].enabled = controlsWereEnabled[i];
    }

    private void ReleaseCamera()
    {
        if (cameraOverride >= 0 && brain != null)
            brain.ReleaseCameraOverride(cameraOverride);
        if (travelCamera != null)
            travelCamera.gameObject.SetActive(false);
        cameraOverride = -1;
    }

    private static DialogueLine Line(string name, string text) => new() { speakerName = name, dialogueText = text };
    private static DialogueLine[] Lines(string name, params string[] lines) => Array.ConvertAll(lines, text => Line(name, text));
}
