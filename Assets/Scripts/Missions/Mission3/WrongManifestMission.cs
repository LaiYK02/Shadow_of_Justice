using System;
using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

internal enum ManifestStage { Briefing, Evidence, Question, Combat, Choice, Report, Complete }

[DisallowMultipleComponent]
public sealed class WrongManifestMission : MonoBehaviour
{
    private const int EvidenceCount = 4;
    private const int AllEvidence = (1 << EvidenceCount) - 1;
    private const float BannerFade = 0.5f;
    private const float BannerHold = 2f;

    private static readonly string[] EvidenceNames =
        { "Gate entry log", "Crate label", "Original manifest", "Replacement manifest" };

    private static readonly string[] Discoveries =
    {
        "Mira’s van came through this gate after hours. Idris signed it in.",
        "This crate has a police property number. It matches goods the police seized.",
        "The original manifest says the police seized this cargo and approved its transfer.",
        "Same cargo, different form. This one says it was cleared for sale. Someone with the initials M.M. approved it."
    };

    private static readonly DialogueLine[] Briefing = Lines("Fellow Officer",
        "Mira’s van came through this gate. The entry log puts it here after the time on the delivery receipt.",
        "Imran was checking shipments through Gate C-17 before he died. Find out what left the warehouse and what the paperwork says was shipped.",
        "The foreman, Idris, signed off on the load. Gather the records before you speak to him.");

    private static readonly DialogueLine[] Confrontation = Lines("Idris",
        "I move what the paperwork tells me to move. That van showed up with copies from the clerk and a call from Central.",
        "Imran spotted the numbers too. He thought keeping a copy would protect him.",
        "Put that clipboard down, officer.");

    private static readonly DialogueLine[] Offer = Lines("Idris",
        "A copy of the original still exists. Imran had it printed in Old Town. Mira will know where it is.",
        "You could file the replacement and walk out paid. Central will sign off on it before morning.");

    [Header("Actors")]
    [SerializeField] private DialogueManager dialogue;
    [SerializeField] private PlayerHUDController hud;
    [SerializeField] private CharacterCombat player;
    [SerializeField] private CharacterCombat officer;
    [SerializeField] private CharacterCombat idris;
    [SerializeField] private EnemyCombatController idrisEnemy;
    [SerializeField] private Behaviour[] controls;

    [Header("Mission UI")]
    [SerializeField] private RectTransform missionPanel;
    [SerializeField] private GameObject missionTitle;
    [SerializeField] private TMP_Text objectiveLabel;
    [SerializeField] private TMP_Text[] evidenceLabels;
    [SerializeField] private MissionTargetMarker officerMarker;
    [SerializeField] private MissionTargetMarker idrisMarker;
    [SerializeField] private CanvasGroup startPanel;
    [SerializeField] private CanvasGroup completedPanel;
    [SerializeField] private TMP_Text reputationText;
    [SerializeField] private GameObject choicePanel;
    [SerializeField] private Button bothButton;
    [SerializeField] private Button replacementButton;

    [Header("Confrontation Camera")]
    [SerializeField] private CinemachineCamera idrisCamera;

    private ManifestStage stage;
    private MissionBanner banner;
    private MissionObjectiveRow[] evidenceRows;
    private bool busy;
    private bool controlsLocked;
    private bool[] controlsWereEnabled;
    private Vector3 idrisStartPosition;
    private Quaternion idrisStartRotation;

    private bool CanInteract => StoryAvailable && !busy && !dialogue.IsPlaying && hud.IsVisible && !player.IsDead;
    private static bool StoryAvailable => DistrictTravelSession.IsStoryAvailable(District.HarbourDistrict);

    private void Awake()
    {
        banner = new MissionBanner(hud);
        evidenceRows = Array.ConvertAll(evidenceLabels, label =>
            new MissionObjectiveRow(label, (RectTransform)label.transform.parent));
        controlsWereEnabled = new bool[controls.Length];
        idrisStartPosition = idris.transform.position;
        idrisStartRotation = idris.transform.rotation;
        idris.SetDamageable(false);
        startPanel.gameObject.SetActive(false);
        completedPanel.gameObject.SetActive(false);
        choicePanel.SetActive(false);
        idrisCamera.enabled = false;
    }

    private void OnEnable()
    {
        bothButton.onClick.AddListener(SubmitBoth);
        replacementButton.onClick.AddListener(SubmitReplacement);
    }

    private void Start()
    {
        ManifestStage saved = DistrictTravelSession.ManifestProgress;
        SetStage(saved == ManifestStage.Combat ? ManifestStage.Question : saved);
        if (stage == ManifestStage.Evidence && DistrictTravelSession.ManifestEvidence == AllEvidence)
            Run(FinishInvestigation());
        if (stage is ManifestStage.Choice or ManifestStage.Report or ManifestStage.Complete)
            idris.gameObject.SetActive(false);
        if (stage == ManifestStage.Choice)
            ShowChoice();
    }

    private void LateUpdate()
    {
        if (stage == ManifestStage.Combat && idris.IsDefeated && CanInteract)
        {
            idrisEnemy.EndFight();
            SetStage(ManifestStage.Choice);
            Run(AfterFight());
        }

        bool panelVisible = StoryAvailable && stage != ManifestStage.Complete && hud.IsVisible && !dialogue.IsPlaying;
        if (missionPanel.gameObject.activeSelf != panelVisible)
            missionPanel.gameObject.SetActive(panelVisible);
        if (panelVisible && stage == ManifestStage.Evidence)
            foreach (var row in evidenceRows)
                row.Advance(Time.unscaledDeltaTime);

        officerMarker.SetRequested(CanUse(WrongManifestInteraction.Officer));
        idrisMarker.SetRequested(CanUse(WrongManifestInteraction.Idris));
    }

    private void OnDisable()
    {
        if (bothButton != null)
            bothButton.onClick.RemoveListener(SubmitBoth);
        if (replacementButton != null)
            replacementButton.onClick.RemoveListener(SubmitReplacement);
        StopAllCoroutines();
        busy = false;
        banner?.Close();
        if (idrisCamera != null)
            idrisCamera.enabled = false;
        if (choicePanel != null && choicePanel.activeSelf)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            choicePanel.SetActive(false);
        }
        if (hud != null)
        {
            hud.SetChoiceActive(false);
            hud.SetCutsceneActive(false);
        }
        UnlockControls();
    }

    internal bool CanUse(int target)
    {
        if (!CanInteract)
            return false;

        return target switch
        {
            WrongManifestInteraction.Officer => stage is ManifestStage.Briefing or ManifestStage.Report,
            WrongManifestInteraction.Idris => stage == ManifestStage.Question,
            >= 0 and < EvidenceCount => stage == ManifestStage.Evidence && !HasEvidence(target),
            _ => false
        };
    }

    internal void Use(int target)
    {
        if (!CanUse(target))
            return;

        Run(target switch
        {
            WrongManifestInteraction.Officer => stage == ManifestStage.Briefing ? BeginInvestigation() : Debrief(),
            WrongManifestInteraction.Idris => QuestionIdris(),
            _ => InspectEvidence(target)
        });
    }

    internal void RetryAfterPlayerDeath()
    {
        if (stage != ManifestStage.Combat)
            return;

        idrisEnemy.EndFight();
        idris.transform.SetPositionAndRotation(idrisStartPosition, idrisStartRotation);
        idris.ResetForRecovery();
        idris.SetDamageable(false);
        SetStage(ManifestStage.Question);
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
        yield return Speak(officer, Briefing);
        yield return PlayBanner(startPanel);
        SetStage(ManifestStage.Evidence);
    }

    private IEnumerator InspectEvidence(int index)
    {
        dialogue.StartPlayerDialogue(Discoveries[index]);
        while (dialogue.IsPlaying)
            yield return null;

        DistrictTravelSession.ManifestEvidence |= 1 << index;
        evidenceRows[index].MarkComplete(EvidenceNames[index]);
        if (DistrictTravelSession.ManifestEvidence == AllEvidence)
            yield return FinishInvestigation();
    }

    private IEnumerator FinishInvestigation()
    {
        foreach (var row in evidenceRows)
            row.Dismiss();
        while (Array.Exists(evidenceRows, row => row.IsDismissing))
            yield return null;
        SetStage(ManifestStage.Question);
    }

    private IEnumerator QuestionIdris()
    {
        idrisCamera.enabled = true;
        yield return Speak(idris, Confrontation);
        idrisCamera.enabled = false;
        if (idrisEnemy.TryBeginFight(player))
        {
            idris.SetDamageable(true);
            SetStage(ManifestStage.Combat);
        }
    }

    private IEnumerator AfterFight()
    {
        LockControls();
        hud.SetCutsceneActive(true);
        while (idris.IsHitReacting)
            yield return null;

        yield return Speak(idris, Offer);
        ShowChoice();
    }

    private void ShowChoice()
    {
        LockControls();
        hud.SetChoiceActive(true);
        hud.SetCutsceneActive(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        choicePanel.SetActive(true);
        bothButton.Select();
    }

    private void SubmitBoth() => Choose(true);
    private void SubmitReplacement() => Choose(false);

    private void Choose(bool submittedBoth)
    {
        if (busy || stage != ManifestStage.Choice || !choicePanel.activeSelf)
            return;

        choicePanel.SetActive(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Run(CompleteInvestigation(submittedBoth));
    }

    private IEnumerator CompleteInvestigation(bool submittedBoth)
    {
        reputationText.text = submittedBoth ? "REPUTATION+" : "REPUTATION-";
        yield return PlayBanner(completedPanel);
        hud.AddRewards(submittedBoth ? 200 : 300, submittedBoth ? 10 : -10);
        DistrictTravelSession.SubmittedBothManifests = submittedBoth;
        SetStage(ManifestStage.Report);
        hud.SetChoiceActive(false);
        UnlockControls();
    }

    private IEnumerator Debrief()
    {
        string response = DistrictTravelSession.SubmittedBothManifests
            ? "Two forms for the same cargo. Whoever approved the replacement expected nobody to compare them."
            : "This says the cargo was cleared for sale. I’ll file what you’ve given me. We still need to hear from Mira.";
        yield return Speak(officer, Lines("Fellow Officer", response,
            "Someone found out she printed Imran’s copy. Go back to Old Town and meet her at the shop."));
        SetStage(ManifestStage.Complete);
    }

    private IEnumerator Speak(CharacterCombat speaker, DialogueLine[] lines)
    {
        dialogue.StartDialogue(lines, speaker);
        while (dialogue.IsPlaying)
            yield return null;
    }

    private IEnumerator PlayBanner(CanvasGroup panel) =>
        banner.Play(panel.gameObject, panel, BannerFade, BannerHold, BannerFade);

    private void SetStage(ManifestStage value)
    {
        stage = value;
        DistrictTravelSession.ManifestProgress = value;
        bool evidence = stage == ManifestStage.Evidence;
        bool showHeading = stage is ManifestStage.Evidence or ManifestStage.Question or ManifestStage.Combat;
        missionTitle.SetActive(showHeading);
        var objectiveRow = (RectTransform)objectiveLabel.transform.parent;
        objectiveRow.anchoredPosition = new Vector2(16f, showHeading ? -58f : -7f);
        float objectiveHeight = stage is ManifestStage.Briefing or ManifestStage.Question ? 76f : 55f;
        objectiveRow.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, objectiveHeight);
        objectiveLabel.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, objectiveHeight);
        missionPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
            objectiveHeight + (showHeading ? 70f : 15f) + (evidence ? 42f * evidenceRows.Length : 0f));
        objectiveLabel.text = stage switch
        {
            ManifestStage.Briefing => "Talk to the Fellow Officer at the harbour gate",
            ManifestStage.Evidence => "Collect the evidence",
            ManifestStage.Question => "Question Idris at Loading Bay C-17",
            ManifestStage.Combat => "Defeat Idris",
            ManifestStage.Report => "Report to the Fellow Officer",
            _ => ""
        };

        for (int i = 0; i < evidenceRows.Length; i++)
            if (evidence)
                evidenceRows[i].Show(HasEvidence(i) ? EvidenceNames[i] : "......", HasEvidence(i));
            else
                evidenceLabels[i].transform.parent.gameObject.SetActive(false);
    }

    private static bool HasEvidence(int index) => (DistrictTravelSession.ManifestEvidence & (1 << index)) != 0;

    private void LockControls()
    {
        if (controlsLocked)
            return;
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

    private static DialogueLine[] Lines(string name, params string[] lines) =>
        Array.ConvertAll(lines, text => new DialogueLine { speakerName = name, dialogueText = text });
}
