using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public sealed class DeveloperModeCode : MonoBehaviour
{
    private const string Code = "DEVELOPERMODE";

    [SerializeField] private GameObject status;

    private int matchedCharacters;

#if ENABLE_INPUT_SYSTEM
    private Keyboard keyboard;
#endif

    private void OnEnable()
    {
        status.SetActive(DeveloperMode.Enabled);
#if ENABLE_INPUT_SYSTEM
        WatchKeyboard(Keyboard.current);
#endif
    }

    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        WatchKeyboard(Keyboard.current);
        if (keyboard != null)
            return;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        foreach (char character in Input.inputString)
            ReadCharacter(character);
#endif
    }

    private void OnDisable()
    {
        matchedCharacters = 0;
#if ENABLE_INPUT_SYSTEM
        WatchKeyboard(null);
#endif
    }

#if ENABLE_INPUT_SYSTEM
    private void WatchKeyboard(Keyboard current)
    {
        if (keyboard == current)
            return;
        if (keyboard != null)
            keyboard.onTextInput -= ReadCharacter;
        keyboard = current;
        if (keyboard != null)
            keyboard.onTextInput += ReadCharacter;
    }
#endif

    private void ReadCharacter(char character)
    {
        char letter = char.ToUpperInvariant(character);
        matchedCharacters = letter == Code[matchedCharacters] ? matchedCharacters + 1 : letter == Code[0] ? 1 : 0;
        if (matchedCharacters != Code.Length)
            return;

        matchedCharacters = 0;
        DeveloperMode.ToggleEnabled();
        status.SetActive(DeveloperMode.Enabled);
    }
}
