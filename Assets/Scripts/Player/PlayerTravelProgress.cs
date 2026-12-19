using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerTravelProgress : MonoBehaviour
{
    [SerializeField] private District district;
    [SerializeField] private PlayerHUDController hud;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private CharacterCombat combat;

    [System.Serializable]
    internal struct State
    {
        public int Coins;
        public int Reputation;
        public float MaxHealth;
        public float Health;
        public float MaxEnergy;
        public float Energy;
        public float EnergyRecovery;
        public bool EnergyExhausted;
        public float Attack;
        public float FlyingKick;
    }

    internal District District => district;
    internal bool InCombat
    {
        get
        {
            if (combat.IsDead || combat.IsAttacking || combat.IsDodging || combat.IsStunned || combat.IsHitReacting)
                return true;
            foreach (var enemy in FindObjectsByType<EnemyCombatController>(FindObjectsSortMode.None))
                if (enemy.IsFightingAgainst(combat))
                    return true;
            return false;
        }
    }

    private void Start()
    {
        if (!DistrictTravelSession.TryArrive(district, out State state))
            return;

        if (GameSave.Loading is { } save && save.district == district)
        {
            var controller = GetComponent<CharacterController>();
            bool enabledBefore = controller.enabled;
            controller.enabled = false;
            transform.SetPositionAndRotation(save.position, Quaternion.Euler(0, save.yaw, 0));
            controller.enabled = enabledBefore;
            GameSave.Loading = null;
        }
        hud.RestoreTravelBalances(state.Coins, state.Reputation);
        MerchantShop.RestoreBarWidths(hud);
        combat.RestoreTravelHealth(state.MaxHealth, state.Health);
        movement.RestoreTravelEnergy(state.MaxEnergy, state.Energy, state.EnergyRecovery, state.EnergyExhausted);
        CharacterAttackHitbox hitbox = combat.AttackHitbox;
        hitbox.IncreaseDamage(state.Attack - hitbox.AttackDamage, false);
        hitbox.IncreaseDamage(state.FlyingKick - hitbox.FlyingKickDamage, true);
    }

    internal State Capture()
    {
        return new State
        {
            Coins = hud.RegularCoins,
            Reputation = hud.Reputation,
            MaxHealth = combat.MaxHealth,
            Health = combat.Health,
            MaxEnergy = movement.MaxEnergy,
            Energy = movement.AvailableEnergy,
            EnergyExhausted = movement.EnergyLocked,
            EnergyRecovery = movement.EnergyRecoveryPerSecond,
            Attack = combat.AttackHitbox.AttackDamage,
            FlyingKick = combat.AttackHitbox.FlyingKickDamage
        };
    }
}
