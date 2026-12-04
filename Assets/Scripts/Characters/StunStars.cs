using UnityEngine;

public sealed class StunStars : MonoBehaviour
{
    [SerializeField] private Transform[] stars;
    [SerializeField, Min(0.1f)] private float orbitRadius = 0.31f;
    [SerializeField, Min(0.1f)] private float turnsPerSecond = 1.3f;
    [SerializeField, Min(0f)] private float headOffset = 0.37f;

    private Transform head;
    private float startedAt;

    internal void Show(Animator animator)
    {
        head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
        if (!gameObject.activeSelf || startedAt == 0f)
            startedAt = Time.time;
        gameObject.SetActive(true);
        UpdateOrbit();
    }

    private void LateUpdate() => UpdateOrbit();

    private void UpdateOrbit()
    {
        transform.position = head != null ? head.position + Vector3.up * headOffset : transform.parent.position + Vector3.up * 2f;
        float elapsed = Time.time - startedAt;
        float turn = elapsed * (Mathf.PI * 2f * turnsPerSecond);
        for (int i = 0; i < stars.Length; i++)
        {
            float angle = turn + i * (Mathf.PI * 2f / stars.Length);
            var star = stars[i];
            star.position = transform.position + new Vector3(Mathf.Cos(angle) * orbitRadius,
                Mathf.Sin(angle * 2f) * 0.055f, Mathf.Sin(angle) * orbitRadius);
            star.rotation = Quaternion.Euler(18f * Mathf.Cos(angle), angle * Mathf.Rad2Deg + elapsed * 65f,
                22f * Mathf.Sin(angle));
        }
    }
}
