using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public sealed class FirstAidKit : MonoBehaviour
{
    [SerializeField] private GameObject body;
    [SerializeField] private PlayerRecoveryOverlay recoveryOverlay;
    [SerializeField, Min(0f)] private float degreesPerSecond = 90f;
    [SerializeField, Min(0.01f)] private float respawnDelay = 60f;

    private float availableAt;

    private void Update()
    {
        body.transform.Rotate(Vector3.up, degreesPerSecond * Time.deltaTime, Space.World);
        if (!body.activeSelf && Time.time >= availableAt)
            body.SetActive(true);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!body.activeSelf || other is not CharacterController ||
            !other.TryGetComponent<PlayerMovement>(out _) ||
            !other.TryGetComponent<CharacterCombat>(out var player) || player.IsDefeated)
            return;

        player.HealToFull();
        availableAt = Time.time + respawnDelay;
        body.SetActive(false);
        recoveryOverlay.PlayHealingEffect();
        GameSoundEffects.Instance?.PlayHealing();
    }
}
