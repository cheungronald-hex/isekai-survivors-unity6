using System.Collections.Generic;
using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Core;

namespace IsekaiSurvivors.Skills
{
    /// <summary>
    /// Pooled piercing Fire projectile for Ember Lance.
    /// Applies Burn, triggers Blight Totem Thermal Blast on contact, and supports Ignited crit splitting.
    /// </summary>
    public sealed class EmberBoltProjectile : MonoBehaviour, IPoolable
    {
        [SerializeField] private float speed = 22f;
        [SerializeField] private float hitRadius = 0.55f;
        [SerializeField] private float maxLifetime = 2.2f;
        [SerializeField] private int maxPierceCount = 3;
        [SerializeField] private LayerMask targetLayers;

        private readonly HashSet<int> _hitIds = new HashSet<int>();
        private readonly Collider[] _hitBuffer = new Collider[16];

        private Vector3 _direction;
        private float _damage;
        private float _critChance;
        private float _critMultiplier;
        private float _burnDuration;
        private float _lifetimeRemaining;
        private int _remainingPierce;
        private bool _canSplit;
        private GameObject _owner;

        public void Launch(
            Vector3 direction,
            float damage,
            float critChance,
            float critMultiplier,
            float burnDuration,
            GameObject owner,
            bool canSplit = true)
        {
            _direction = direction.normalized;
            _damage = damage;
            _critChance = critChance;
            _critMultiplier = critMultiplier;
            _burnDuration = burnDuration;
            _owner = owner;
            _canSplit = canSplit;
            _lifetimeRemaining = maxLifetime;
            _remainingPierce = maxPierceCount;
            _hitIds.Clear();

            if (_direction.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(_direction, Vector3.up);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            transform.position += _direction * (speed * dt);
            _lifetimeRemaining -= dt;

            if (_lifetimeRemaining <= 0f)
            {
                ReleaseSelf();
                return;
            }

            int count = Physics.OverlapSphereNonAlloc(transform.position, hitRadius, _hitBuffer, targetLayers);
            for (int i = 0; i < count; i++)
            {
                Collider col = _hitBuffer[i];
                if (col == null)
                {
                    continue;
                }

                int id = col.GetInstanceID();
                if (_hitIds.Contains(id))
                {
                    continue;
                }

                _hitIds.Add(id);

                // Synergy check: Fire projectile hitting a Blight Totem triggers Thermal Blast
                if (col.TryGetComponent<BlightTotemEntity>(out var totem))
                {
                    totem.DetonateThermalBlast(_owner);
                    ReleaseSelf();
                    return;
                }

                if (col.TryGetComponent<IDamageable>(out var damageable) && damageable.IsAlive)
                {
                    bool isCrit = Random.value <= _critChance;
                    float finalDamage = isCrit ? _damage * _critMultiplier : _damage;
                    SkillTag tags = _canSplit ? (SkillTag.Fire | SkillTag.Projectile) : SkillTag.Fire;

                    var info = new DamageInfo(
                        amount: finalDamage,
                        isCritical: isCrit,
                        tags: tags,
                        appliedStatus: StatusEffectType.Burn,
                        statusDuration: _burnDuration,
                        statusChance: 1f,
                        source: _owner,
                        hitPoint: transform.position,
                        hitDirection: _direction,
                        triggerHitStop: false
                    );

                    damageable.TakeDamage(in info);
                    _remainingPierce--;
                    if (_remainingPierce <= 0)
                    {
                        ReleaseSelf();
                        return;
                    }
                }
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

        public void OnSpawnFromPool()
        {
            _hitIds.Clear();
        }

        public void OnReturnToPool()
        {
            _hitIds.Clear();
            _owner = null;
        }
    }
}
