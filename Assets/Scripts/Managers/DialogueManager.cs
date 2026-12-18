using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[Serializable]
public class DialogueLine
{
    public string speakerName;

    [TextArea(2, 5)]
    public string dialogueText;

    public Sprite portrait;
    public CharacterCombat speaker;
    [NonSerialized] internal bool showGrabCar;
}

public class DialogueManager : MonoBehaviour
{
    [Header("Dialogue UI")]
    [SerializeField] private GameObject dialoguePanel;
    [SerializeField] private Image portraitImage;
    [SerializeField] private TMP_Text speakerNameText;
    [SerializeField] private TMP_Text dialogueText;
    [SerializeField] private TMP_Text spacePromptText;

    [Header("Character Portraits")]
    [SerializeField] private Sprite malePlayerPortrait;
    [SerializeField] private Sprite femalePlayerPortrait;
    [Tooltip("NPC portrait sprite names match the speaker names used in dialogue.")]
    [SerializeField] private Sprite[] npcPortraits = Array.Empty<Sprite>();

    [Header("Opening Dialogue")]
    [SerializeField] private DialogueLine[] openingDialogue;
    [SerializeField] private CharacterCombat openingSpeaker;

    [Header("Dialogue Facing")]
    [SerializeField] private CharacterCombat player;
    [SerializeField, Min(1f)] private float dialogueTurnSpeed = 540f;

    private const float DialogueCharacterDelay = 0.009f;
    private const string ContinuePrompt = "PRESS SPACE TO CONTINUE";
    private static readonly Color BackgroundColor = new Color32(0, 0, 0, 224);

    private readonly Dictionary<Transform, Quaternion> originalModelRotations = new();
    private readonly DialogueCamera conversationCamera = new();
    private TypewriterEffect dialogueTypewriter;
    private Sprite defaultPortrait;
    private DialogueLine[] activeDialogue;
    private CharacterCombat defaultSpeaker;
    private CharacterCombat activeSpeaker;
    private CharacterCombat dialoguePartner;
    private CharacterCombat framedPartner;
    private CharacterCombat choiceCameraPartner;
    private bool frameSpeakers;
    private int currentLine;
    private bool isPlaying;
    private bool isOpeningDialogue;
    private CursorLockMode cursorLockStateBeforeDialogue;
    private bool cursorVisibleBeforeDialogue;
    private bool cursorStateSaved;

    public bool IsPlaying => isPlaying;
    internal bool HasOpeningDialogue => openingDialogue is { Length: > 0 };

    public event Action DialogueStarted;
    public event Action DialogueEnded;
    public event Action OpeningDialogueEnded;

    private void Awake()
    {
        if (spacePromptText == null && dialoguePanel != null)
            spacePromptText = CreateSpacePrompt();

        if (portraitImage != null)
        {
            defaultPortrait = portraitImage.sprite;
            portraitImage.preserveAspect = true;
        }

        dialogueTypewriter = GetTypewriter(dialogueText);
        if (spacePromptText != null)
        {
            spacePromptText.text = ContinuePrompt;
            spacePromptText.maxVisibleCharacters = int.MaxValue;
            spacePromptText.gameObject.SetActive(false);
        }

        if (dialoguePanel != null)
        {
            if (dialoguePanel.TryGetComponent(out Image background))
            {
                background.sprite = null;
                background.type = Image.Type.Simple;
                background.color = BackgroundColor;
            }

            dialoguePanel.SetActive(false);
        }
    }

    private static TypewriterEffect GetTypewriter(TMP_Text label)
    {
        if (label == null)
            return null;
        return label.TryGetComponent(out TypewriterEffect effect)
            ? effect
            : label.gameObject.AddComponent<TypewriterEffect>();
    }

    private TMP_Text CreateSpacePrompt()
    {
        GameObject promptObject = new GameObject(
            "SpacePrompt",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        promptObject.transform.SetParent(dialoguePanel.transform, false);

        RectTransform rect = promptObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 16f);
        rect.sizeDelta = new Vector2(-32f, 40f);

        TextMeshProUGUI prompt = promptObject.GetComponent<TextMeshProUGUI>();
        if (dialogueText != null)
            prompt.font = dialogueText.font;
        prompt.fontSize = 22f;
        prompt.fontStyle = FontStyles.Bold;
        prompt.alignment = TextAlignmentOptions.Center;
        prompt.color = dialogueText != null ? dialogueText.color : Color.white;
        prompt.raycastTarget = false;
        promptObject.transform.SetAsLastSibling();
        return prompt;
    }

    private void Update()
    {
        if (!isPlaying) return;
        conversationCamera.UpdateGrabCarView();
        if (!SpacePressed())
            return;

        if (dialogueTypewriter.IsTyping)
        {
            dialogueTypewriter.CompleteTyping();
            return;
        }

        AdvanceDialogue();
    }

    private void LateUpdate()
    {
        if (!isPlaying || player == null || dialoguePartner == null)
            return;

        Transform playerModel = player.ModelTransform;
        Transform partnerModel = dialoguePartner.ModelTransform;
        if (playerModel == null || partnerModel == null || playerModel == partnerModel)
            return;

        Vector3 direction = Vector3.ProjectOnPlane(partnerModel.position - playerModel.position, Vector3.up);
        if (direction.sqrMagnitude < 0.0001f)
            return;

        TurnModel(playerModel, direction);
        TurnModel(partnerModel, -direction);
    }

    private void TurnModel(Transform model, Vector3 direction)
    {
        originalModelRotations.TryAdd(model, model.localRotation);
        Quaternion facing = Quaternion.LookRotation(direction, Vector3.up);
        model.rotation = Quaternion.RotateTowards(model.rotation, facing,
            dialogueTurnSpeed * Time.unscaledDeltaTime);
    }

    private void RestoreModelRotations()
    {
        foreach (var entry in originalModelRotations)
        {
            if (entry.Key != null)
                entry.Key.localRotation = entry.Value;
        }

        originalModelRotations.Clear();
    }

    public void StartOpeningDialogue()
    {
        StartDialogueInternal(openingDialogue, true, openingSpeaker, true);
    }

    internal void StartEvidenceDialogue(string text, Collider clue)
    {
        StartDialogueInternal(new[] { new DialogueLine { speakerName = "You", dialogueText = text } },
            false, player, false);
        if (isPlaying && clue) conversationCamera.ShowEvidence(transform, clue);
    }

    public void StartDialogue(DialogueLine[] lines)
    {
        StartDialogue(lines, null);
    }

    public void StartDialogue(DialogueLine[] lines, CharacterCombat speaker)
    {
        StartDialogueInternal(lines, false, speaker, true);
    }

    internal System.Collections.IEnumerator SpeakDecision(CharacterCombat partner, string response)
    {
        // Keep the two-person shot while the officer delivers the chosen answer.
        StartDialogue(new[] { new DialogueLine { speakerName = "You", speaker = player, dialogueText = response } }, partner);
        while (IsPlaying) yield return null;
    }

    internal void HoldChoiceCamera(CharacterCombat partner)
    {
        if (partner == null)
            return;

        choiceCameraPartner = partner;
        FramePartner(partner);
    }

    internal void ReleaseChoiceCamera(CharacterCombat partner)
    {
        if (!ReferenceEquals(choiceCameraPartner, partner))
            return;

        choiceCameraPartner = null;
        if (!isPlaying)
            RestoreConversationPresentation();
    }

    internal void StartStagedDialogue(DialogueLine[] lines, CharacterCombat speaker)
    {
        StartDialogueInternal(lines, false, speaker, false);
    }

    private void StartDialogueInternal(DialogueLine[] lines, bool opening, CharacterCombat speaker, bool useConversationCamera)
    {
        if (isPlaying)
            return;

        if (dialoguePanel == null ||
            speakerNameText == null ||
            dialogueText == null)
        {
            Debug.LogError(
                "DialogueManager: Assign the dialogue panel, speaker name, and dialogue text."
            );
            return;
        }

        if (lines == null || lines.Length == 0)
        {
            Debug.LogWarning("DialogueManager: No dialogue lines were provided.");
            return;
        }

        activeDialogue = lines;
        defaultSpeaker = speaker;
        dialoguePartner = speaker != player ? speaker : null;
        frameSpeakers = useConversationCamera;
        currentLine = 0;
        isPlaying = true;
        isOpeningDialogue = opening;

        cursorLockStateBeforeDialogue = Cursor.lockState;
        cursorVisibleBeforeDialogue = Cursor.visible;
        cursorStateSaved = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        dialoguePanel.SetActive(true);
        if (spacePromptText != null)
            spacePromptText.gameObject.SetActive(true);
        ShowCurrentLine();
        DialogueStarted?.Invoke();
    }

    public void AdvanceDialogue()
    {
        if (!isPlaying)
            return;

        currentLine++;

        if (currentLine >= activeDialogue.Length)
        {
            EndDialogue();
            return;
        }

        ShowCurrentLine();
    }

    private void ShowCurrentLine()
    {
        DialogueLine line = activeDialogue[currentLine];
        SetActiveSpeaker(line.speaker != null ? line.speaker : defaultSpeaker);
        speakerNameText.text = line.speakerName;
        dialogueTypewriter.StartTyping(line.dialogueText, DialogueCharacterDelay);

        if (portraitImage != null)
        {
            portraitImage.sprite = ResolvePortrait(line);
            portraitImage.gameObject.SetActive(portraitImage.sprite != null);
        }
        if (frameSpeakers)
        {
            FramePartner(dialoguePartner);
            conversationCamera.SetGrabCarView(line.showGrabCar);
        }
    }

    private void FramePartner(CharacterCombat partner)
    {
        if (partner == null || partner == framedPartner)
            return;

        framedPartner = partner;
        conversationCamera.Show(transform, player, partner);
    }

    private void RestoreConversationPresentation()
    {
        framedPartner = null;
        conversationCamera.Hide();
        RestoreModelRotations();
    }

    private Sprite ResolvePortrait(DialogueLine line)
    {
        if (line.portrait != null && line.portrait != defaultPortrait)
            return line.portrait;
        if (activeSpeaker != null && activeSpeaker == player)
        {
            Sprite playerPortrait = PlayerCharacterAppearance.SelectedCharacter == PlayableCharacter.Female
                ? femalePlayerPortrait : malePlayerPortrait;
            return playerPortrait != null ? playerPortrait : defaultPortrait;
        }
        foreach (Sprite portrait in npcPortraits)
            if (portrait != null && portrait.name == line.speakerName)
                return portrait;

        return defaultPortrait;
    }

    private void EndDialogue()
    {
        bool wasOpeningDialogue = isOpeningDialogue;

        isPlaying = false;
        isOpeningDialogue = false;
        activeDialogue = null;
        defaultSpeaker = null;
        dialoguePartner = null;
        SetActiveSpeaker(null);
        if (choiceCameraPartner == null)
            RestoreConversationPresentation();

        if (dialoguePanel != null)
            dialoguePanel.SetActive(false);

        if (spacePromptText != null)
            spacePromptText.gameObject.SetActive(false);

        DialogueEnded?.Invoke();

        if (cursorStateSaved)
        {
            Cursor.lockState = cursorLockStateBeforeDialogue;
            Cursor.visible = cursorVisibleBeforeDialogue;
            cursorStateSaved = false;
        }

        if (wasOpeningDialogue)
            OpeningDialogueEnded?.Invoke();
    }

    private void OnDisable()
    {
        choiceCameraPartner = null;
        SetActiveSpeaker(null);
        RestoreConversationPresentation();
    }

    private void OnEnable()
    {
        if (!isPlaying)
            return;

        DialogueLine line = activeDialogue[currentLine];
        SetActiveSpeaker(line.speaker != null ? line.speaker : defaultSpeaker);
        if (frameSpeakers)
            FramePartner(dialoguePartner);
    }

    private void SetActiveSpeaker(CharacterCombat speaker)
    {
        if (activeSpeaker == speaker)
            return;

        if (activeSpeaker != null)
            activeSpeaker.SetTalking(false);

        activeSpeaker = speaker;
        if (activeSpeaker != null)
        {
            if (activeSpeaker != player)
                dialoguePartner = activeSpeaker;

            activeSpeaker.SetTalking(true);
        }
    }

    private bool SpacePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null &&
            Keyboard.current.spaceKey.wasPressedThisFrame)
            return true;
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Space))
            return true;
#endif
        return false;
    }
}
