using UnityEngine;

// Turn the visual model only. The mission owns the NPC's root, navigation and collider.
[DisallowMultipleComponent]
public sealed class StandingNpcReaction : MonoBehaviour
{
    internal static readonly int RibHit = Animator.StringToHash("Base Layer.Civilian Rib Hit");
    private static readonly int Point = Animator.StringToHash("Base Layer.Angry Point");
    private Animator body;
    private Transform attacker;
    private Quaternion original;

    internal static void Play(Animator model, Transform player)
    {
        if (!model.TryGetComponent<StandingNpcReaction>(out var reaction))
            reaction = model.gameObject.AddComponent<StandingNpcReaction>();

        // A follow-up attack must not replace the original facing with a mid-turn pose.
        if (!reaction.body)
            reaction.original = model.transform.localRotation;
        reaction.body = model;
        reaction.attacker = player;
        reaction.enabled = true;
        model.CrossFadeInFixedTime(RibHit, .035f, 0, 0f);
    }

    private void LateUpdate()
    {
        if (!body || !body.isActiveAndEnabled || !attacker)
        {
            enabled = false;
            return;
        }

        var current = body.GetCurrentAnimatorStateInfo(0).fullPathHash;
        var next = body.IsInTransition(0) ? body.GetNextAnimatorStateInfo(0).fullPathHash : 0;
        if (current == RibHit || next == RibHit || current == Point || next == Point)
        {
            var direction = Vector3.ProjectOnPlane(attacker.position - transform.position, Vector3.up);
            if (direction.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(direction), 540f * Time.deltaTime);
            return;
        }

        transform.localRotation = Quaternion.RotateTowards(transform.localRotation, original, 450f * Time.deltaTime);
        if (Quaternion.Angle(transform.localRotation, original) < .1f)
            enabled = false;
    }

    private void OnDisable()
    {
        if (body) transform.localRotation = original;
        body = null;
        attacker = null;
    }
}
