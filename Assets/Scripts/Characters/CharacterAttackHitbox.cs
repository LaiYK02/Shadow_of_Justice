using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class CharacterAttackHitbox : MonoBehaviour
{
    private static GameObject bloodHitPrefab;

    [SerializeField, Min(0f)] private float damage = 10f;
    [Tooltip("Zero uses the base melee damage.")]
    [SerializeField, Min(0f)] private float flyingKickDamage;
    [SerializeField, Min(0.1f)] private float meleeWidth = 1.4f;
    [SerializeField, Min(0.1f)] private float meleeReach = 1.4f;
    [SerializeField] private LayerMask targetLayers = ~0;
    [SerializeField] private CharacterCombat owner;
    [SerializeField] private CharacterCombat opponent;
    [SerializeField] private SuspectEscapeTarget suspectTarget;

    private const float WitnessRadius = 12f;
    private const int ReputationPenalty = 5;
    private readonly HashSet<Component> targetsHit = new();
    private bool playerAttack;
    private PlayerHUDController hud;
    private BoxCollider attackCollider;
    private Vector3 originalSize;
    private Vector3 originalCenter;
    private CharacterCombat suspect;
    private float attackDamageBonus;
    private float flyingKickDamageBonus;

    internal float AttackDamage => damage + attackDamageBonus;
    internal float FlyingKickDamage => (flyingKickDamage > 0f ? flyingKickDamage : damage) + flyingKickDamageBonus;

    internal bool CanHitTarget(CharacterCombat target, Collider body) =>
        target != null && target != owner && (opponent == null || target == opponent) &&
        (targetLayers.value & (1 << body.gameObject.layer)) != 0;

    internal bool CanCatchSuspect(CharacterCombat target) =>
        target != null && target == suspect && suspectTarget.IsEscaping &&
        !suspectTarget.IsStopped && !target.IsDead;

    internal void IncreaseDamage(float amount, bool flyingKick)
    {
        if (flyingKick)
            flyingKickDamageBonus += amount;
        else
            attackDamageBonus += amount;
    }

    private void Awake()
    {
        if (owner == null)
            owner = GetComponentInParent<CharacterCombat>();
        if (suspectTarget != null)
            suspect = suspectTarget.GetComponentInParent<CharacterCombat>();
        playerAttack = owner && owner.TryGetComponent<PlayerMovement>(out _);
        if (playerAttack)
            hud = FindFirstObjectByType<PlayerHUDController>(FindObjectsInactive.Include);

        attackCollider = GetComponent<BoxCollider>();
        originalSize = attackCollider.size;
        originalCenter = attackCollider.center;
        attackCollider.isTrigger = true;
        attackCollider.enabled = false;
    }

    internal void ResetSwing()
    {
        targetsHit.Clear();
        if (attackCollider != null)
        {
            attackCollider.enabled = false;
            attackCollider.size = originalSize;
            attackCollider.center = originalCenter;
        }
    }

    private void OnDisable() => ResetSwing();

    private void LateUpdate()
    {
        if (Time.timeScale <= 0f)
            return;

        bool hitWindowOpen = owner != null && owner.IsAttackHitWindowOpen();
        if (hitWindowOpen && !attackCollider.enabled && !owner.IsFlyingKicking)
        {
            // The scene hitboxes have different Z scales. Measure reach in world metres.
            var worldScale = transform.lossyScale;
            float depth = meleeReach / Mathf.Abs(worldScale.z);
            attackCollider.size = new Vector3(meleeWidth / Mathf.Abs(worldScale.x), originalSize.y, depth);
            attackCollider.center = new Vector3(originalCenter.x, originalCenter.y, depth * 0.5f);
        }
        if (attackCollider.enabled != hitWindowOpen)
            attackCollider.enabled = hitWindowOpen;
        if (!hitWindowOpen)
            return;

        // CharacterControllers and scripted NPCs can move between physics steps.
        Physics.SyncTransforms();
        Vector3 scale = transform.lossyScale;
        scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        Vector3 center = transform.TransformPoint(attackCollider.center);
        Vector3 extents = Vector3.Scale(attackCollider.size * 0.5f, scale);
        Collider[] overlaps = Physics.OverlapBox(center, extents, transform.rotation,
            targetLayers, QueryTriggerInteraction.Ignore);

        foreach (Collider overlap in overlaps)
        {
            CharacterCombat target = overlap.GetComponentInParent<CharacterCombat>();
            if (playerAttack && target != owner && TryCivilianHit(overlap, target, center))
                continue;
            if (!CanHitTarget(target, overlap))
                continue;

            bool catchingSuspect = target == suspect && !suspectTarget.IsInCombat;
            if (catchingSuspect && !CanCatchSuspect(target))
                continue;

            if (!owner.IsFlyingKicking && !HasClearStrike(overlap))
                continue;

            if (!targetsHit.Add(target))
                continue;

            // The attack box centre can be inside the enemy. Keep the kick burst
            // on the near side of the torso where it remains visible during hit stop.
            Vector3 contact = owner.IsDropKicking
                ? overlap.ClosestPoint(owner.transform.position + Vector3.up * 1.15f)
                : overlap.ClosestPoint(center);
            bool hitLanded = true;
            if (catchingSuspect)
            {
                suspectTarget.StopEscaping();
                target.PlayHitReaction(owner);
                owner.ReportLandedHit(owner.IsFlyingKicking);
            }
            else
            {
                float power = owner.IsDropKicking ? FlyingKickDamage * 1.5f :
                    owner.IsFlyingKicking ? FlyingKickDamage : AttackDamage;
                hitLanded = target.ReceiveHit(power, owner);
            }

            if (hitLanded)
            {
                if (owner.IsDropKicking)
                    PerfectBlockBurst.PlayImpact(contact);
                PlayBloodHit(contact, target);
                GameSoundEffects.Instance?.PlayHit();
                owner.ConfirmAttackHit();
            }

            // A perfect block can interrupt this swing while processing the overlaps.
            if (!owner.IsAttacking)
                break;
        }
    }

    private bool TryCivilianHit(Collider body, CharacterCombat target, Vector3 center)
    {
        Component victim;
        Animator standing = null;
        if (target)
        {
            // Leave pursuit and live fights to the normal combat pipeline.
            if (target == suspect && suspectTarget.IsEscaping)
                return false;
            // The suspect's combat body is a child of the navigation/controller root.
            var enemy = target.GetComponentInParent<EnemyCombatController>();
            if (enemy && enemy.Combat == target &&
                (enemy.IsFighting || enemy.IsReturningHome))
                return false;
            if (target.IsDefeated || !target.ModelTransform) return true;
            victim = target;
            standing = target.ModelTransform.GetComponent<Animator>();
        }
        else if (body.TryGetComponent<CitizenReaction>(out var citizen))
            victim = citizen;
        else if (body.TryGetComponent<MerchantInteractable>(out var merchant))
        {
            victim = merchant;
            standing = merchant.GetComponentInChildren<Animator>();
        }
        else return false;

        if (targetsHit.Contains(victim) || !HasClearStrike(body)) return true;
        targetsHit.Add(victim);
        if (victim is CitizenReaction walker)
            walker.ReceiveStrike();
        else if (standing && standing.isActiveAndEnabled)
            StandingNpcReaction.Play(standing, owner.transform);
        foreach (var route in FindObjectsByType<CitizenRoute>(FindObjectsSortMode.None))
            route.AlertNearby(body.bounds.center, WitnessRadius);
        if (hud) hud.AddRewards(0, -ReputationPenalty);
        Vector3 contact = body.ClosestPoint(center);
        PlayBloodHit(contact, Vector3.ProjectOnPlane(owner.transform.position - body.bounds.center, Vector3.up));
        GameSoundEffects.Instance?.PlayHit();
        owner.ReportLandedHit(owner.IsFlyingKicking || owner.IsDropKicking);
        owner.ConfirmAttackHit();
        return true;
    }

    private bool HasClearStrike(Collider body)
    {
        Vector3 offset = body.bounds.center - transform.position;
        if (Vector3.Dot(transform.forward, offset) <= 0f)
            return false;

        return !Physics.Raycast(transform.position, offset.normalized, out var hit, offset.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.collider == body;
    }

    private void PlayBloodHit(Vector3 contact, CharacterCombat target)
    {
        Vector3 outward = Vector3.ProjectOnPlane(owner.transform.position - target.transform.position, Vector3.up);
        if (outward.sqrMagnitude < 0.0001f)
            outward = -owner.transform.forward;

        PlayBloodHit(contact, outward);
    }

    internal static void PlayBloodHit(Vector3 contact, Vector3 outward)
    {
        if (bloodHitPrefab == null)
            bloodHitPrefab = Resources.Load<GameObject>("Combat/Blood Hit");
        if (bloodHitPrefab == null)
            return;

        outward.Normalize();
        Quaternion rotation = Quaternion.LookRotation(outward + Vector3.up * 0.2f);
        Instantiate(bloodHitPrefab, contact + outward * 0.08f, rotation);
    }
}
