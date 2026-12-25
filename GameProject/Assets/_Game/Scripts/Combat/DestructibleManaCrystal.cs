using UnityEngine;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Player;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.Combat
{
    /// <summary>
    /// Pooled destructible mana crystal spawned across the arena.
    /// Shattering it drops a Healing Orb, Soul Magnet, or Haste/Frenzy Shrine.
    /// </summary>
    [RequireComponent(typeof(HealthComponent))]
    public sealed class DestructibleManaCrystal : MonoBehaviour, IPoolable
    {
        [SerializeField] private float crystalHealth = 80f;
        [SerializeField] private ArenaPickupOrb orbPrefab;

        private HealthComponent _health;
        private Transform _playerTransform;
        private HealthComponent _playerHealth;
        private PlayerController _playerController;
        private SkillCaster _skillCaster;

        private void Awake()
        {
            _health = GetComponent<HealthComponent>();
        }

        private void OnEnable()
        {
            _health.OnDied += HandleShattered;
        }

        private void OnDisable()
        {
            _health.OnDied -= HandleShattered;
        }

        public void Initialize(
            Transform playerTransform,
            HealthComponent playerHealth,
            PlayerController playerController,
            SkillCaster skillCaster)
        {
            _playerTransform = playerTransform;
            _playerHealth = playerHealth;
            _playerController = playerController;
            _skillCaster = skillCaster;
            _health.InitializeHealth(crystalHealth);
        }

        private void HandleShattered(DamageInfo killingBlow)
        {
            if (orbPrefab == null || ObjectPoolManager.Instance == null)
            {
                return;
            }

            ArenaOrbType rolledType = (ArenaOrbType)Random.Range(0, 3);
            ArenaPickupOrb orb = ObjectPoolManager.Instance.Spawn(
                orbPrefab,
                transform.position + Vector3.up * 0.45f,
                Quaternion.identity
            );
            if (orb != null)
            {
                orb.Configure(rolledType, _playerTransform, _playerHealth, _playerController, _skillCaster);
            }
        }

        public void OnSpawnFromPool() => _health.InitializeHealth(crystalHealth);
        public void OnReturnToPool() => _playerTransform = null;
    }
}
