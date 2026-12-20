using System.Collections.Generic;
using UnityEngine;

// Each route is one continuous footway. Ordered children are sidewalk points.
// A point's children lead from the pavement to the entrance, in walking order.
public sealed class CitizenRoute : MonoBehaviour
{
    private static readonly int Idle = Animator.StringToHash("Idle1");
    private static readonly int Run = Animator.StringToHash("Running1");
    [SerializeField] private Animator[] citizens;
    [SerializeField, Range(0, .35f)] private float passingOffset = .18f;
    [Tooltip("World coordinate of the road edge along the axis towards the buildings.")]
    [SerializeField] private float roadEdge;

    private sealed class Path
    {
        public readonly List<Vector3> points = new();
        public readonly List<float> distances = new();
        public float Length => distances[^1];

        public void Add(Vector3 position)
        {
            distances.Add(points.Count == 0 ? 0 : Length + Vector3.Distance(points[^1], position));
            points.Add(position);
        }

        public Vector3 Sample(float distance, float offset = 0)
        {
            for (int i = 1; i < points.Count; i++)
            {
                if (distance > distances[i]) continue;
                var a = points[i - 1];
                var b = points[i];
                var p = Vector3.Lerp(a, b, Mathf.InverseLerp(distances[i - 1], distances[i], distance));
                return p + Vector3.Cross(Vector3.up, b - a).normalized * offset;
            }
            return points[^1];
        }
    }

    private sealed class Entrance
    {
        public float along;
        public readonly Path approach = new();
    }

    private sealed class Walker
    {
        public Animator body;
        public CitizenReaction reaction;
        public Entrance destination, branch;
        public float along, depth, wait, speed;
        public int walk;
        public bool fleeing;
        public bool localPanic;
        public int passSide;
        public Transform passing;
        public float stalled, lastProgress;
        public bool idle;
        public float blockedTime;

        public void ResetWaiting()
        {
            idle = false;
            blockedTime = 0f;
        }

        public void SetWaiting(bool blocked)
        {
            // Ignore momentary pauses while finding a gap or turning a corner.
            blockedTime = blocked ? blockedTime + Time.deltaTime : 0f;
            bool shouldIdle = blockedTime >= .1f;
            if (idle == shouldIdle) return;
            idle = shouldIdle;
            body.CrossFadeInFixedTime(idle ? Idle : (fleeing ? Run : walk), idle ? .2f : .15f, 0);
        }
    }

    private readonly Path pavement = new();
    private readonly List<Entrance> doors = new();
    private readonly List<Walker> walkers = new();
    private const float PersonalSpace = .72f;
    private readonly List<Transform> pedestrians = new();
    private CombatArena[] arenas;
    private CharacterController player;
    private Vector3 inland;
    private readonly Collider[] nearby = new Collider[16];

    private void Start()
    {
        arenas = FindObjectsByType<CombatArena>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var movement = FindFirstObjectByType<PlayerMovement>(FindObjectsInactive.Include);
        if (movement) player = movement.GetComponent<CharacterController>();
        // Use live positions even when a fleeing citizen has no solid collider.
        foreach (var body in FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (body.gameObject.scene == gameObject.scene && body.isHuman &&
                !body.GetComponentInParent<PlayerMovement>(true))
                pedestrians.Add(body.transform);
        foreach (Transform point in transform)
        {
            pavement.Add(point.position);
            if (point.childCount == 0) continue;
            var door = new Entrance { along = pavement.Length };
            door.approach.Add(point.position);
            foreach (Transform step in point) door.approach.Add(step.position);
            doors.Add(door);
        }
        if (doors.Count < 2)
        {
            Debug.LogError("A citizen route needs at least two entrances.", this);
            enabled = false;
            return;
        }
        var approach = doors[0].approach.points;
        var side = approach[^1] - approach[0];
        inland = Mathf.Abs(side.x) > Mathf.Abs(side.z) ? Vector3.right * Mathf.Sign(side.x)
                                                       : Vector3.forward * Mathf.Sign(side.z);
        for (int i = 0; i < citizens.Length; i++)
        {
            var w = new Walker
            {
                body = citizens[i], speed = Random.Range(1.28f, 1.62f),
                along = pavement.Length * (i + .5f) / citizens.Length,
                walk = Animator.StringToHash("Walking" + (1 + i % 4))
            };
            w.body.transform.position = pavement.Sample(w.along);
            w.reaction = w.body.GetComponent<CitizenReaction>();
            w.reaction.Resume();
            w.destination = doors[Random.Range(0, doors.Count)];
            w.body.Play(w.walk, 0, Random.value);
            walkers.Add(w);
        }
    }

    private void Update()
    {
        if (Time.deltaTime <= 0) return;
        bool combat = false;
        foreach (var arena in arenas)
            if (arena && arena.IsOpen) { combat = true; break; }
        foreach (var w in walkers) Tick(w, combat);
    }

    internal void AlertNearby(Vector3 impact, float radius)
    {
        foreach (var w in walkers)
            if (w.body.gameObject.activeInHierarchy &&
                (w.body.transform.position - impact).sqrMagnitude <= radius * radius)
                w.localPanic = true;
    }

    private void Tick(Walker w, bool combat)
    {
        if (combat && w.localPanic)
        {
            w.localPanic = false;
            if (w.fleeing) w.reaction.Escape(true);
        }
        if (!w.body.gameObject.activeSelf)
        {
            if (combat) return;
            if (w.fleeing)
            {
                w.fleeing = false;
                w.wait = w.localPanic ? Random.Range(6f, 10f) : Random.Range(.35f, 2f);
                w.localPanic = false;
            }
            w.wait -= Time.deltaTime;
            if (w.wait > 0) return;
            if (!ExitClear(w)) return;
            int index = Random.Range(0, doors.Count - 1);
            w.destination = doors[index >= doors.IndexOf(w.branch) ? index + 1 : index];
            w.body.gameObject.SetActive(true);
            w.ResetWaiting();
            w.stalled = 0;
            w.reaction.Resume();
            w.body.Play(w.walk, 0, Random.value);
        }
        if ((combat || w.localPanic) && !w.fleeing)
        {
            w.fleeing = true;
            w.ResetWaiting();
            w.reaction.Escape(combat);
            // Compare actual walking distances, including the turn off the street.
            float best = float.PositiveInfinity;
            foreach (var door in doors)
            {
                float distance = door == w.branch ? door.approach.Length - w.depth :
                    w.depth + Mathf.Abs(w.along - door.along) + door.approach.Length;
                if (distance >= best) continue;
                best = distance;
                w.destination = door;
            }
            if (!w.reaction.IsRecoiling)
                w.body.CrossFadeInFixedTime(Run, .15f, 0);
        }

        if (w.fleeing && w.reaction.IsRecoiling)
        {
            w.ResetWaiting();
            return;
        }

        if (!w.fleeing && w.reaction.UpdateReaction(w.walk))
        {
            w.ResetWaiting();
            return;
        }

        // If a crowd fills the footway, back out towards another door on this route.
        if (w.branch != null || Mathf.Abs(w.along - w.lastProgress) > .35f)
        {
            w.stalled = 0;
            w.lastProgress = w.along;
        }
        else if ((w.stalled += Time.deltaTime) > 4f)
        {
            w.stalled = 0;
            var alternate = w.destination.along > w.along ? doors[0] : doors[^1];
            // A blocked escape should use the closest reachable door in the
            // other direction, rather than running the length of the street.
            if (w.fleeing)
                foreach (var door in doors)
                {
                    float delta = door.along - w.along;
                    if (delta * (w.destination.along - w.along) < 0 &&
                        Mathf.Abs(delta) < Mathf.Abs(alternate.along - w.along))
                        alternate = door;
                }
            if (alternate != w.destination && Mathf.Abs(alternate.along - w.along) > 1f)
            {
                w.destination = alternate;
                w.passing = null;
            }
        }

        // Take turns at a shared entrance instead of both sidestepping the turn.
        if (QueueAtDoor(w))
        {
            w.SetWaiting(true);
            return;
        }

        float step = (w.fleeing ? 5.4f : w.speed) * Time.deltaTime;
        var oldBranch = w.branch;
        float oldAlong = w.along, oldDepth = w.depth;
        Vector3 origin;
        Vector3 target;
        if (w.branch != null)
        {
            bool entering = w.branch == w.destination;
            var path = w.branch.approach;
            origin = path.Sample(w.depth);
            w.depth = Mathf.MoveTowards(w.depth, entering ? path.Length : 0, step);
            target = path.Sample(w.depth);
            if (w.depth == 0) w.branch = null;
        }
        else
        {
            float diff = w.destination.along - w.along;
            origin = pavement.Sample(w.along, passingOffset * Mathf.Clamp(diff, -1, 1));
            w.along = Mathf.MoveTowards(w.along, w.destination.along, step);
            target = pavement.Sample(w.along, passingOffset * Mathf.Clamp(diff, -1, 1));
            if (w.along == w.destination.along) w.branch = w.destination;
        }

        Transform actor = w.body.transform;
        bool atTurn = w.branch != oldBranch || (w.branch != null && w.depth == w.branch.approach.Length);
        Vector3 next = Steer(w, origin, target, step, atTurn);
        bool waiting = next == actor.position && target != actor.position;
        w.SetWaiting(waiting);
        // Don't advance a hidden route cursor while waiting or sidestepping.
        bool behind = Vector3.Dot(next - target, (target - origin).normalized) < -.12f;
        if (waiting || behind || (atTurn && next != target))
        {
            w.branch = oldBranch;
            w.along = oldAlong;
            w.depth = oldDepth;
        }
        // Stand on low paving when a detour takes us above the authored path.
        if (next != target && Physics.Raycast(next + Vector3.up * .32f, Vector3.down, out var ground,
            .32f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            next.y = ground.point.y;
        target = next;
        Vector3 facing = Vector3.ProjectOnPlane(target - actor.position, Vector3.up);
        if (facing.sqrMagnitude > .000001f)
            actor.rotation = Quaternion.RotateTowards(actor.rotation, Quaternion.LookRotation(facing), 540 * Time.deltaTime);
        actor.position = target;
        if (w.branch != null && w.depth == w.branch.approach.Length && w.branch == w.destination)
        {
            w.body.gameObject.SetActive(false);
            w.wait = Random.Range(3f, 7f);
        }
    }

    private bool QueueAtDoor(Walker w)
    {
        float distance = Mathf.Abs(w.along - w.destination.along);
        if (distance > 1.3f || (w.branch != null && w.branch != w.destination)) return false;
        foreach (var other in walkers)
        {
            if (other == w || other.destination != w.destination || !other.body.gameObject.activeSelf) continue;
            float ahead = Mathf.Abs(other.along - other.destination.along);
            if (other.branch == w.destination) ahead = -other.depth;
            else if (other.branch != null) continue;
            float gap = distance - (w.branch == null ? 0 : w.depth) - ahead;
            if (gap > 0 && gap < 1.25f) return true;
        }
        return false;
    }

    private bool ExitClear(Walker w)
    {
        var point = w.body.transform.position;
        if (PlayerNear(point, .8f)) return false;
        foreach (var other in walkers)
            if (other.body.gameObject.activeSelf && (other.branch == w.branch ||
                (other.destination == w.branch && Mathf.Abs(other.along - w.branch.along) < 2f)))
                return false;
        foreach (var person in pedestrians)
            if (person && person.gameObject.activeInHierarchy && (person.position - point).sqrMagnitude < 1f)
                return false;
        return true;
    }

    private bool PlayerNear(Vector3 point, float distance)
    {
        if (!player || !player.enabled || !player.gameObject.activeInHierarchy) return false;
        var delta = player.transform.position - point;
        return Mathf.Abs(delta.y) < 1.75f && delta.x * delta.x + delta.z * delta.z < distance * distance;
    }

    private Vector3 Steer(Walker w, Vector3 origin, Vector3 target, float step, bool atTurn)
    {
        var current = w.body.transform.position;
        var forward = Vector3.ProjectOnPlane(target - origin, Vector3.up).normalized;
        float playerSpace = player ? player.radius + player.skinWidth + .36f : PersonalSpace;
        var right = Vector3.Cross(Vector3.up, forward);
        Transform blocker = null;
        float nearest = float.PositiveInfinity;
        void Consider(Transform person, float radius)
        {
            var delta = person.position - current;
            if (Mathf.Abs(delta.y) > 1.75f || delta.sqrMagnitude > 12f) return;
            float distance = Vector3.Dot(delta, forward);
            if (distance < 0 || distance >= nearest || distance > (w.passing == person ? 3f : 2f) ||
                Mathf.Abs(Vector3.Dot(person.position - target, right)) >= radius) return;
            nearest = distance;
            blocker = person;
        }
        if (!atTurn && forward != Vector3.zero)
        {
            if (PlayerNear(target, 2f)) Consider(player.transform, playerSpace);
            if (!blocker)
                foreach (var person in pedestrians)
                    if (person && person != w.body.transform && person.gameObject.activeInHierarchy)
                        Consider(person, PersonalSpace);
        }
        if (blocker)
        {
            float clearance = player && blocker == player.transform ? playerSpace : PersonalSpace;
            var relative = blocker.position - target;
            float ahead = Vector3.Dot(relative, forward);
            float across = Vector3.Dot(relative, right);
            // Keep the chosen side until we pass. Head-on walkers each prefer their right.
            int side = w.passing == blocker ? w.passSide : Vector3.Dot(blocker.position - current, right) > .02f ? -1 : 1;
            for (int i = 0; i < 2; i++, side = -side)
            {
                var bypass = target + right * (across + side * (clearance + .1f));
                if (!Clear(w, bypass) || !Clear(w, bypass + forward * Mathf.Max(0, ahead))) continue;
                var next = Vector3.MoveTowards(current, bypass, step * 1.35f);
                if (Blocked(w, current, next, playerSpace))
                    next = Vector3.MoveTowards(current, bypass - forward * Vector3.Dot(bypass - current, forward), step);
                if (!Clear(w, next) || Blocked(w, current, next, playerSpace)) continue;
                w.passing = blocker;
                w.passSide = side;
                return next;
            }
        }
        w.passing = null;
        var direct = Vector3.MoveTowards(current, target, step * 1.35f);
        if (!Blocked(w, current, direct, playerSpace)) return direct;
        // Once shoulder to shoulder, keep walking parallel until merging is safe.
        var parallel = current + forward * Mathf.Clamp(Vector3.Dot(target - current, forward), 0, step);
        return Clear(w, parallel, allowSeparation: true) &&
               !Blocked(w, current, parallel, playerSpace) ? parallel : current;
    }

    private bool Blocked(Walker w, Vector3 current, Vector3 next, float playerSpace)
    {
        if (CloserThanSafe(current, next, playerSpace)) return true;
        // Sweep the whole step, including the return to the lane after a detour.
        var travel = next - current;
        travel.y = 0;
        foreach (var person in pedestrians)
        {
            if (!person || person == w.body.transform || !person.gameObject.activeInHierarchy) continue;
            var delta = person.position - current;
            if (Mathf.Abs(delta.y) >= 1.75f) continue;
            delta.y = 0;
            float projection = Vector3.Dot(delta, travel);
            if (projection <= 0) continue;
            var separation = delta - travel * Mathf.Clamp01(projection / travel.sqrMagnitude);
            if (separation.sqrMagnitude < PersonalSpace * PersonalSpace) return true;
        }
        return false;
    }

    private bool CloserThanSafe(Vector3 current, Vector3 next, float clearance)
    {
        if (!PlayerNear(next, clearance)) return false;
        var delta = player.transform.position - current;
        delta.y = 0;
        return Vector3.Dot(delta, next - current) > 0f;
    }

    private bool Clear(Walker w, Vector3 point, bool allowSeparation = false)
    {
        if (Vector3.Dot(point, inland) < roadEdge + .28f) return false;
        // Leave room to step over the 24 cm curb around the harbour loading apron.
        int count = Physics.OverlapCapsuleNonAlloc(point + Vector3.up * .58f, point + Vector3.up * 1.48f,
            .28f, nearby, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var obstacle = nearby[i];
            if (obstacle == player || obstacle.transform == w.body.transform ||
                obstacle.TryGetComponent<CitizenReaction>(out _)) continue;
            // The avoidance capsule can already touch a stationary NPC.
            // Permit a step away while still sweeping against every pedestrian.
            if (allowSeparation && obstacle.GetComponentInParent<CharacterCombat>())
            {
                var center = w.body.transform.position + Vector3.up;
                var away = center - obstacle.ClosestPoint(center);
                if (Vector3.Dot(away, point - w.body.transform.position) > 0) continue;
            }
            return false;
        }
        return count < nearby.Length;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Transform previous = null;
        foreach (Transform point in transform)
        {
            Gizmos.color = Color.cyan;
            if (previous) Gizmos.DrawLine(previous.position, point.position);
            previous = point;
            Transform last = point;
            Gizmos.color = Color.yellow;
            foreach (Transform step in point)
            {
                Gizmos.DrawLine(last.position, step.position);
                last = step;
            }
            if (last != point) Gizmos.DrawWireCube(last.position + Vector3.up, new Vector3(.55f, 2, .55f));
        }
    }
#endif
}
