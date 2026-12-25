using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.Enemies
{
    /// <summary>
    /// Pooled enemy ranged projectile (e.g., Skeleton Mana-Archer crimson arrow).
    /// </summary>
    public sealed class EnemyProjectile : MonoBehaviour, IPoolable
    {
        [SerializeField] private float speed = 13f;
        [SerializeField] private float hitRadius = 0.45f;
        [SerializeField] private float maxLifetime = 3.5f;
        [SerializeField] private LayerMask playerLayer;

        private readonly Collider[] _hitBuffer = new Collider[4];

        private Vector3 _direction;
        private float _damage;
        private float _lifetimeRemaining;
        private GameObject _owner;

        public void Launch(Vector3 direction, float damage, GameObject owner)
        {
            _direction = new Vector3(direction.x, 0f, direction.z).normalized;
            _damage = damage;
            _owner = owner;
            _lifetimeRemaining = maxLifetime;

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

            int count = Physics.OverlapSphereNonAlloc(transform.position, hitRadius, _hitBuffer, playerLayer);
            for (int i = 0; i < count; i++)
            {
                Collider col = _hitBuffer[i];
                if (col != null && col.TryGetComponent<IDamageable>(out var damageable) && damageable.IsAlive)
                {
                    var info = new DamageInfo(
                        amount: _damage,
                        isCritical: false,
                        tags: SkillTag.Projectile,
                        appliedStatus: StatusEffectType.None,
                        statusDuration: 0f,
                        statusChance: 0f,
                        source: _owner,
                        hitPoint: transform.position,
                        hitDirection: _direction
                    );
                    damageable.TakeDamage(in info);
                    ReleaseSelf();
                    return;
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

        public void OnSpawnFromPool() { }
        public void OnReturnToPool() => _owner = null;
    }
}
