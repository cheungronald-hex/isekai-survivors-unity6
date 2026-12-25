using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Core;

namespace IsekaiSurvivors.Skills
{
    /// <summary>
    /// Pooled stationary crystal summon for Blight Totem.
    /// Periodically pulses Poison AoE pools around itself and detonates in a Thermal Blast
    /// when struck by any Fire skill.
    /// </summary>
    public sealed class BlightTotemEntity : MonoBehaviour, IPoolable
    {
        [SerializeField] private float pulseInterval = 1.1f;
        [SerializeField] private LayerMask enemyLayers;

        private readonly Collider[] _hitBuffer = new Collider[48];

        private float _lifetimeRemaining;
        private float _pulseTimer;
        private float _pulseDamage;
        private float _pulseRadius;
        private float _poisonDuration;
        private GameObject _owner;
        private bool _detonated;

        public void Initialize(float duration, float pulseDamage, float pulseRadius, float poisonDuration, GameObject owner)
        {
            _lifetimeRemaining = duration;
            _pulseTimer = 0.25f;
            _pulseDamage = pulseDamage;
            _pulseRadius = pulseRadius;
            _poisonDuration = poisonDuration;
            _owner = owner;
            _detonated = false;
        }

        private void Update()
        {
            if (_detonated)
            {
                return;
            }

            float dt = Time.deltaTime;
            _lifetimeRemaining -= dt;
            if (_lifetimeRemaining <= 0f)
            {
                ReleaseSelf();
                return;
            }

            _pulseTimer -= dt;
            if (_pulseTimer <= 0f)
            {
                _pulseTimer = pulseInterval;
                PulseAcidPool();
            }
        }

        private void PulseAcidPool()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, _pulseRadius, _hitBuffer, enemyLayers);
            for (int i = 0; i < count; i++)
            {
                Collider col = _hitBuffer[i];
                if (col != null && col.TryGetComponent<IDamageable>(out var damageable) && damageable.IsAlive)
                {
                    var info = new DamageInfo(
                        amount: _pulseDamage,
                        isCritical: false,
                        tags: SkillTag.Poison | SkillTag.Summon | SkillTag.Area,
                        appliedStatus: StatusEffectType.Poison,
                        statusDuration: _poisonDuration,
                        statusChance: 1f,
                        source: _owner,
                        hitPoint: col.transform.position + Vector3.up * 0.5f,
                        hitDirection: (col.transform.position - transform.position).normalized
                    );
                    damageable.TakeDamage(in info);
                }
            }
        }

        /// <summary>
        /// Synergy: Detonates the Blight Totem into a massive Fire+Poison Thermal Blast.
        /// </summary>
        public void DetonateThermalBlast(GameObject fireSource)
        {
            if (_detonated)
            {
                return;
            }

            _detonated = true;

            float radius = SynergyResolver.Instance != null ? SynergyResolver.Instance.ThermalBlastRadius : _pulseRadius * 1.6f;
            float blastDamage = SynergyResolver.Instance != null ? SynergyResolver.Instance.ThermalBlastDamage : _pulseDamage * 3.5f;

            int count = Physics.OverlapSphereNonAlloc(transform.position, radius, _hitBuffer, enemyLayers);
            for (int i = 0; i < count; i++)
            {
                Collider col = _hitBuffer[i];
                if (col != null && col.TryGetComponent<IDamageable>(out var damageable) && damageable.IsAlive)
                {
                    var info = new DamageInfo(
                        amount: blastDamage,
                        isCritical: true,
                        tags: SkillTag.Fire | SkillTag.Poison | SkillTag.Area,
                        appliedStatus: StatusEffectType.Burn,
                        statusDuration: 3.5f,
                        statusChance: 1f,
                        source: fireSource != null ? fireSource : _owner,
                        hitPoint: col.transform.position + Vector3.up,
                        hitDirection: (col.transform.position - transform.position).normalized,
                        triggerHitStop: true
                    );
                    damageable.TakeDamage(in info);
                }
            }

            if (SynergyResolver.Instance != null)
            {
                SynergyResolver.Instance.NotifyThermalBlast(transform.position);
            }

            ReleaseSelf();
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

        public void OnSpawnFromPool() => _detonated = false;

        public void OnReturnToPool()
        {
            _owner = null;
            _detonated = false;
        }
    }
}
