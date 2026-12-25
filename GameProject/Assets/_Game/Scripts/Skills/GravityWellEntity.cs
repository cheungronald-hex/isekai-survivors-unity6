using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Core;

namespace IsekaiSurvivors.Skills
{
    /// <summary>
    /// Pooled Void singularity for Gravity Well: pulls enemies inward for 3s, then collapses for AoE Void damage.
    /// </summary>
    public sealed class GravityWellEntity : MonoBehaviour, IPoolable
    {
        [SerializeField] private float pullStrength = 8.5f;
        [SerializeField] private LayerMask enemyLayers;

        private readonly Collider[] _hitBuffer = new Collider[64];

        private float _durationRemaining;
        private float _radius;
        private float _collapseDamage;
        private GameObject _owner;

        public void Initialize(float duration, float radius, float collapseDamage, GameObject owner)
        {
            _durationRemaining = duration > 0f ? duration : 3f;
            _radius = radius;
            _collapseDamage = collapseDamage;
            _owner = owner;
            transform.localScale = Vector3.one * Mathf.Max(0.5f, radius * 0.5f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            PullEnemiesInward(dt);

            _durationRemaining -= dt;
            if (_durationRemaining <= 0f)
            {
                Collapse();
                ReleaseSelf();
            }
        }

        private void PullEnemiesInward(float dt)
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, _radius, _hitBuffer, enemyLayers);
            for (int i = 0; i < count; i++)
            {
                Collider col = _hitBuffer[i];
                if (col == null)
                {
                    continue;
                }

                Vector3 toCenter = transform.position - col.transform.position;
                toCenter.y = 0f;
                float dist = toCenter.magnitude;
                if (dist > 0.35f)
                {
                    col.transform.position += (toCenter / dist) * (pullStrength * dt);
                }
            }
        }

        private void Collapse()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, _radius, _hitBuffer, enemyLayers);
            for (int i = 0; i < count; i++)
            {
                Collider col = _hitBuffer[i];
                if (col != null && col.TryGetComponent<IDamageable>(out var damageable) && damageable.IsAlive)
                {
                    var info = new DamageInfo(
                        amount: _collapseDamage,
                        isCritical: false,
                        tags: SkillTag.Void | SkillTag.Area,
                        appliedStatus: StatusEffectType.None,
                        statusDuration: 0f,
                        statusChance: 0f,
                        source: _owner,
                        hitPoint: col.transform.position + Vector3.up,
                        hitDirection: (col.transform.position - transform.position).normalized,
                        triggerHitStop: true
                    );
                    damageable.TakeDamage(in info);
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
