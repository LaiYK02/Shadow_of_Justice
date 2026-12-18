using Unity.Cinemachine;
using UnityEngine;

internal sealed class DialogueCamera
{
    private const float CameraRadius = 0.16f;
    private const float VerticalOffset = 0.24f;
    private static readonly float[] SideAngles = { 0f, -25f, 25f, -48f, 48f, -65f, 65f };
    private static readonly float[] EvidenceAngles = { 0f, -30f, 30f, -60f, 60f, -90f, 90f, 180f };
    private static readonly float[] FieldsOfView = { 46f, 58f };
    private readonly RaycastHit[] hits = new RaycastHit[32];
    private readonly Collider[] nearby = new Collider[24];
    private CinemachineCamera shot;
    private CinemachineCamera reveal;
    private Pose conversation;
    private float conversationFov;
    private float progress;
    private bool facingBox;

    internal void SetGrabCarView(bool show)
    {
        facingBox = show;
        if (!show || reveal != null || shot == null || !shot.enabled) return;
        var box = Object.FindFirstObjectByType<GrabCarBoxInteraction>();
        if (box == null) return;
        reveal = box.GetComponentInChildren<CinemachineCamera>(true);
        conversation = new Pose(shot.transform.position, shot.transform.rotation);
        conversationFov = shot.Lens.FieldOfView;
    }

    internal void UpdateGrabCarView()
    {
        if (reveal == null || (facingBox && progress >= 1f)) return;
        // Retrace the same arc if the player advances mid-reveal.
        progress = Mathf.MoveTowards(progress, facingBox ? 1f : 0f, Time.unscaledDeltaTime / 2.4f);
        float t = Mathf.SmoothStep(0f, 1f, progress);
        var end = reveal.transform;
        var position = Vector3.Lerp(conversation.position, end.position, t)
            + Vector3.up * (56f * t * (1f - t));
        var focus = end.position + end.forward * 5.5f;
        var rotation = Quaternion.Slerp(conversation.rotation, Quaternion.LookRotation(focus - position),
            Mathf.SmoothStep(0f, 1f, progress * 3f));
        shot.transform.SetPositionAndRotation(position, rotation);
        shot.Lens.FieldOfView = Mathf.Lerp(conversationFov, reveal.Lens.FieldOfView, t);
        if (progress == 0f) reveal = null;
    }

    internal void Show(Transform owner, CharacterCombat player, CharacterCombat partner)
    {
        Camera view = Camera.main;
        if (view == null || !view.TryGetComponent(out CinemachineBrain brain) ||
            player == null || partner == null || player == partner)
        {
            Hide();
            return;
        }

        var left = new UpperBody(player);
        var right = new UpperBody(partner);
        Vector3 centre = (left.Head + left.Waist + right.Head + right.Waist) * 0.25f;
        Vector3 line = Vector3.ProjectOnPlane(right.Waist - left.Waist, Vector3.up);
        if (line.sqrMagnitude < 0.01f)
        {
            Hide();
            return;
        }

        Vector3 side = Vector3.Cross(line.normalized, Vector3.up);
        float bestScore = float.PositiveInfinity;
        Vector3 bestPosition = default;
        Quaternion bestRotation = default;
        float bestFov = 0f;
        foreach (float fov in FieldsOfView)
        {
            float vertical = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float horizontal = vertical * view.aspect;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                foreach (float angle in SideAngles)
                {
                    Vector3 outward = Quaternion.AngleAxis(angle, Vector3.up) * (side * sign);
                    Quaternion rotation = Quaternion.LookRotation(-outward - Vector3.up * 0.12f);
                    Quaternion toCamera = Quaternion.Inverse(rotation);
                    float distance = Mathf.Max(2.05f,
                        left.GetFramingDistance(centre, toCamera, horizontal, vertical),
                        right.GetFramingDistance(centre, toCamera, horizontal, vertical));
                    Vector3 position = centre -
                        rotation * new Vector3(0f, VerticalOffset * vertical * distance, distance);
                    if (CameraOverlaps(position, player.transform, partner.transform))
                        continue;

                    int blocked = OcclusionCount(position, left, player.transform, partner.transform) +
                        OcclusionCount(position, right, player.transform, partner.transform);
                    if (blocked > 2)
                        continue;

                    // Prefer a clear two-shot and stay on the player's side of the scene when possible.
                    float score = 100f * blocked + distance * 0.45f + Mathf.Abs(angle) * 0.027f +
                        Vector3.Distance(position, view.transform.position) * 0.16f + (fov - FieldsOfView[0]) * 0.065f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestPosition = position;
                        bestRotation = rotation;
                        bestFov = fov;
                    }
                }
            }
        }

        if (bestFov <= 0f)
        {
            Hide();
            return;
        }

        Frame(owner, brain, view, bestPosition, bestRotation, bestFov);
    }

    internal void ShowEvidence(Transform owner, Collider clue)
    {
        var view = Camera.main;
        if (!view || !view.TryGetComponent(out CinemachineBrain brain)) return;
        var bounds = clue.bounds;
        var interaction = clue.GetComponentInParent<PlayerInteractable>();
        var centre = bounds.center;
        var towardsCamera = Vector3.ProjectOnPlane(view.transform.position - centre, Vector3.up).normalized;
        if (towardsCamera == Vector3.zero) towardsCamera = Vector3.back;
        float distance = Mathf.Clamp(bounds.extents.magnitude * 2.6f, 1.1f, 4f);
        // Face upright documents squarely, and look down on tabletop and ground clues.
        bool upright = bounds.size.y > Mathf.Min(bounds.size.x, bounds.size.z) * 2f;
        if (upright)
        {
            var normal = bounds.size.x < bounds.size.z ? Vector3.right : Vector3.forward;
            towardsCamera = Vector3.Dot(normal, towardsCamera) < 0 ? -normal : normal;
        }
        foreach (float angle in EvidenceAngles)
        {
            var side = Quaternion.AngleAxis(angle, Vector3.up) * towardsCamera;
            var direction = (side + Vector3.up * (upright ? .22f : 1.45f)).normalized;
            var position = centre + direction * distance;
            if (Physics.CheckSphere(position, CameraRadius, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (Physics.Linecast(position, centre, out var hit, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider != clue && !hit.transform.IsChildOf(clue.transform)
                && !(interaction && interaction.AllowsSightPast(hit.collider))) continue;
            // Leave space below the evidence for the dialogue box.
            var rotation = Quaternion.LookRotation(-direction) * Quaternion.Euler(6f, 0f, 0f);
            Frame(owner, brain, view, position, rotation, 44f);
            return;
        }
    }

    private void Frame(Transform owner, CinemachineBrain brain, Camera view, Vector3 bestPosition,
        Quaternion bestRotation, float bestFov)
    {
        if (shot == null)
        {
            var cameraObject = new GameObject("Dialogue Camera");
            cameraObject.transform.SetParent(owner, false);
            shot = cameraObject.AddComponent<CinemachineCamera>();
            shot.Priority = 50;
        }

        var lens = LensSettings.Default;
        lens.FieldOfView = bestFov;
        lens.NearClipPlane = 0.06f;
        lens.FarClipPlane = view.farClipPlane;
        shot.Lens = lens;
        shot.OutputChannel = brain.ChannelMask;
        shot.transform.SetPositionAndRotation(bestPosition, bestRotation);
        shot.PreviousStateIsValid = false;
        shot.enabled = true;
    }

    internal void Hide()
    {
        reveal = null;
        progress = 0f;
        if (shot != null)
            shot.enabled = false;
    }

    private bool CameraOverlaps(Vector3 position, Transform player, Transform partner)
    {
        int count = Physics.OverlapSphereNonAlloc(position, CameraRadius, nearby, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!BelongsToSpeaker(nearby[i].transform, player, partner))
                return true;
        return count == nearby.Length;
    }

    private int OcclusionCount(Vector3 position, UpperBody body, Transform player, Transform partner)
    {
        // A shot with a hidden face is unusable. A partial view of the lower torso
        // can still work when a counter or a railing is the only foreground object.
        if (IsBlocked(position, body.Head - Vector3.up * 0.16f, player, partner))
            return 3;
        return IsBlocked(position, Vector3.Lerp(body.Waist, body.Head, 0.28f), player, partner) ? 1 : 0;
    }

    private bool IsBlocked(Vector3 position, Vector3 point, Transform player, Transform partner)
    {
        Vector3 direction = point - position;
        int count = Physics.RaycastNonAlloc(position, direction.normalized, hits, direction.magnitude, ~0,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!BelongsToSpeaker(hits[i].collider.transform, player, partner))
                return true;
        return count == hits.Length;
    }

    private static bool BelongsToSpeaker(Transform collider, Transform player, Transform partner) =>
        collider.IsChildOf(player) || collider.IsChildOf(partner);

    private readonly struct UpperBody
    {
        private const float HalfWidth = 0.42f;
        internal readonly Vector3 Head;
        internal readonly Vector3 Waist;

        internal UpperBody(CharacterCombat actor)
        {
            Transform model = actor.ModelTransform;
            Vector3 feet = model != null ? model.position : actor.transform.position;
            Head = feet + Vector3.up * 1.85f;
            Waist = feet + Vector3.up * 0.85f;
            if (model != null && model.TryGetComponent(out Animator animator) && animator.isHuman)
            {
                Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                // Use the actor's horizontal position so starting during a turning animation
                // doesn't aim the frame at a transient head or pelvis pose.
                if (head != null && head.position.y - feet.y > 0.9f)
                    Head.y = head.position.y + 0.29f;
                if (hips != null && hips.position.y - feet.y > 0.4f)
                    Waist.y = hips.position.y - 0.12f;
            }
        }

        internal float GetFramingDistance(Vector3 centre, Quaternion toCamera, float horizontal, float vertical)
        {
            Vector3 top = toCamera * (Head - centre);
            Vector3 bottom = toCamera * (Waist - centre);
            // The lower third belongs to the dialogue panel. Leave headroom and pad the shoulders.
            const float lower = -0.25f;
            const float upper = 0.84f;
            float topDistance = (top.y / vertical - upper * top.z) / (upper - VerticalOffset);
            float bottomDistance = (lower * bottom.z - bottom.y / vertical) / (VerticalOffset - lower);
            float widthDistance = Mathf.Max(
                (Mathf.Abs(top.x) + HalfWidth) / (0.78f * horizontal) - top.z,
                (Mathf.Abs(bottom.x) + HalfWidth) / (0.78f * horizontal) - bottom.z);
            return Mathf.Max(widthDistance, topDistance, bottomDistance);
        }
    }
}
