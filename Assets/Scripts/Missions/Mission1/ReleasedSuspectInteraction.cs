using UnityEngine;

[DisallowMultipleComponent]
public sealed class ReleasedSuspectInteraction : PlayerInteractable
{
    private static readonly DialogueLine[] Released =
    {
        new() { speakerName = "Suspicious Person", dialogueText = "I paid you to let me go. I’ve stayed out of your way since then." },
        new() { speakerName = "Suspicious Person", dialogueText = "Every time I see a uniform, I wonder if you told them where to find me." }
    };

    [SerializeField] private MissionFlowController mission;
    [SerializeField] private DialogueManager dialogue;
    [SerializeField] private EnemyCombatController suspect;

    public override bool CanInteract => mission != null && mission.CanTalkToReleasedSuspect &&
        dialogue != null && !dialogue.IsPlaying && suspect != null && suspect.Combat != null &&
        !suspect.Combat.IsDead && !suspect.IsFighting && !suspect.IsReturningHome;

    public override void Interact()
    {
        if (CanInteract)
            dialogue.StartDialogue(Released, suspect.Combat);
    }
}
