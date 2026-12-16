using UnityEngine;

// The shared panel's lifetime also covers cancelled and restored choices.
[DisallowMultipleComponent]
public sealed class ChoiceThinking : MonoBehaviour
{
    private static readonly int Thinking = Animator.StringToHash("IsThinking");
    private Animator player;

    private void OnEnable()
    {
        var appearance = FindFirstObjectByType<PlayerCharacterAppearance>();
        if (appearance == null)
            return;

        player = appearance.GetComponentInChildren<Animator>();
        if (player != null)
            player.SetBool(Thinking, true);
    }

    private void OnDisable()
    {
        if (player != null)
            player.SetBool(Thinking, false);
        player = null;
    }
}
