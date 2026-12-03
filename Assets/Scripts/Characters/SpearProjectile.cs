using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class SpearProjectile : MonoBehaviour
{
    private const float StunDuration = 2f;

    [SerializeField, Min(1f)] private float speed = 18f;
    [SerializeField, Min(1f)] private float damage = 15f;
    [SerializeField, Min(0.1f)] private float lifetime = 1.6f;

    private BoxCollider hitbox;
    private CharacterCombat owner;
    private CharacterCombat target;
    private float lifeRemaining;

    internal void Launch(CharacterCombat attacker, CharacterCombat opponent)
    {
        hitbox = GetComponent<BoxCollider>();
        owner = attacker;
        target = opponent;
        lifeRemaining = lifetime;
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
            return;

        if (owner == null || owner.IsDefeated || target == null || target.IsDead || lifeRemaining <= 0f)
        {
            Despawn();
            return;
        }

        float distance = speed * Mathf.Min(deltaTime, lifeRemaining);
        Vector3 direction = transform.forward;
        Vector3 center = transform.TransformPoint(hitbox.center);
        Vector3 halfExtents = Vector3.Scale(hitbox.size, transform.lossyScale) * 0.5f;
        Physics.SyncTransforms();

        // Sweep the full spear box so fast throws still stop at the first solid surface.
        Collider obstacle = null;
        Vector3 contact = default;
        float nearestDistance = float.PositiveInfinity;
        foreach (RaycastHit hit in Physics.BoxCastAll(center, halfExtents, direction, transform.rotation,
                     distance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(owner.transform) || hit.distance >= nearestDistance)
                continue;

            obstacle = hit.collider;
            nearestDistance = hit.distance;
            contact = hit.distance > 0f ? hit.point : obstacle.ClosestPoint(center);
        }

        if (obstacle != null)
        {
            if (obstacle.transform.IsChildOf(target.transform) && target.ReceiveHit(damage, owner, StunDuration))
            {
                CharacterAttackHitbox.PlayBloodHit(contact, -direction);
                GameSoundEffects.Instance?.PlayHit();
            }

            Despawn();
            return;
        }

        transform.position += direction * distance;
        lifeRemaining -= deltaTime;
    }

    internal void Despawn()
    {
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}
