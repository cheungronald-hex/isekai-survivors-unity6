using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Player;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.Combat
{
    public enum ArenaOrbType
    {
        HealingOrb,
        SoulMagnet,
        HasteFrenzyShrine
    }

    /// <summary>
    /// Pooled arena orb dropped by Destructible Mana Crystals:
    /// - HealingOrb: restores 30% max HP
    /// - SoulMagnet: magnetizes every active XP crystal on the battlefield
    /// - HasteFrenzyShrine: +40% move speed & +35% cast speed for 8s
    /// </summary>
    public sealed class ArenaPickupOrb : MonoBehaviour, IPoolable
    {
        [SerializeField] private ArenaOrbType orbType = ArenaOrbType.HealingOrb;
        [SerializeField] private float collectRadius = 2.0f;
        [SerializeField] private float healPercent = 0.30f;
        [SerializeField] private float frenzyDuration = 8.0f;

        private Transform _playerTransform;
        private HealthComponent _playerHealth;
        private PlayerController _playerController;
        private SkillCaster _skillCaster;

        public void Configure(
            ArenaOrbType type,
            Transform playerTransform,
            HealthComponent health,
            PlayerController controller,
            SkillCaster caster)
        {
            orbType = type;
            _playerTransform = playerTransform;
            _playerHealth = health;
            _playerController = controller;
            _skillCaster = caster;
        }

        private void Update()
        {
            if (_playerTransform == null) return;

            Vector3 diff = _playerTransform.position - transform.position;
            diff.y = 0f;
            if (diff.sqrMagnitude <= collectRadius * collectRadius)
            {
                ApplyOrbEffect();
                ReleaseSelf();
            }
        }

        private void ApplyOrbEffect()
        {
            switch (orbType)
            {
                case ArenaOrbType.HealingOrb:
                    if (_playerHealth != null)
                    {
                        _playerHealth.Heal(_playerHealth.MaxHealth * healPercent);
                    }
                    break;

                case ArenaOrbType.SoulMagnet:
                    XpCrystalPickup[] crystals = FindObjectsByType<XpCrystalPickup>(FindObjectsSortMode.None);
                    for (int i = 0; i < crystals.Length; i++)
                    {
                        crystals[i].ForceMagnetize();
                    }
                    break;

                case ArenaOrbType.HasteFrenzyShrine:
                    if (_playerController != null) _playerController.ApplyTemporaryHaste(1.40f, frenzyDuration);
                    if (_skillCaster != null) _skillCaster.ApplyTemporaryCastFrenzy(0.35f, frenzyDuration);
                    break;
            }
        }

        private void ReleaseSelf()
        {
            if (ObjectPoolManager.Instance != null)
            {
                ObjectPoolManager.Instance.Release(gameObject);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        public void OnSpawnFromPool() { }
        public void OnReturnToPool() => _playerTransform = null;
    }
}
