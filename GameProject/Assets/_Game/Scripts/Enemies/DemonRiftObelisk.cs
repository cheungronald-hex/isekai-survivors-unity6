using System;
using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Player;

namespace IsekaiSurvivors.Enemies
{
    /// <summary>
    /// Destructible Demon Rift Obelisk placed in the Ancient Mana Courtyard.
    /// When shattered by the player, summons a Mini-Boss and notifies the WaveDirector.
    /// </summary>
    [RequireComponent(typeof(HealthComponent))]
    public sealed class DemonRiftObelisk : MonoBehaviour
    {
        [Header("Obelisk Configuration")]
        [SerializeField] private float obeliskHealth = 600f;
        [SerializeField] private EnemyArchetypeData miniBossArchetype;
        [SerializeField] private XpCrystalPickup rewardCrystalPrefab;
        [SerializeField] private int bonusXpDrop = 120;

        private HealthComponent _health;
        private Transform _playerTransform;
        private PlayerExperience _playerExperience;
        private float _elapsedMinutes;

        public event Action<DemonRiftObelisk, EnemyController> OnObeliskDestroyed;

        private void Awake()
        {
            _health = GetComponent<HealthComponent>();
        }

        private void OnEnable()
        {
            _health.OnDied += HandleDestroyed;
        }

        private void OnDisable()
        {
            _health.OnDied -= HandleDestroyed;
        }

        public void Initialize(Transform playerTransform, PlayerExperience playerExperience, float elapsedMinutes)
        {
            _playerTransform = playerTransform;
            _playerExperience = playerExperience;
            _elapsedMinutes = elapsedMinutes;
            _health.InitializeHealth(obeliskHealth * (1f + 0.15f * elapsedMinutes));
        }

        private void HandleDestroyed(DamageInfo killingBlow)
        {
            EnemyController summonedMiniBoss = null;

            if (miniBossArchetype != null && miniBossArchetype.prefab != null && ObjectPoolManager.Instance != null)
            {
                GameObject go = ObjectPoolManager.Instance.Spawn(
                    miniBossArchetype.prefab,
                    transform.position,
                    Quaternion.identity
                );
                if (go != null && go.TryGetComponent<EnemyController>(out summonedMiniBoss))
                {
                    summonedMiniBoss.Initialize(miniBossArchetype, _playerTransform, _playerExperience, _elapsedMinutes);
                }
            }

            if (rewardCrystalPrefab != null && ObjectPoolManager.Instance != null)
            {
                XpCrystalPickup crystal = ObjectPoolManager.Instance.Spawn(
                    rewardCrystalPrefab,
                    transform.position + Vector3.up * 0.5f,
                    Quaternion.identity
                );
                if (crystal != null)
                {
                    crystal.Configure(bonusXpDrop, _playerTransform, _playerExperience);
                }
            }

            OnObeliskDestroyed?.Invoke(this, summonedMiniBoss);
        }
    }
}
