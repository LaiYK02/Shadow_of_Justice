using UnityEngine;

public class SuspectEscapeTarget : MonoBehaviour
{
    private static readonly int Exhausted = Animator.StringToHash("IsExhausted");
    private Animator animator;

    public bool IsEscaping { get; private set; }
    public bool IsStopped { get; private set; }
    public bool IsInCombat { get; private set; }

    private void Awake() => animator = GetComponentInChildren<Animator>(true);

    public void BeginEscape()
    {
        IsEscaping = true;
        IsStopped = false;
        IsInCombat = false;
        SetExhausted(false);
    }

    internal void ReachEscapeDestination() => SetExhausted(true);

    public void StopEscaping()
    {
        if (!IsEscaping)
            return;

        IsStopped = true;
        SetExhausted(false);
    }

    public void BeginCombat()
    {
        IsEscaping = false;
        IsInCombat = true;
    }

    private void SetExhausted(bool exhausted)
    {
        if (animator != null && animator.runtimeAnimatorController != null)
            animator.SetBool(Exhausted, exhausted);
    }
}
