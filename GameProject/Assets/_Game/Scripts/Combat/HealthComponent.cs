using System;
using UnityEngine;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Player;

namespace IsekaiSurvivors.Combat
{
    /// <summary>
    /// Shared health component for Player, Monsters, Demon Rift Obelisks, and Stage Boss.
    /// Respects PlayerController.IsInvulnerable during Dash i-frames and integrates with StatusEffectController.
    /// </summary>
    public sealed class HealthComponent : MonoBehaviour, IDamageable, IPoolable
    {
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private bool destroyOrPoolOnDeath = true;

        private float _currentHealth;
        private StatusEffectController _statusController;
        private PlayerController _playerController;

        public float MaxHealth => maxHealth;
        public float CurrentHealth => _currentHealth;
        public float HealthNormalized => maxHealth > 0f ? Mathf.Clamp01(_currentHealth / maxHealth) : 0f;
        public bool IsAlive => _currentHealth > 0f;
        public Transform Transform => transform;

        public event Action<float, float> OnHealthChanged;
        public event Action<DamageInfo> OnDied;
        public event Func<DamageInfo, bool> OnBeforeDamageIntercept;

        private void Awake()
        {
            _statusController = GetComponent<StatusEffectController>();
            _playerController = GetComponent<PlayerController>();
            _currentHealth = maxHealth;
        }

        public void InitializeHealth(float newMaxHealth)
        {
            maxHealth = Mathf.Max(1f, newMaxHealth);
            _currentHealth = maxHealth;
            OnHealthChanged?.Invoke(_currentHealth, maxHealth);
        }

        public void Heal(float amount)
        {
            if (!IsAlive || amount <= 0f)
            {
                return;
            }

            _currentHealth = Mathf.Min(maxHealth, _currentHealth + amount);
            OnHealthChanged?.Invoke(_currentHealth, maxHealth);
        }

        public float TakeDamage(in DamageInfo damageInfo)
        {
            if (!IsAlive)
            {
                return 0f;
            }

            // Prevent self-damage and friendly fire (player skills never hurt players)
            if (damageInfo.Source != null)
            {
                if (damageInfo.Source == gameObject)
                {
                    return 0f;
                }

                bool sourceIsPlayer = damageInfo.Source.GetComponent<PlayerController>() != null;
                bool targetIsPlayer = _playerController != null;
                if (sourceIsPlayer == targetIsPlayer)
                {
                    return 0f;
                }
            }

            // Honor Dash invulnerability frames on the player
            if (_playerController != null && _playerController.IsInvulnerable)
            {
                return 0f;
            }

            // Honor Spirit Familiar shields (e.g. Slime Aqua Stage III)
            if (OnBeforeDamageIntercept != null && OnBeforeDamageIntercept.Invoke(damageInfo))
            {
                return 0f;
            }

            float finalDamage = Mathf.Max(0f, damageInfo.Amount);
            if (_statusController != null)
            {
                finalDamage *= _statusController.GetIncomingDamageMultiplier(damageInfo.Tags);
            }

            _currentHealth = Mathf.Max(0f, _currentHealth - finalDamage);
            OnHealthChanged?.Invoke(_currentHealth, maxHealth);

            if (damageInfo.AppliedStatus != Skills.StatusEffectType.None && _statusController != null)
            {
                if (damageInfo.StatusChance >= 1f || UnityEngine.Random.value <= damageInfo.StatusChance)
                {
                    _statusController.ApplyStatus(damageInfo.AppliedStatus, damageInfo.StatusDuration, damageInfo.Source);
                }
            }

            if (damageInfo.TriggerHitStop && HitStopController.Instance != null)
            {
                HitStopController.Instance.TriggerHitStop();
            }

            CombatEvents.RaiseDamageDealt(this, in damageInfo, finalDamage);

            if (_currentHealth <= 0f)
            {
                OnDied?.Invoke(damageInfo);
                CombatEvents.RaiseEntityKilled(this, in damageInfo);

                if (destroyOrPoolOnDeath)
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
            }

            return finalDamage;
        }

        public void OnSpawnFromPool()
        {
            _currentHealth = maxHealth;
            if (_statusController != null)
            {
                _statusController.ClearAllStatuses();
            }

            OnHealthChanged?.Invoke(_currentHealth, maxHealth);
        }

        public void OnReturnToPool()
        {
            if (_statusController != null)
            {
                _statusController.ClearAllStatuses();
            }
        }
    }
}
