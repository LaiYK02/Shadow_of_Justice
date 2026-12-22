using System;
using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

internal enum LastReportStage { Briefing, Evidence, Confront, Combat, Verdict, Complete }

[DisallowMultipleComponent]
public sealed class LastReportMission : MonoBehaviour
{
    private static readonly (string Name, string Finding)[] Clues =
    {
        ("Recovered phone transcript", "Imran named Gate C-17 in his message. He was bringing the shipment records to the Sheriff. This came from the phone we found beside him."),
        ("Station property register", "These crate numbers match property seized in earlier cases. The register says every crate is still in police custody."),
        ("Original transfer authorization", "Captain Malik signed the order himself. It matches the carbon copy Mira kept in Old Town."),
        ("Payout records", "Malik was paid for the same shipments. The dates match the transfers, and the crate numbers match the register.")
    };

    private const int FullReportReputation = 20;
    private const int FalseReportReputation = -45;
    private const float BannerFade = 0.5f;
    private const int AllEvidence = (1 << 4) - 1;

    [Header("Cast and evidence")]
    [SerializeField] private DialogueManager dialogue;
    [SerializeField] private PlayerHUDController hud;
    [SerializeField] private CharacterCombat player;
    [SerializeField] private CharacterCombat sheriff;
    [SerializeField] private OfficerInteraction fellowOfficer;
    [SerializeField] private Transform officerEvidencePosition;
    [SerializeField] private EnemyCombatController malik;
    [SerializeField] private GameObject evidenceTables;
    [SerializeField] private GameObject[] evidenceSites;

    [Header("Mission UI")]
    [SerializeField] private RectTransform missionPanel;
    [SerializeField] private TMP_Text missionTitle;
    [SerializeField] private GameObject titleDivider;
    [SerializeField] private TMP_Text objectiveLabel;
    [SerializeField] private TMP_Text[] evidenceLabels;
    [SerializeField] private TreasureHunt treasureHunt;
    [SerializeField] private MissionTargetMarker sheriffMarker;
    [SerializeField] private MissionTargetMarker malikMarker;
    [SerializeField] private MissionTargetMarker[] evidenceMarkers;
    [SerializeField] private CanvasGroup startPanel;
    [SerializeField] private TMP_Text missionNumber;
    [SerializeField] private TMP_Text missionName;
    [SerializeField] private CanvasGroup completedPanel;
    [SerializeField] private TMP_Text reputationText;
    [SerializeField] private GameObject choicePanel;
    [SerializeField] private Button fullReportButton;
    [SerializeField] private Button falseReportButton;

    [Header("Confrontation")]
    [SerializeField] private CinemachineBrain cameraBrain;
    [SerializeField] private CinemachineCamera revealCamera;
    [SerializeField] private Transform mallEntrance;
    [SerializeField] private Transform revealEnd;
    [SerializeField] private Behaviour[] controls;

    private MissionBanner banner;
    private MissionObjectiveRow[] evidenceRows;
    private LastReportStage stage;
    private Vector3 malikHome;
    private Quaternion malikFacing;
    private bool[] controlStates;
    private bool activeVisit;
    private bool busy;

    private bool CanInteract => activeVisit && !busy && hud.IsVisible && !dialogue.IsPlaying && !player.IsDead;
    private CharacterCombat Malik => malik.Combat;

    private void Start()
    {
        evidenceTables.SetActive(true);
        if (!DistrictTravelSession.LastReportUnlocked)
            return;

        activeVisit = true;
        banner = new MissionBanner(hud);
        evidenceRows = Array.ConvertAll(evidenceLabels, label =>
            new MissionObjectiveRow(label, (RectTransform)label.transform.parent));
        MissionPanelLayout.SetTop((RectTransform)objectiveLabel.transform.parent.parent, 0f);
        fullReportButton.onClick.AddListener(FileFullReport);
        falseReportButton.onClick.AddListener(SignFalseReport);

        fellowOfficer.enabled = false;
        fellowOfficer.transform.SetPositionAndRotation(officerEvidencePosition.position, officerEvidencePosition.rotation);
        malikHome = malik.transform.position;
        malik.ConfigureCombat(125f, 30f);
        malikFacing = malik.transform.rotation;
        missionTitle.text = "The Last Report";
        missionNumber.text = "MISSION 5";
        missionName.text = "THE LAST REPORT";

        LastReportStage saved = DistrictTravelSession.LastReportProgress;
        SetStage(saved == LastReportStage.Combat ? LastReportStage.Confront : saved);
        if (stage == LastReportStage.Evidence && DistrictTravelSession.LastReportEvidence == AllEvidence)
            Run(RevealMalik());
        if (stage is LastReportStage.Verdict or LastReportStage.Complete)
            Malik.RestoreTravelHealth(Malik.MaxHealth, 0f);
    }

    private void LateUpdate()
    {
        if (!activeVisit)
            return;

        if (stage == LastReportStage.Combat && Malik.IsDefeated && !busy && !player.IsDead)
        {
            malik.EndFight();
            SetStage(LastReportStage.Verdict);
            Run(OfferChoice());
        }

        bool visible = hud.IsVisible && !dialogue.IsPlaying;
        bool returning = stage == LastReportStage.Complete;
        if (returning && CanInteract && Time.timeScale > 0 && !player.IsAttacking &&
            Vector3.Distance(player.transform.position, sheriff.transform.position) < 4.6f)
        {
            Run(EndAtStation());
            visible = false;
        }
        bool investigating = stage == LastReportStage.Evidence;
        bool heading = !returning && stage != LastReportStage.Briefing;
        missionTitle.gameObject.SetActive(heading);
        titleDivider.SetActive(heading);
        if (visible && investigating)
            foreach (MissionObjectiveRow row in evidenceRows)
                row.Advance(Time.unscaledDeltaTime);

        float bottom = MissionPanelLayout.ArrangeStory(objectiveLabel, evidenceRows, true, heading,
            investigating, returning || stage is LastReportStage.Briefing or LastReportStage.Confront);
        MissionPanelLayout.Present(missionPanel, treasureHunt, visible, bottom);
        sheriffMarker.SetRequested(CanInteract && (returning || stage == LastReportStage.Briefing));
        malikMarker.SetRequested(CanInteract && stage is LastReportStage.Confront or LastReportStage.Verdict);
        for (int i = 0; i < evidenceMarkers.Length; i++)
            evidenceMarkers[i].SetRequested(CanInteract && investigating && !HasEvidence(i));
    }

    private void OnDisable()
    {
        if (!activeVisit)
            return;

        activeVisit = false;
        StopAllCoroutines();
        fullReportButton.onClick.RemoveListener(FileFullReport);
        falseReportButton.onClick.RemoveListener(SignFalseReport);
        if (revealCamera != null)
            revealCamera.enabled = false;
        if (dialogue != null && malik != null)
            dialogue.ReleaseChoiceCamera(Malik);
        if (choicePanel != null)
            choicePanel.SetActive(false);
        banner.Close();
        if (hud != null)
        {
            hud.SetChoiceActive(false);
            hud.SetCutsceneActive(false);
        }
        UnlockControls();
    }

    internal bool CanUse(LastReportTarget target)
    {
        if (!CanInteract)
            return false;

        return target switch
        {
            LastReportTarget.Sheriff or LastReportTarget.FellowOfficer =>
                stage is not (LastReportStage.Combat or LastReportStage.Verdict),
            LastReportTarget.Malik => stage is LastReportStage.Confront or LastReportStage.Verdict ||
                (stage == LastReportStage.Complete && !malik.IsReturningHome),
            _ => stage == LastReportStage.Evidence && !HasEvidence((int)target)
        };
    }

    internal void Use(LastReportTarget target, Collider clue)
    {
        if (!CanUse(target))
            return;

        Run(target switch
        {
            LastReportTarget.Sheriff when stage == LastReportStage.Briefing => Briefing(),
            LastReportTarget.Sheriff => Speak(sheriff, "Sheriff", stage switch
            {
                LastReportStage.Evidence => "Check the envelope and the register here first. The Fellow Officer has Imran’s message, and the payout file is by the mall.",
                LastReportStage.Complete when DistrictTravelSession.FiledFullReport == true =>
                    "I have your report and the originals. I’ll put them in front of the review.",
                LastReportStage.Complete => "The file you signed will go on record as a theft at the docks.",
                _ => "Keep the originals with you. I’ll be here when you’re ready to file."
            }),
            LastReportTarget.FellowOfficer => Speak(fellowOfficer.GetComponent<CharacterCombat>(), "Fellow Officer", stage switch
            {
                LastReportStage.Briefing => "The Sheriff is waiting at the station. I’ll keep Imran’s transcript here until you come back for it.",
                LastReportStage.Evidence => "That’s the message from the phone you found. The transfer number in it is the same one from Mira’s copy.",
                LastReportStage.Complete => "We came a long way from that phone in the road. I’ll keep Imran’s file here.",
                _ => "Malik is by the main entrance to the mall. The merchant can help you stock up before you go."
            }),
            LastReportTarget.Malik when stage == LastReportStage.Confront => ConfrontMalik(),
            LastReportTarget.Malik when stage == LastReportStage.Verdict => OfferChoice(),
            LastReportTarget.Malik => Speak(Malik, "Captain Malik",
                DistrictTravelSession.FiledFullReport == true
                    ? "You put my name on that report. Let's see who still takes your calls tomorrow."
                    : "The Sheriff gets a dockside theft. You get your promotion. Stick to the story, officer."),
            _ => Inspect((int)target, clue)
        });
    }

    internal void RetryAfterPlayerDeath()
    {
        if (!activeVisit || stage != LastReportStage.Combat)
            return;

        malik.EndFight();
        malik.transform.SetPositionAndRotation(malikHome, malikFacing);
        Malik.ResetForRecovery();
        Malik.SetDamageable(false);
        SetStage(LastReportStage.Confront);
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

    private IEnumerator Briefing()
    {
        yield return Speak(sheriff, "Sheriff",
            "Your fellow officer brought me the name from Old Town. I checked the property register. Malik’s clearance appears on every shipment you traced.",
            "We recovered a message from Imran’s phone. The transfer number he mentions matches the pages I’ve set aside for you.",
            "Collect the originals. Once your report is filed, I can put it in front of an independent review.");
        yield return banner.Play(startPanel.gameObject, startPanel, BannerFade, 2f, BannerFade);
        SetStage(LastReportStage.Evidence);
    }

    private IEnumerator Inspect(int index, Collider clue)
    {
        dialogue.StartEvidenceDialogue(Clues[index].Finding, clue);
        while (dialogue.IsPlaying)
            yield return null;

        DistrictTravelSession.LastReportEvidence |= 1 << index;
        GameSoundEffects.Instance?.PlayEvidenceCollected();
        evidenceSites[index].SetActive(false);
        evidenceRows[index].MarkComplete(Clues[index].Name);
        if (DistrictTravelSession.LastReportEvidence != AllEvidence)
            yield break;

        yield return RevealMalik();
    }

    private IEnumerator RevealMalik()
    {
        foreach (MissionObjectiveRow row in evidenceRows)
            row.Dismiss();
        while (Array.Exists(evidenceRows, row => row.IsDismissing))
            yield return null;

        LockControls();
        hud.SetCutsceneActive(true);
        // Activate at the confrontation point so ReturnHome retains its original destination.
        SetStage(LastReportStage.Confront);
        Transform actor = malik.transform;
        actor.SetPositionAndRotation(mallEntrance.position, mallEntrance.rotation);
        Transform shot = revealCamera.transform;
        var opening = new Pose(shot.position, shot.rotation);
        revealCamera.enabled = true;
        yield return null;
        while (cameraBrain.IsBlending)
            yield return null;

        const float walkSpeed = 1.65f;
        Vector3 path = Vector3.ProjectOnPlane(malikHome - actor.position, Vector3.up);
        float duration = path.magnitude / walkSpeed;
        Malik.SetLocomotion(true, false);
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = elapsed / duration;
            Vector3 next = mallEntrance.position + path * t;
            // Follow the three stair treads down to the forecourt.
            if (Physics.Raycast(next + Vector3.up * .4f, Vector3.down, out var hit, 1.5f,
                ~0, QueryTriggerInteraction.Ignore))
                next.y = Mathf.MoveTowards(actor.position.y, hit.point.y, 2.5f * Time.deltaTime);
            else
                next.y = actor.position.y;
            actor.position = next;
            float pan = Mathf.SmoothStep(0f, 1f, t);
            shot.SetPositionAndRotation(Vector3.Lerp(opening.position, revealEnd.position, pan),
                Quaternion.Slerp(opening.rotation, revealEnd.rotation, pan));
            yield return null;
        }
        actor.SetPositionAndRotation(malikHome, malikFacing);
        Malik.SetLocomotion(false, false);
        shot.SetPositionAndRotation(revealEnd.position, revealEnd.rotation);
        yield return new WaitForSeconds(.8f);
        revealCamera.enabled = false;
        yield return null;
        while (cameraBrain.IsBlending)
            yield return null;
        shot.SetPositionAndRotation(opening.position, opening.rotation);
        hud.SetCutsceneActive(false);
        UnlockControls();
    }

    private IEnumerator ConfrontMalik()
    {
        Vector3 toPlayer = Vector3.ProjectOnPlane(player.transform.position - malik.transform.position, Vector3.up);
        if (toPlayer.sqrMagnitude > 0.001f)
            malik.transform.rotation = Quaternion.LookRotation(toPlayer);

        yield return Speak(Malik, "Captain Malik",
            "I saw the names you pulled from the harbour. You’ve been busy.",
            "Imran was going to hand over those papers. I sent someone to stop him. By the time I heard what happened, he was already dead.",
            "Give me the folder. I can still get you out of this.");

        yield return MechanicTutorial.Show(this);
        if (malik.TryBeginFight(player))
        {
            Malik.SetDamageable(true);
            SetStage(LastReportStage.Combat);
        }
    }

    private IEnumerator OfferChoice()
    {
        LockControls();
        hud.SetCutsceneActive(true);
        while (Malik.IsHitReacting)
            yield return null;

        dialogue.HoldChoiceCamera(Malik);
        yield return Speak(Malik, "Captain Malik",
            "You’ve seen what happens to people who put their names on these files.",
            "Sign the report I prepared. It closes the case as a dockside theft and leaves my name out. I can have you running your own cases by morning.",
            "Or take your version inside. Your name will be on every page.");

        hud.SetChoiceActive(true);
        hud.SetCutsceneActive(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        fullReportButton.GetComponentInChildren<TMP_Text>(true).text = "File the full report";
        falseReportButton.GetComponentInChildren<TMP_Text>(true).text = "Sign the false report";
        ChoiceThinking.Show(choicePanel, fullReportButton, falseReportButton,
            "Malik's name stays in my report, even if it costs me my badge.",
            "I've waited years for that promotion. One signature and it's mine.");
    }

    private void FileFullReport() => Choose(true);
    private void SignFalseReport() => Choose(false);

    private void Choose(bool fullReport)
    {
        if (busy || stage != LastReportStage.Verdict || !choicePanel.activeSelf)
            return;

        choicePanel.SetActive(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Run(CompleteMission(fullReport));
    }

    private IEnumerator CompleteMission(bool fullReport)
    {
        yield return dialogue.SpeakDecision(Malik, fullReport
            ? "Captain, I'm filing the full report. Your name stays in it."
            : "I'll sign it, Captain. You'd better keep your end of the deal.");
        dialogue.ReleaseChoiceCamera(Malik);
        int reputation = fullReport ? FullReportReputation : FalseReportReputation;
        reputationText.text = fullReport ? "REPUTATION+" : "REPUTATION-";
        UnlockControls();
        yield return banner.Play(completedPanel.gameObject, completedPanel, BannerFade, 3f, BannerFade);

        DistrictTravelSession.FiledFullReport = fullReport;
        SetStage(LastReportStage.Complete);
        hud.SetChoiceActive(false);
        hud.AddRewards(0, reputation);
        malik.ReturnHome();
        GameSave.Autosave();
    }

    private IEnumerator Speak(CharacterCombat speaker, string speakerName, params string[] lines)
    {
        dialogue.StartDialogue(Array.ConvertAll(lines, line =>
            new DialogueLine { speakerName = speakerName, dialogueText = line }), speaker);
        return WaitForDialogue();
    }

    private IEnumerator WaitForDialogue()
    {
        while (dialogue.IsPlaying)
            yield return null;
    }

    private void SetStage(LastReportStage value)
    {
        stage = value;
        DistrictTravelSession.LastReportProgress = value;
        if (stage == LastReportStage.Complete)
            fellowOfficer.transform.SetPositionAndRotation(sheriff.transform.position + Vector3.left * 1.45f, sheriff.transform.rotation);
        malik.gameObject.SetActive(stage >= LastReportStage.Confront);
        for (int i = 0; i < Clues.Length; i++)
        {
            bool collected = HasEvidence(i);
            evidenceSites[i].SetActive((stage is LastReportStage.Briefing or LastReportStage.Evidence) && !collected);
            if (stage == LastReportStage.Evidence)
                evidenceRows[i].Show(collected ? Clues[i].Name : "......", collected);
            else
                evidenceLabels[i].transform.parent.gameObject.SetActive(false);
        }

        objectiveLabel.text = stage switch
        {
            LastReportStage.Briefing => "Talk to the Sheriff at the police station",
            LastReportStage.Evidence => "Collect the final evidence",
            LastReportStage.Confront => "Confront Captain Malik at Melaka Mega Mall",
            LastReportStage.Combat => "Defeat Captain Malik",
            LastReportStage.Verdict => "Decide which report to file",
            LastReportStage.Complete => "Meet the Sheriff and Fellow Officer at the police station",
            _ => ""
        };
    }

    private IEnumerator EndAtStation()
    {
        LockControls();
        hud.SetCutsceneActive(true);
        var ending = Instantiate(Resources.Load<StationEnding>("Station Ending"));
        yield return ending.Play(dialogue, sheriff.ModelTransform, hud.Reputation, objectiveLabel.font);
    }

    private void LockControls()
    {
        if (controlStates != null)
            return;

        controlStates = new bool[controls.Length];
        for (int i = 0; i < controls.Length; i++)
        {
            controlStates[i] = controls[i].enabled;
            controls[i].enabled = false;
        }
        player.CancelActions();
        player.SetLocomotion(false, false);
    }

    private void UnlockControls()
    {
        if (controlStates == null)
            return;

        for (int i = 0; i < controls.Length; i++)
            if (controls[i] != null)
                controls[i].enabled = controlStates[i];
        controlStates = null;
    }

    private static bool HasEvidence(int index) => (DistrictTravelSession.LastReportEvidence & (1 << index)) != 0;
}
