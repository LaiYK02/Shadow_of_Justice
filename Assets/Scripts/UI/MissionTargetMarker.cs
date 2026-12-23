using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(Image))]
public sealed class MissionTargetMarker : MonoBehaviour
{
    [SerializeField] private Camera worldCamera;
    [SerializeField] private Transform targetAnchor;
    [SerializeField, Min(0f)] private float floatHeight = 0.12f;
    [SerializeField, Min(0.1f)] private float floatPeriod = 1.6f;

    private Image image;
    private RectTransform parentRect;
    private bool requested;
    private PlayerInteractionManager interaction;
    private PlayerInteractable evidence;

    private void Start() => interaction = FindFirstObjectByType<PlayerInteractionManager>(FindObjectsInactive.Include);

    internal MissionTargetMarker ForEvidence(PlayerInteractable clue)
    {
        var arrow = Instantiate(this, transform.parent, false);
        arrow.name = clue.name + " Evidence Marker";
        arrow.targetAnchor = clue.transform;
        arrow.evidence = clue;
        return arrow;
    }

    private void Awake()
    {
        image = GetComponent<Image>();
        parentRect = (RectTransform)transform.parent;
        image.enabled = false;
    }

    public void SetRequested(bool visible)
    {
        requested = visible;
        if (!visible && image != null)
            image.enabled = false;
    }

    private void LateUpdate()
    {
        if (!requested || !interaction || !interaction.ShowingHints || !worldCamera ||
            !targetAnchor || !targetAnchor.gameObject.activeInHierarchy || (evidence && !evidence.CanInteract))
        {
            image.enabled = false;
            return;
        }

        float phase = Time.time * (2f * Mathf.PI / floatPeriod);
        float offset = floatHeight * (0.5f - 0.5f * Mathf.Cos(phase));
        Vector3 position = targetAnchor.position;
        if (evidence && evidence.TargetCollider)
        {
            Bounds bounds = evidence.TargetCollider.bounds;
            position = bounds.center;
            position.y = bounds.max.y + .45f;
        }
        Vector3 screenPoint = worldCamera.WorldToScreenPoint(position + Vector3.up * offset);

        // Project into the HUD overlay so opaque world geometry cannot cover the marker.
        if (screenPoint.z <= worldCamera.nearClipPlane || !worldCamera.pixelRect.Contains(screenPoint) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screenPoint, null, out Vector2 point))
        {
            image.enabled = false;
            return;
        }

        image.rectTransform.localPosition = point;
        image.enabled = true;
    }
}
