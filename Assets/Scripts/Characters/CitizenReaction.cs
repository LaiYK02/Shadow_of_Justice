using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(Animator), typeof(CapsuleCollider))]
public sealed class CitizenReaction : MonoBehaviour
{
    private static readonly int Shoved = Animator.StringToHash("Shoved Reaction With Spin");
    private static readonly int Mirrored = Animator.StringToHash("Shoved Reaction With Spin Mirrored");
    private static readonly int Point = Animator.StringToHash("Angry Point");
    private Animator body;
    private CapsuleCollider solid;
    private Transform hips;
    private const float ImpactTime = 1.33f;
    private CharacterController player;
    private int reaction;
    private bool fleeing;

    internal void ReceiveStrike()
    {
        // Interrupt any sprint collision reaction. The animator exits directly to Running1.
        player = null;
        reaction = 0;
        fleeing = true;
        body.speed = 1f;
        body.CrossFadeInFixedTime(StandingNpcReaction.RibHit, .035f, 0, 0f);
    }

    internal bool IsRecoiling =>
        body.GetCurrentAnimatorStateInfo(0).fullPathHash == StandingNpcReaction.RibHit ||
        (body.IsInTransition(0) && body.GetNextAnimatorStateInfo(0).fullPathHash == StandingNpcReaction.RibHit);

    private void Awake()
    {
        body = GetComponent<Animator>();
        solid = GetComponent<CapsuleCollider>();
        hips = body.GetBoneTransform(HumanBodyBones.Hips);
    }

    internal void Resume()
    {
        fleeing = false;
        player = null;
        reaction = 0;
        solid.enabled = true;
    }

    internal void Escape(bool combat)
    {
        fleeing = true;
        player = null;
        reaction = 0;
        // Local witnesses remain hittable. Clear the arena for scripted fights.
        solid.enabled = !combat;
    }

    internal void Shove(CharacterController runner)
    {
        if (fleeing || reaction != 0 || player || !solid.enabled) return;
        player = runner;
        // Resolve the side before the spin or the turn towards the player.
        Vector3 from = runner.transform.position - transform.position;
        reaction = Vector3.Dot(transform.right, from) > 0 ? Mirrored : Shoved;
        // Skip the walking lead-in. Both states use the same source clip.
        body.speed = 1f;
        body.CrossFadeInFixedTime(reaction, .035f, 0, ImpactTime);
    }

    private void LateUpdate()
    {
        // The source has two metres of translation baked into the humanoid pose.
        // Anchor the hips horizontally, retaining the spin and vertical motion.
        if (reaction == 0 || (reaction == Point && !body.IsInTransition(0))) return;
        Vector3 p = transform.position;
        p.y = hips.position.y;
        hips.position = p;
    }

    // The route owns movement and calls this before advancing its sidewalk position.
    internal bool UpdateReaction(int walk)
    {
        if (reaction == 0)
        {
            // Holding sprint into one contact must not start another spin.
            if (player && (player.transform.position - transform.position).sqrMagnitude > .81f)
                player = null;
            return false;
        }
        var state = body.GetCurrentAnimatorStateInfo(0);
        bool finished = !body.IsInTransition(0) && state.shortNameHash == reaction &&
                        state.normalizedTime >= 1f;
        if (reaction != Point && finished && player)
        {
            reaction = Point;
            body.CrossFadeInFixedTime(Point, .16f, 0, 0f);
        }
        else if (finished || !player)
        {
            body.CrossFadeInFixedTime(walk, .18f, 0, 0f);
            reaction = 0;
            return false;
        }

        if (reaction == Point)
        {
            Vector3 direction = player.transform.position - transform.position;
            direction.y = 0;
            if (direction.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(direction), 720f * Time.deltaTime);
        }
        return true;
    }
}
