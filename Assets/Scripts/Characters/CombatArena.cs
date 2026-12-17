using UnityEngine;

// The child quads define both the visible perimeter and the collision planes.
// Leave their renderers and colliders disabled in the scene for navigation baking.
public sealed class CombatArena : MonoBehaviour
{
    [Tooltip("Mission 1 only. Shift along the street by the distance the suspect ran.")]
    [SerializeField] private bool followChase;
    [SerializeField] private float chaseStartX;
    [Tooltip("West roadblock and storefront boundary at the end of the chase.")]
    [SerializeField] private BoxCollider chaseRoadblock;
    [SerializeField] private BoxCollider chaseStorefront;
    [SerializeField, Min(0.1f)] private float solidDistance = 1.2f;
    [SerializeField, Min(0.2f)] private float transparentDistance = 6f;

    private static readonly int Density = Shader.PropertyToID("_Density");
    private static readonly int PlayerPosition = Shader.PropertyToID("_PlayerPosition");
    private Transform player;
    private Vector3 home;
    private BoxCollider[] walls;
    internal bool IsOpen => walls != null;
    private MeshRenderer[] fog;
    private MaterialPropertyBlock properties;

    internal void Open(Transform fighter, Vector3 enemyPosition)
    {
        if (!isActiveAndEnabled)
            return;

        if (IsOpen) return;
        home = transform.position;
        player = fighter;
        walls = GetComponentsInChildren<BoxCollider>();
        fog = new MeshRenderer[walls.Length];
        properties = new MaterialPropertyBlock();
        for (int i = 0; i < walls.Length; i++)
        {
            walls[i].enabled = true;
            fog[i] = walls[i].GetComponent<MeshRenderer>();
            fog[i].enabled = true;
        }
        if (followChase && walls.Length > 0)
        {
            // Use the edited walls' outside faces, including their thickness and offset.
            var footprint = walls[0].bounds;
            foreach (var wall in walls) footprint.Encapsulate(wall.bounds);
            float shift = enemyPosition.x - chaseStartX;
            if (chaseRoadblock)
                shift = Mathf.Max(shift, chaseRoadblock.bounds.max.x - footprint.min.x);
            float depth = 0f;
            // The last shop extends two metres east of the invisible street blocker.
            if (chaseStorefront && footprint.min.x + shift < chaseStorefront.bounds.max.x + 2.5f)
                depth = Mathf.Min(0f, chaseStorefront.bounds.min.z - footprint.max.z - .25f);
            transform.position = home + new Vector3(shift, 0f, depth);
            Physics.SyncTransforms();
        }
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (walls == null)
            return;
        if (!player)
        {
            Close();
            return;
        }
        var position = player.position + Vector3.up;
        properties.SetVector(PlayerPosition, position);
        for (int i = 0; i < walls.Length; i++)
        {
            float distance = Vector3.Distance(position, walls[i].ClosestPoint(position));
            float near = Mathf.InverseLerp(transparentDistance, solidDistance, distance);
            properties.SetFloat(Density, Mathf.SmoothStep(0.47f, 0.96f, near));
            fog[i].SetPropertyBlock(properties);
        }
    }

    internal void Close()
    {
        if (walls == null)
            return;
        for (int i = 0; i < walls.Length; i++)
        {
            if (walls[i]) walls[i].enabled = false;
            if (fog[i]) fog[i].enabled = false;
        }
        transform.position = home;
        player = null;
        walls = null;
        fog = null;
        properties = null;
    }

    private void OnDisable() => Close();

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (Application.isPlaying)
            return;
        bool selected = UnityEditor.Selection.Contains(gameObject) ||
            (UnityEditor.Selection.activeTransform && UnityEditor.Selection.activeTransform.IsChildOf(transform));
        var matrix = Gizmos.matrix;
        var color = Gizmos.color;
        foreach (var wall in GetComponentsInChildren<BoxCollider>())
        {
            Gizmos.matrix = wall.transform.localToWorldMatrix;
            Gizmos.color = new Color(0.32f, 0.88f, 1f, selected ? 1f : 0.32f);
            Gizmos.DrawWireCube(wall.center, wall.size);
            if (selected)
            {
                Gizmos.color = new Color(0.32f, 0.88f, 1f, 0.09f);
                Gizmos.DrawCube(wall.center, wall.size);
            }
        }
        Gizmos.matrix = matrix;
        Gizmos.color = color;
    }
#endif
}
