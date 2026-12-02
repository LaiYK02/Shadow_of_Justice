
using System.Collections;
using TMPro;
using UnityEngine;

public class TypewriterEffect : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TMP_Text targetText;

    [Header("Typing Settings")]
    [SerializeField, Min(0.001f)]
    private float characterDelay = 0.035f;

    private Coroutine typingCoroutine;

    public bool IsTyping => typingCoroutine != null;

    private void Awake()
    {
        if (targetText == null)
            targetText = GetComponent<TMP_Text>();
    }

    public void StartTyping(string message) => StartTyping(message, characterDelay);

    public void StartTyping(string message, float delay)
    {
        CompleteTyping();

        if (targetText == null)
        {
            Debug.LogError("TypewriterEffect: Target Text is missing.");
            return;
        }

        targetText.text = message;
        targetText.maxVisibleCharacters = 1;
        targetText.ForceMeshUpdate();

        int totalCharacters = targetText.textInfo.characterCount;
        if (totalCharacters > 1)
        {
            GameSoundEffects.Instance?.StartTyping(this);
            typingCoroutine = StartCoroutine(TypeText(totalCharacters, Mathf.Max(0.001f, delay)));
        }
    }

    private IEnumerator TypeText(int totalCharacters, float delay)
    {
        float elapsed = 0f;
        while (targetText.maxVisibleCharacters < totalCharacters)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            int count = 1 + Mathf.FloorToInt(elapsed / delay);
            targetText.maxVisibleCharacters = Mathf.Min(totalCharacters, count);
        }

        typingCoroutine = null;
        GameSoundEffects.Instance?.StopTyping(this);
    }

    public void CompleteTyping()
    {
        if (!IsTyping)
            return;

        StopCoroutine(typingCoroutine);
        typingCoroutine = null;
        GameSoundEffects.Instance?.StopTyping(this);
        if (targetText != null)
            targetText.maxVisibleCharacters = int.MaxValue;
    }

    private void OnDisable() => CompleteTyping();
}
