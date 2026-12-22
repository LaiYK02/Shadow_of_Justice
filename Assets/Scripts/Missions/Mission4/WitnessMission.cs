using System;
using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using System.Linq;
using UnityEngine.UI;

internal enum WitnessStage { Briefing, Evidence, Confront, Combat, Choice, Report, Travel }

[DisallowMultipleComponent]
public sealed class WitnessMission : MonoBehaviour
{
    private const int EvidenceCount = 4;
    internal const int AllEvidence = (1 << EvidenceCount) - 1;
    private const float FadeTime = 0.5f;
    private const float BannerTime = 2f;

    private static readonly string[] EvidenceNames =
    {
        "Imran’s appointment note", "Carbon copy of the transfer order",
        "Prepared false statement", "Mira’s signed statement"
    };

    private static readonly string[] Discoveries =
    {
        "Imran planned to meet Mira. After that, he was taking the copy to the Sheriff.",
        "Captain Malik signed this. The order let the original cargo move through Gate C-17.",
        "This statement says Mira never got the copy. Someone wants her to sign it and deny what happened.",
        "Mira signed this herself. Imran gave her the order before he went to report it."
    };

    private static readonly DialogueLine[] Briefing = Lines("Mira",
        "A man came by after you left. He knew Imran’s name and exactly which page I’d copied.",
        "He left a statement for me to sign. It says Imran never gave me anything.",
        "I wrote down what actually happened. My statement and his copy are still here. Please get them before he comes back.");

    private static readonly DialogueLine[] Confrontation = Lines("Azlan",
        "Captain Malik wants the copy. Give it here and I’ll leave the printer alone.",
        "Imran thought someone at the station would protect him. You’ve seen how that ended.");

    private static readonly DialogueLine[] Offer = Lines("Azlan",
        "You can keep chasing Malik. Use the statement I brought and leave Mira’s evidence out of it.",
        "Put her real statement on record and I can’t promise what happens next.");

    [Header("Actors and landmarks")]
    [SerializeField] private DialogueManager dialogue;
    [SerializeField] private AudioSource districtMusic;
    [SerializeField] private AudioClip briefingMusic;
    [SerializeField] private PlayerHUDController hud;
    [SerializeField] private CharacterCombat player;
    [SerializeField] private CharacterCombat mira;
    [SerializeField] private CharacterCombat escortOfficer;
    [SerializeField] private EnemyCombatController azlan;
    [SerializeField] private Transform miraWitnessPosition;
    [SerializeField] private GameObject closedShop;
    [SerializeField] private WitnessInteraction[] evidence;
    [SerializeField] private Behaviour[] controls;

    [Header("Old Town mission UI")]
    [SerializeField] private RectTransform missionPanel;
    [SerializeField] private TMP_Text missionTitle;
    [SerializeField] private TMP_Text objectiveLabel;
    [SerializeField] private TMP_Text[] evidenceLabels;
    [SerializeField] private TreasureHunt treasureHunt;
    [SerializeField] private MissionTargetMarker miraMarker;
    [SerializeField] private MissionTargetMarker azlanMarker;
    [SerializeField] private MissionTargetMarker travelMarker;
    [SerializeField] private CanvasGroup startPanel;
    [SerializeField] private TMP_Text missionNumber;
    [SerializeField] private TMP_Text missionName;
    [SerializeField] private CanvasGroup completedPanel;
    [SerializeField] private TMP_Text reputationText;
    [SerializeField] private GameObject choicePanel;
    [SerializeField] private Button originalButton;
    [SerializeField] private Button editedButton;

    [Header("Workshop reveal")]
    [SerializeField] private CinemachineBrain cameraBrain;
    [SerializeField] private CinemachineCamera revealCamera;
    [SerializeField] private CharacterCombat farid;
    [SerializeField] private Transform faridTurn;
    [SerializeField] private Transform faridExit;
    [SerializeField] private Transform azlanEntrance;
    [SerializeField] private Transform revealEnd;

    private MissionBanner banner;
    private MissionObjectiveRow[] evidenceRows;
    private WitnessStage stage;
    private Vector3 azlanHome;
    private Quaternion azlanFacing;
    private bool[] controlStates;
    private bool busy;
    private bool activeVisit;

    internal bool IsAvailable => DistrictTravelSession.WitnessUnlocked;
    internal bool HasActiveFight => activeVisit && stage == WitnessStage.Combat;
    private bool CanInteract => activeVisit && !busy && !dialogue.IsPlaying && hud.IsVisible && !player.IsDead;
    internal bool CanTalkToMira => CanInteract && stage is not (WitnessStage.Combat or WitnessStage.Choice);
    private bool EscortStationed => DistrictTravelSession.SubmittedOriginalStatement &&
        (stage == WitnessStage.Report || (stage == WitnessStage.Travel && !DistrictTravelSession.WitnessEscortDeparted));
    private CharacterCombat Azlan => azlan.Combat;

    private MissionTargetMarker[] evidenceMarkers = System.Array.Empty<MissionTargetMarker>();

    private void Start()
    {
        if (!IsAvailable)
            return;

        activeVisit = true;
        evidenceMarkers = evidence
            .Select(clue => miraMarker.ForEvidence(clue)).ToArray();
        DistrictTravelSession.WitnessVisitStarted = true;
        banner = new MissionBanner(hud);
        evidenceRows = Array.ConvertAll(evidenceLabels, label =>
            new MissionObjectiveRow(label, (RectTransform)label.transform.parent));
        originalButton.onClick.AddListener(SubmitOriginal);
        editedButton.onClick.AddListener(SubmitEdited);
        mira.transform.SetPositionAndRotation(miraWitnessPosition.position, miraWitnessPosition.rotation);
        azlanHome = azlan.transform.position;
        azlan.ConfigureCombat(115f, 28f, kick: true, dodge: true);
        azlanFacing = azlan.transform.rotation;
        closedShop.SetActive(true);
        missionTitle.text = "The Witness on Record";
        missionNumber.text = "MISSION 4";
        missionName.text = "THE WITNESS ON RECORD";
        originalButton.GetComponentInChildren<TMP_Text>(true).text = "Use Mira’s original statement";
        editedButton.GetComponentInChildren<TMP_Text>(true).text = "Use the edited statement";

        WitnessStage saved = DistrictTravelSession.WitnessProgress;
        // A resumed confrontation skips the reveal. Keep Farid outside the arena.
        if (saved >= WitnessStage.Confront)
            farid.transform.SetPositionAndRotation(faridExit.position, faridExit.rotation);
        SetStage(saved == WitnessStage.Combat ? WitnessStage.Confront : saved);
        if (stage == WitnessStage.Choice)
            ShowChoice();
        else if (stage == WitnessStage.Evidence && DistrictTravelSession.WitnessEvidence == AllEvidence)
            Run(RevealAzlan());
    }

    private void LateUpdate()
    {
        if (!activeVisit)
            return;

        if (stage == WitnessStage.Combat && Azlan.IsDefeated && !busy && !player.IsDead)
        {
            azlan.EndFight();
            SetStage(WitnessStage.Choice);
            Run(OfferChoice());
        }

        bool visible = hud.IsVisible && !dialogue.IsPlaying;
        bool showStory = stage != WitnessStage.Choice &&
            (stage != WitnessStage.Travel || !DistrictTravelSession.WitnessReturnedToCentral);
        bool investigating = stage == WitnessStage.Evidence;
        bool heading = showStory && (investigating || stage is WitnessStage.Confront or WitnessStage.Combat);
        missionTitle.transform.parent.gameObject.SetActive(heading);
        if (visible && showStory && investigating)
            foreach (var row in evidenceRows)
                row.Advance(Time.unscaledDeltaTime);
        float bottom = MissionPanelLayout.ArrangeStory(objectiveLabel, evidenceRows, showStory, heading,
            investigating, stage is WitnessStage.Briefing or WitnessStage.Confront or WitnessStage.Travel);
        MissionPanelLayout.Present(missionPanel, treasureHunt, visible, bottom);
        foreach (var marker in evidenceMarkers)
            marker.SetRequested(CanInteract && investigating);
        miraMarker.SetRequested(CanTalkToMira && stage is WitnessStage.Briefing or WitnessStage.Report);
        azlanMarker.SetRequested(CanInteract && stage == WitnessStage.Confront);
        travelMarker.SetRequested(CanInteract && stage == WitnessStage.Travel && !DistrictTravelSession.WitnessReturnedToCentral);
    }

    private void OnDisable()
    {
        if (!activeVisit)
            return;

        activeVisit = false;
        if (originalButton != null)
            originalButton.onClick.RemoveListener(SubmitOriginal);
        if (editedButton != null)
            editedButton.onClick.RemoveListener(SubmitEdited);
        StopAllCoroutines();
        if (farid != null) farid.SetLocomotion(false, false);
        if (azlan != null && azlan.gameObject.activeInHierarchy) Azlan.SetLocomotion(false, false);
        if (dialogue != null && azlan != null)
            dialogue.ReleaseChoiceCamera(Azlan);
        banner.Close();
        if (revealCamera != null)
            revealCamera.enabled = false;
        if (choicePanel != null)
            choicePanel.SetActive(false);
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
            WitnessInteraction.EscortOfficer => EscortStationed,
            WitnessInteraction.Azlan => stage == WitnessStage.Confront ||
                (stage is WitnessStage.Report or WitnessStage.Travel && !azlan.IsReturningHome),
            _ => target is >= 0 and < EvidenceCount && stage == WitnessStage.Evidence && !HasEvidence(target)
        };
    }

    internal void Use(int target, Collider clue)
    {
        if (!CanUse(target))
            return;

        Run(target switch
        {
            WitnessInteraction.EscortOfficer => Speak(escortOfficer, Lines("Fellow Officer",
                stage == WitnessStage.Report
                    ? "Mira’s waiting for you. Talk to her first. I’ll stay close while we arrange a safe place for her."
                    : "I’ll stay with Mira until her ride gets here. Head to the station and ask the Sheriff about the original transfer order.")),
            WitnessInteraction.Azlan when stage == WitnessStage.Confront => ConfrontAzlan(),
            WitnessInteraction.Azlan => Speak(Azlan, Lines("Azlan",
                DistrictTravelSession.SubmittedOriginalStatement
                    ? "Her name is on the record now. Malik will know who spoke up."
                    : "You used the statement I brought. Mira’s name stays out of the report. Leave it that way.")),
            _ => Inspect(target, clue)
        });
    }

    internal void TalkToMira()
    {
        if (!CanTalkToMira)
            return;

        Run(stage switch
        {
            WitnessStage.Briefing => BeginInvestigation(),
            WitnessStage.Confront => Speak(mira, Lines("Mira", "The man who came to the shop is at the workshop. Be careful. I’ll stay here.")),
            WitnessStage.Report => Debrief(),
            WitnessStage.Travel => Speak(mira, Lines("Mira", "Imran wanted the Sheriff to see that order. Look for the original in the station’s records.")),
            _ => Speak(mira, Lines("Mira", "My signed statement is in a pouch by this storefront. Check the print shop for the other papers."))
        });
    }

    internal void RetryAfterPlayerDeath()
    {
        if (!HasActiveFight)
            return;

        azlan.EndFight();
        azlan.transform.SetPositionAndRotation(azlanHome, azlanFacing);
        Azlan.ResetForRecovery();
        Azlan.SetDamageable(false);
        SetStage(WitnessStage.Confront);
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
        StartCoroutine(PlayBriefingMusic());
        yield return Speak(mira, Briefing);
        yield return PlayBanner(startPanel);
        SetStage(WitnessStage.Evidence);
    }

    private IEnumerator PlayBriefingMusic()
    {
        if (!districtMusic || !briefingMusic)
            yield break;

        var original = districtMusic.clip;
        districtMusic.clip = briefingMusic;
        districtMusic.loop = false;
        districtMusic.Play();
        while (districtMusic.isPlaying || AudioListener.pause)
            yield return null;

        if (districtMusic.clip != briefingMusic)
            yield break;
        districtMusic.clip = original;
        districtMusic.loop = true;
        districtMusic.Play();
    }

    private IEnumerator Inspect(int index, Collider clue)
    {
        dialogue.StartEvidenceDialogue(Discoveries[index], clue);
        while (dialogue.IsPlaying)
            yield return null;

        DistrictTravelSession.WitnessEvidence |= 1 << index;
        GameSoundEffects.Instance?.PlayEvidenceCollected();
        evidenceRows[index].MarkComplete(EvidenceNames[index]);
        if (DistrictTravelSession.WitnessEvidence == AllEvidence)
            yield return RevealAzlan();
    }

    private IEnumerator RevealAzlan()
    {
        foreach (var row in evidenceRows)
            row.Dismiss();
        while (Array.Exists(evidenceRows, row => row.IsDismissing))
            yield return null;

        SetStage(WitnessStage.Confront);
        LockControls();
        hud.SetCutsceneActive(true);
        // Activate at home first so the combat controller remembers its return point.
        azlan.transform.SetPositionAndRotation(azlanEntrance.position, azlanEntrance.rotation);
        Transform shot = revealCamera.transform;
        var opening = new Pose(shot.position, shot.rotation);
        revealCamera.enabled = true;
        yield return null;
        while (cameraBrain.IsBlending)
            yield return null;

        Coroutine departure = StartCoroutine(LeaveWorkshop());
        yield return new WaitForSeconds(1.25f);
        Coroutine entrance = StartCoroutine(WalkAzlan());
        const float panDuration = 2f;
        for (float elapsed = 0f; elapsed < panDuration; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / panDuration);
            shot.SetPositionAndRotation(Vector3.Lerp(opening.position, revealEnd.position, t),
                Quaternion.Slerp(opening.rotation, revealEnd.rotation, t));
            yield return null;
        }
        shot.SetPositionAndRotation(revealEnd.position, revealEnd.rotation);
        yield return entrance;
        // Finish the return blend as Farid clears the north edge. Keep interactions
        // locked until his walk has actually completed, even on a slow frame.
        yield return new WaitForSeconds(1.55f);
        revealCamera.enabled = false;
        yield return null;
        while (cameraBrain.IsBlending)
            yield return null;
        shot.SetPositionAndRotation(opening.position, opening.rotation);
        yield return departure;
        hud.SetCutsceneActive(false);
        UnlockControls();
    }

    private IEnumerator WalkAzlan()
    {
        yield return new WaitForSeconds(.85f);
        Azlan.SetLocomotion(true, false);
        // Pass the canopy post before turning towards the confrontation point.
        yield return WalkTo(Azlan, azlanEntrance.position + azlanEntrance.forward * 1.45f, 1.45f);
        yield return WalkTo(Azlan, azlanHome, 1.45f);
        Azlan.SetLocomotion(false, false);
        yield return TurnTo(Azlan, azlanFacing);
    }

    private IEnumerator LeaveWorkshop()
    {
        farid.SetLocomotion(true, false);
        yield return WalkTo(farid, faridTurn.position, 2.2f);
        yield return WalkTo(farid, faridExit.position, 2.2f);
        farid.SetLocomotion(false, false);
        yield return TurnTo(farid, faridExit.rotation);
    }

    private static IEnumerator TurnTo(CharacterCombat actor, Quaternion facing)
    {
        while (Quaternion.Angle(actor.transform.rotation, facing) > .1f)
        {
            actor.transform.rotation = Quaternion.RotateTowards(actor.transform.rotation,
                facing, 360f * Time.deltaTime);
            yield return null;
        }
    }

    private static IEnumerator WalkTo(CharacterCombat actor, Vector3 destination, float speed)
    {
        Transform root = actor.transform;
        Vector3 direction = Vector3.ProjectOnPlane(destination - root.position, Vector3.up);
        if (direction.sqrMagnitude < .0001f) yield break;
        Quaternion facing = Quaternion.LookRotation(direction);
        while (direction.sqrMagnitude > .0001f)
        {
            root.rotation = Quaternion.RotateTowards(root.rotation, facing, 450f * Time.deltaTime);
            Vector3 next = Vector3.MoveTowards(root.position, root.position + direction, speed * Time.deltaTime);
            // The concrete forecourt steps down to ground level beyond the oil drums.
            if (Physics.Raycast(next + Vector3.up * .5f, Vector3.down, out var hit, 1.2f,
                ~0, QueryTriggerInteraction.Ignore))
                next.y = Mathf.MoveTowards(next.y, hit.point.y + .02f, 3f * Time.deltaTime);
            root.position = next;
            direction = Vector3.ProjectOnPlane(destination - next, Vector3.up);
            yield return null;
        }
        root.position = destination;
    }

    private IEnumerator ConfrontAzlan()
    {
        yield return Speak(Azlan, Confrontation);
        yield return MechanicTutorial.Show(this);
        if (azlan.TryBeginFight(player))
        {
            Azlan.SetDamageable(true);
            SetStage(WitnessStage.Combat);
        }
    }

    private IEnumerator OfferChoice()
    {
        LockControls();
        hud.SetCutsceneActive(true);
        while (Azlan.IsHitReacting)
            yield return null;
        dialogue.HoldChoiceCamera(Azlan);
        yield return Speak(Azlan, Offer);
        ShowChoice();
    }

    private void ShowChoice()
    {
        LockControls();
        dialogue.HoldChoiceCamera(Azlan);
        hud.SetChoiceActive(true);
        hud.SetCutsceneActive(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ChoiceThinking.Show(choicePanel, originalButton, editedButton,
            "Mira risked so much to tell me. I owe her every word.",
            "If I use Azlan's version, maybe they'll leave Mira alone.");
    }

    private void SubmitOriginal() => Choose(true);
    private void SubmitEdited() => Choose(false);

    private void Choose(bool original)
    {
        if (busy || stage != WitnessStage.Choice || !choicePanel.activeSelf)
            return;

        choicePanel.SetActive(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Run(CompleteMission(original));
    }

    private IEnumerator CompleteMission(bool original)
    {
        yield return dialogue.SpeakDecision(Azlan, original
            ? "Mira signed her statement, Azlan. I'm filing it exactly as she wrote it."
            : "Give me your version, Azlan. I'll leave Mira's statement out.");
        dialogue.ReleaseChoiceCamera(Azlan);
        reputationText.text = original ? "REPUTATION+" : "REPUTATION-";
        UnlockControls();
        yield return PlayBanner(completedPanel);
        DistrictTravelSession.SubmittedOriginalStatement = original;
        hud.AddRewards(original ? 220 : 320, original ? 10 : -10);
        azlan.ReturnHome();
        SetStage(WitnessStage.Report);
        GameSave.Autosave();
        hud.SetChoiceActive(false);
    }

    private IEnumerator Debrief()
    {
        bool original = DistrictTravelSession.SubmittedOriginalStatement;
        var lines = new System.Collections.Generic.List<DialogueLine>(Lines("Mira",
            original
                ? "I was afraid to put my name on it. Imran put his name on the copy anyway. Thank you for taking it seriously."
                : "He came here because he thought I’d tell the truth. Now the file says I never saw him."));
        if (original)
            lines.Add(new DialogueLine { speakerName = "Fellow Officer", speaker = escortOfficer,
                dialogueText = "I’ll arrange for someone to take you somewhere safe, Mira. We’ll keep the false statement as evidence of what he tried to do." });
        lines.Add(new DialogueLine { speakerName = "Mira", speaker = mira,
            dialogueText = "Imran wanted the Sheriff to see that transfer order. The original should still be in the station’s records. That’s where you need to go." });
        yield return Speak(mira, lines.ToArray());
        DistrictTravelSession.NextDestination = District.CentralDistrict;
        SetStage(WitnessStage.Travel);
    }

    private IEnumerator Speak(CharacterCombat speaker, DialogueLine[] lines)
    {
        dialogue.StartDialogue(lines, speaker);
        while (dialogue.IsPlaying)
            yield return null;
    }

    private IEnumerator PlayBanner(CanvasGroup panel) =>
        banner.Play(panel.gameObject, panel, FadeTime, BannerTime, FadeTime);

    private void SetStage(WitnessStage value)
    {
        stage = value;
        DistrictTravelSession.WitnessProgress = value;
        bool investigating = stage == WitnessStage.Evidence;
        azlan.gameObject.SetActive(stage >= WitnessStage.Confront);
        escortOfficer.gameObject.SetActive(EscortStationed);
        for (int i = 0; i < EvidenceCount; i++)
        {
            evidence[i].gameObject.SetActive(true);
            if (investigating)
                evidenceRows[i].Show(HasEvidence(i) ? EvidenceNames[i] : "......", HasEvidence(i));
            else
                evidenceLabels[i].transform.parent.gameObject.SetActive(false);
        }

        objectiveLabel.text = stage switch
        {
            WitnessStage.Briefing => "Talk to Mira outside the closed print shop",
            WitnessStage.Evidence => "Collect the evidence",
            WitnessStage.Confront => "Confront Azlan at the workshop",
            WitnessStage.Combat => "Defeat Azlan",
            WitnessStage.Report => "Talk to Mira",
            WitnessStage.Travel => "Return to Central District via Grab Car Box",
            _ => ""
        };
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

    private static bool HasEvidence(int index) => (DistrictTravelSession.WitnessEvidence & (1 << index)) != 0;
    private static DialogueLine[] Lines(string speaker, params string[] lines) =>
        Array.ConvertAll(lines, text => new DialogueLine { speakerName = speaker, dialogueText = text });
}
