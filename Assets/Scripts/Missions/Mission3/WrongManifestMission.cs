using System;
using System.Collections;
using TMPro;
using UnityEngine;
using System.Linq;
using UnityEngine.UI;

internal enum ManifestStage { Briefing, Evidence, Question, Combat, Choice, Report, Complete }

[DisallowMultipleComponent]
public sealed class WrongManifestMission : MonoBehaviour
{
    private const int EvidenceCount = 4;
    internal const int AllEvidence = (1 << EvidenceCount) - 1;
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
    private static readonly DialogueLine[] OfficerReminder = Lines("Fellow Officer",
        "Mira’s van came through after hours. Check the gate log and compare it with the cargo records at C-17.",
        "Idris signed for the load. Compare the paperwork before you ask him about it.");
    private static readonly DialogueLine[] IdrisWaiting = Lines("Idris",
        "I’m the foreman. If you’re checking a load, bring me the gate log and the paperwork so I know which one.");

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
    [SerializeField] private TreasureHunt treasureHunt;
    [SerializeField] private GameObject missionTitle;
    [SerializeField] private TMP_Text objectiveLabel;
    [SerializeField] private TMP_Text[] evidenceLabels;
    [SerializeField] private MissionTargetMarker officerMarker;
    [SerializeField] private MissionTargetMarker idrisMarker;
    [SerializeField] private MissionTargetMarker returnTravelMarker;
    [SerializeField] private CanvasGroup startPanel;
    [SerializeField] private CanvasGroup completedPanel;
    [SerializeField] private TMP_Text reputationText;
    [SerializeField] private GameObject choicePanel;
    [SerializeField] private Button bothButton;
    [SerializeField] private Button replacementButton;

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
        idrisEnemy.ConfigureCombat(105f, 24f, kick: true);
        idris.SetDamageable(false);
        startPanel.gameObject.SetActive(false);
        completedPanel.gameObject.SetActive(false);
        choicePanel.SetActive(false);
    }

    private void OnEnable()
    {
        bothButton.onClick.AddListener(SubmitBoth);
        replacementButton.onClick.AddListener(SubmitReplacement);
    }

    private MissionTargetMarker[] evidenceMarkers = System.Array.Empty<MissionTargetMarker>();

    private void Start()
    {
        evidenceMarkers = FindObjectsByType<WrongManifestInteraction>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(clue => clue.IsEvidence)
            .Select(clue => officerMarker.ForEvidence(clue)).ToArray();
        ManifestStage saved = DistrictTravelSession.ManifestProgress;
        SetStage(saved == ManifestStage.Combat ? ManifestStage.Question : saved);
        if (stage == ManifestStage.Evidence && DistrictTravelSession.ManifestEvidence == AllEvidence)
            Run(FinishInvestigation());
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

        bool showReturnTrip = stage == ManifestStage.Complete && !DistrictTravelSession.WitnessVisitStarted;
        bool panelVisible = hud.IsVisible && !dialogue.IsPlaying;
        bool showStory = StoryAvailable && stage != ManifestStage.Choice &&
            (stage != ManifestStage.Complete || showReturnTrip);
        bool evidence = stage == ManifestStage.Evidence;
        bool heading = showStory && (evidence || stage is ManifestStage.Question or ManifestStage.Combat);
        missionTitle.SetActive(heading);
        if (panelVisible && showStory && evidence)
            foreach (var row in evidenceRows)
                row.Advance(Time.unscaledDeltaTime);
        float bottom = MissionPanelLayout.ArrangeStory(objectiveLabel, evidenceRows, showStory, heading,
            evidence, stage is ManifestStage.Briefing or ManifestStage.Question or ManifestStage.Complete);
        MissionPanelLayout.Present(missionPanel, treasureHunt, panelVisible, bottom);

        foreach (var marker in evidenceMarkers)
            marker.SetRequested(CanInteract && evidence);
        officerMarker.SetRequested(CanInteract && stage is ManifestStage.Briefing or ManifestStage.Report);
        idrisMarker.SetRequested(CanInteract && stage == ManifestStage.Question);
        returnTravelMarker?.SetRequested(CanInteract && showReturnTrip);
    }

    private void OnDisable()
    {
        if (bothButton != null)
            bothButton.onClick.RemoveListener(SubmitBoth);
        if (replacementButton != null)
            replacementButton.onClick.RemoveListener(SubmitReplacement);
        StopAllCoroutines();
        if (dialogue != null)
            dialogue.ReleaseChoiceCamera(idris);
        busy = false;
        banner?.Close();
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
            WrongManifestInteraction.Officer => stage is not (ManifestStage.Combat or ManifestStage.Choice),
            WrongManifestInteraction.Idris => !idris.IsDead && !idrisEnemy.IsReturningHome &&
                stage is not (ManifestStage.Combat or ManifestStage.Choice),
            >= 0 and < EvidenceCount => stage == ManifestStage.Evidence && !HasEvidence(target),
            _ => false
        };
    }

    internal void Use(int target, Collider clue)
    {
        if (!CanUse(target))
            return;

        Run(target switch
        {
            WrongManifestInteraction.Officer when stage == ManifestStage.Briefing => BeginInvestigation(),
            WrongManifestInteraction.Officer when stage == ManifestStage.Report => Debrief(),
            WrongManifestInteraction.Officer => RepeatOfficer(),
            WrongManifestInteraction.Idris when stage == ManifestStage.Question => QuestionIdris(),
            WrongManifestInteraction.Idris => RepeatIdris(),
            _ => InspectEvidence(target, clue)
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

    private IEnumerator InspectEvidence(int index, Collider clue)
    {
        dialogue.StartEvidenceDialogue(Discoveries[index], clue);
        while (dialogue.IsPlaying)
            yield return null;

        DistrictTravelSession.ManifestEvidence |= 1 << index;
        GameSoundEffects.Instance?.PlayEvidenceCollected();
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
        yield return Speak(idris, Confrontation);
        yield return MechanicTutorial.Show(this);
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

        dialogue.HoldChoiceCamera(idris);
        yield return Speak(idris, Offer);
        ShowChoice();
    }

    private void ShowChoice()
    {
        LockControls();
        dialogue.HoldChoiceCamera(idris);
        hud.SetChoiceActive(true);
        hud.SetCutsceneActive(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ChoiceThinking.Show(choicePanel, bothButton, replacementButton,
            "With both copies, I can prove they switched the manifest.",
            "If I file just the replacement, who'll spot the switch?");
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
        yield return dialogue.SpeakDecision(idris, submittedBoth
            ? "I'm taking both copies, Idris. Central can compare them."
            : "Keep the original, Idris. I'll file the replacement.");
        dialogue.ReleaseChoiceCamera(idris);
        reputationText.text = submittedBoth ? "REPUTATION+" : "REPUTATION-";
        UnlockControls();
        yield return PlayBanner(completedPanel);
        idrisEnemy.ReturnHome();
        hud.AddRewards(submittedBoth ? 200 : 300, submittedBoth ? 10 : -10);
        DistrictTravelSession.SubmittedBothManifests = submittedBoth;
        SetStage(ManifestStage.Report);
        GameSave.Autosave();
        hud.SetChoiceActive(false);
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

    private IEnumerator RepeatOfficer()
    {
        if (stage != ManifestStage.Complete)
            return Speak(officer, stage == ManifestStage.Question
                ? Lines("Fellow Officer", "You have the gate log and both versions of the manifest. Ask Idris why the same cargo has two records.")
                : OfficerReminder);

        string response = DistrictTravelSession.SubmittedBothManifests
            ? "I have both forms. I’ll keep them together so nobody can quietly swap one out."
            : "I filed the form you gave me. I still want to hear what Imran’s copy says.";
        return Speak(officer, Lines("Fellow Officer", response,
            "Meet Mira at the print shop in Old Town. Someone knows she printed the copy, so go straight to her."));
    }

    private IEnumerator RepeatIdris()
    {
        if (stage is ManifestStage.Briefing or ManifestStage.Evidence)
            return Speak(idris, IdrisWaiting);

        string response = DistrictTravelSession.SubmittedBothManifests
            ? "You put both forms on record. When they ask, tell them the order to move that load came from Central. Mira knows where Imran kept his copy."
            : "You filed the replacement. Central got what it wanted. If you ever want to see what was on the first form, ask Mira for Imran’s copy.";
        return Speak(idris, Lines("Idris", response));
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
        objectiveLabel.text = stage switch
        {
            ManifestStage.Briefing => "Talk to the Fellow Officer at the harbour gate",
            ManifestStage.Evidence => "Collect the evidence",
            ManifestStage.Question => "Question Idris at Loading Bay C-17",
            ManifestStage.Combat => "Defeat Idris",
            ManifestStage.Report => "Report to the Fellow Officer",
            ManifestStage.Complete => "Return to Old Town via Grab Car Box",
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
