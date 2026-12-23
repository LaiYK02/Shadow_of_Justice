using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class SpearProjectile : MonoBehaviour
{
    private const float EnemyThrowStunDuration = 2f;
    private const float ReturnThrowStunDuration = 3f;
    private const float ReturnDamageMultiplier = 1.5f;

    [SerializeField, Min(1f)] private float speed = 18f;
    [SerializeField, Min(1f)] private float damage = 15f;
    [SerializeField, Min(0.1f)] private float lifetime = 1.6f;

    private BoxCollider hitbox;
    private TrailRenderer trail;
    private CharacterCombat owner;
    private CharacterCombat target;
    private float outgoingDamage;
    private float flightSpeed;
    private float impactStun;
    private float lifeRemaining;
    private bool held;
    private bool returned;

    private void Awake()
    {
        hitbox = GetComponent<BoxCollider>();
        trail = GetComponentInChildren<TrailRenderer>(true);
    }

    internal void Launch(CharacterCombat attacker, CharacterCombat opponent, float outgoingDamage,
        bool canStun = true, float speedScale = 1f)
    {
        this.outgoingDamage = outgoingDamage;
        flightSpeed = speed * speedScale;
        impactStun = returned ? ReturnThrowStunDuration : canStun ? EnemyThrowStunDuration : 0f;
        owner = attacker;
        target = opponent;
        lifeRemaining = lifetime;
    }

    internal bool IsEnemySpearOf(CharacterCombat attacker) => owner == attacker && !held && !returned;

    internal void TryCatchBy(CharacterCombat player)
    {
        if (!returned && player == target && player.TryGetComponent(out PlayerSpearReturn catcher))
            catcher.TryCatch(this, owner);
    }

    internal void Hold(Transform hand, Vector3 localGrip, Quaternion localRotation)
    {
        held = true;
        hitbox.enabled = false;
        if (trail != null)
        {
            trail.emitting = false;
            trail.Clear();
        }
        transform.SetParent(hand, true);
        transform.SetLocalPositionAndRotation(localGrip, localRotation);
    }

    internal void ThrowBack(CharacterCombat player, Vector3 direction)
    {
        transform.SetParent(null, true);
        transform.rotation = Quaternion.LookRotation(direction);
        held = false;
        returned = true;
        hitbox.enabled = true;
        if (trail != null)
        {
            trail.Clear();
            trail.emitting = true;
        }
        Launch(player, null, damage);
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        if (held || deltaTime <= 0f)
            return;

        if (owner == null || owner.IsDefeated || lifeRemaining <= 0f || (!returned && (target == null || target.IsDead)))
        {
            Despawn();
            return;
        }

        float distance = flightSpeed * Mathf.Min(deltaTime, lifeRemaining);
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
            CharacterCombat victim = FindVictim(obstacle);
            float impactDamage = returned ? Mathf.Max(damage, owner.AttackHitbox.FlyingKickDamage * ReturnDamageMultiplier) : outgoingDamage;
            if (victim != null && victim.ReceiveHit(impactDamage, owner, impactStun, this))
            {
                CharacterAttackHitbox.PlayBloodHit(contact, -direction);
                GameSoundEffects.Instance?.PlayHit();
            }

            if (!held)
                Despawn();
            return;
        }

        transform.position += direction * distance;
        lifeRemaining -= deltaTime;
    }

    private CharacterCombat FindVictim(Collider obstacle)
    {
        if (!returned)
            return obstacle.transform.IsChildOf(target.transform) ? target : null;

        var enemy = obstacle.GetComponentInParent<EnemyCombatController>();
        return enemy != null && enemy.IsFightingAgainst(owner) ? enemy.Combat : null;
    }

    internal void Despawn()
    {
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}
