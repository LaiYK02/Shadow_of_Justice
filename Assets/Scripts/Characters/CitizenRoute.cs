using System.Collections.Generic;
using UnityEngine;

// Each route is one continuous footway. Ordered children are sidewalk points.
// A point's children lead from the pavement to the entrance, in walking order.
public sealed class CitizenRoute : MonoBehaviour
{
    [SerializeField] private Animator[] citizens;
    [SerializeField, Range(0, .35f)] private float passingOffset = .18f;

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
        public Entrance destination, branch;
        public float along, depth, wait, speed;
        public int walk;
        public bool fleeing;
    }

    private readonly Path pavement = new();
    private readonly List<Entrance> doors = new();
    private readonly List<Walker> walkers = new();
    private CombatArena[] arenas;

    private void Start()
    {
        arenas = FindObjectsByType<CombatArena>(FindObjectsInactive.Include, FindObjectsSortMode.None);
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
        for (int i = 0; i < citizens.Length; i++)
        {
            var w = new Walker
            {
                body = citizens[i], speed = Random.Range(1.28f, 1.62f),
                along = pavement.Length * (i + .5f) / citizens.Length,
                walk = Animator.StringToHash("Walking" + (1 + i % 4))
            };
            w.body.transform.position = pavement.Sample(w.along);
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

    private void Tick(Walker w, bool combat)
    {
        if (!w.body.gameObject.activeSelf)
        {
            if (combat) return;
            if (w.fleeing)
            {
                w.fleeing = false;
                w.wait = Random.Range(.35f, 2f);
            }
            w.wait -= Time.deltaTime;
            if (w.wait > 0) return;
            int next = Random.Range(0, doors.Count - 1);
            w.destination = doors[next >= doors.IndexOf(w.branch) ? next + 1 : next];
            w.body.gameObject.SetActive(true);
            w.body.Play(w.walk, 0, Random.value);
        }
        if (combat && !w.fleeing)
        {
            w.fleeing = true;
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
            w.body.CrossFadeInFixedTime("Running1", .15f);
        }

        float step = (w.fleeing ? 5.4f : w.speed) * Time.deltaTime;
        Vector3 target;
        if (w.branch != null)
        {
            bool entering = w.branch == w.destination;
            var path = w.branch.approach;
            w.depth = Mathf.MoveTowards(w.depth, entering ? path.Length : 0, step);
            target = path.Sample(w.depth);
            if (w.depth == 0) w.branch = null;
        }
        else
        {
            float diff = w.destination.along - w.along;
            w.along = Mathf.MoveTowards(w.along, w.destination.along, step);
            target = pavement.Sample(w.along, passingOffset * Mathf.Clamp(diff, -1, 1));
            if (w.along == w.destination.along) w.branch = w.destination;
        }

        Transform actor = w.body.transform;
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
