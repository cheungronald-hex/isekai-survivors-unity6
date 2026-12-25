using System;
using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.Enemies
{
    /// <summary>
    /// Multi-phase Stage Boss: Demon Lord General.
    /// Phase 1 (100%-50% HP): Crimson Cleave (linear telegraph) & Abyssal Slam (radial telegraph).
    /// Phase 2 (<50% HP): Enraged cadence + Cross Slash (dual linear) & Demon Rift Barrage (3 radial zones).
    /// </summary>
    [RequireComponent(typeof(HealthComponent))]
    public sealed class DemonLordBossController : MonoBehaviour
    {
        [Header("Boss Tuning")]
        [SerializeField] private EnemyArchetypeData bossArchetype;
        [SerializeField] private float phaseTwoHealthThreshold = 0.5f;
        [SerializeField] private float moveSpeed = 3.8f;
        [SerializeField] private float phaseOneAttackInterval = 2.6f;
        [SerializeField] private float phaseTwoAttackInterval = 1.75f;

        [Header("Attack Dimensions")]
        [SerializeField] private float cleaveWidth = 3.2f;
        [SerializeField] private float cleaveLength = 14f;
        [SerializeField] private float slamRadius = 4.2f;
        [SerializeField] private float barrageRadius = 3.0f;
        [SerializeField] private float baseTelegraphDuration = 1.05f;

        [Header("Telegraph Prefabs & Layers")]
        [SerializeField] private GroundTelegraph radialTelegraphPrefab;
        [SerializeField] private GroundTelegraph linearTelegraphPrefab;
        [SerializeField] private LayerMask playerLayer;

        private readonly Collider[] _hitBuffer = new Collider[8];

        private HealthComponent _health;
        private Transform _playerTransform;
        private int _currentPhase = 1;
        private float _attackTimer = 1.5f;
        private int _patternIndex;
        private bool _isExecutingPattern;

        public int CurrentPhase => _currentPhase;
        public float HealthNormalized => _health != null ? _health.HealthNormalized : 0f;

        public event Action<int> OnPhaseChanged;
        public event Action<float, float> OnBossHealthChanged;
        public event Action OnBossDefeated;

        private void Awake()
        {
            _health = GetComponent<HealthComponent>();
        }

        private void OnEnable()
        {
            _health.OnHealthChanged += HandleHealthChanged;
            _health.OnDied += HandleBossDied;
        }

        private void OnDisable()
        {
            _health.OnHealthChanged -= HandleHealthChanged;
            _health.OnDied -= HandleBossDied;
        }

        public void Initialize(Transform playerTransform, float elapsedMinutes)
        {
            _playerTransform = playerTransform;
            _currentPhase = 1;
            _patternIndex = 0;
            _isExecutingPattern = false;
            _attackTimer = 1.5f;

            float hp = bossArchetype != null
                ? bossArchetype.maxHealth * (1f + bossArchetype.healthScalingPerMinute * elapsedMinutes)
                : 3500f;
            _health.InitializeHealth(hp);
        }

        private void Update()
        {
            if (!_health.IsAlive || _playerTransform == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            Vector3 toPlayer = _playerTransform.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            Vector3 dir = dist > 0.001f ? toPlayer / dist : transform.forward;

            if (!_isExecutingPattern)
            {
                if (dist > 3.5f)
                {
                    float speed = _currentPhase >= 2 ? moveSpeed * 1.25f : moveSpeed;
                    transform.position += dir * (speed * dt);
                }

                Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 360f * dt);

                _attackTimer -= dt;
                if (_attackTimer <= 0f)
                {
                    ExecuteNextPattern(dir);
                }
            }
        }

        private void ExecuteNextPattern(Vector3 dirToPlayer)
        {
            _isExecutingPattern = true;
            float telegraphTime = _currentPhase >= 2 ? baseTelegraphDuration * 0.78f : baseTelegraphDuration;
            float dmg = bossArchetype != null ? bossArchetype.specialDamage : 35f;

            if (_currentPhase == 1)
            {
                if (_patternIndex % 2 == 0)
                {
                    CastLinearCleave(transform.position, dirToPlayer, telegraphTime, dmg);
                }
                else
                {
                    CastRadialSlam(_playerTransform.position, slamRadius, telegraphTime, dmg);
                }
            }
            else
            {
                int step = _patternIndex % 3;
                if (step == 0)
                {
                    // Cross Slash: dual perpendicular linear crimson lanes
                    CastLinearCleave(transform.position, dirToPlayer, telegraphTime, dmg * 1.15f);
                    Vector3 perp = Vector3.Cross(Vector3.up, dirToPlayer).normalized;
                    CastLinearCleave(transform.position - perp * (cleaveLength * 0.5f), perp, telegraphTime, dmg * 1.15f, finishPattern: false);
                }
                else if (step == 1)
                {
                    // Demon Rift Barrage: 3 crimson radial meteors around the player
                    Vector3 center = _playerTransform.position;
                    CastRadialSlam(center, barrageRadius, telegraphTime, dmg, finishPattern: true);
                    for (int i = 0; i < 2; i++)
                    {
                        float angle = (i == 0 ? 120f : 240f) * Mathf.Deg2Rad;
                        Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (barrageRadius * 1.45f);
                        CastRadialSlam(center + offset, barrageRadius, telegraphTime, dmg, finishPattern: false);
                    }
                }
                else
                {
                    CastRadialSlam(transform.position, slamRadius * 1.35f, telegraphTime, dmg * 1.25f);
                }
            }

            _patternIndex++;
        }

        private void CastRadialSlam(Vector3 center, float radius, float telegraphTime, float damage, bool finishPattern = true)
        {
            if (radialTelegraphPrefab != null && ObjectPoolManager.Instance != null)
            {
                GroundTelegraph tg = ObjectPoolManager.Instance.Spawn(radialTelegraphPrefab, center, Quaternion.identity);
                tg.BeginRadial(center, radius, telegraphTime, () =>
                {
                    ResolveRadialDamage(center, radius, damage);
                    if (finishPattern) FinishPattern();
                });
            }
            else
            {
                ResolveRadialDamage(center, radius, damage);
                if (finishPattern) FinishPattern();
            }
        }

        private void CastLinearCleave(Vector3 origin, Vector3 direction, float telegraphTime, float damage, bool finishPattern = true)
        {
            Vector3 flatDir = new Vector3(direction.x, 0f, direction.z).normalized;
            if (linearTelegraphPrefab != null && ObjectPoolManager.Instance != null)
            {
                GroundTelegraph tg = ObjectPoolManager.Instance.Spawn(linearTelegraphPrefab, origin, Quaternion.identity);
                tg.BeginLinear(origin, flatDir, cleaveWidth, cleaveLength, telegraphTime, () =>
                {
                    ResolveLinearDamage(origin, flatDir, cleaveWidth, cleaveLength, damage);
                    if (finishPattern) FinishPattern();
                });
            }
            else
            {
                ResolveLinearDamage(origin, flatDir, cleaveWidth, cleaveLength, damage);
                if (finishPattern) FinishPattern();
            }
        }

        private void ResolveRadialDamage(Vector3 center, float radius, float damage)
        {
            if (!_health.IsAlive) return;

            int count = Physics.OverlapSphereNonAlloc(center, radius, _hitBuffer, playerLayer);
            for (int i = 0; i < count; i++)
            {
                ApplyBossHit(_hitBuffer[i], damage, center);
            }
        }

        private void ResolveLinearDamage(Vector3 origin, Vector3 direction, float width, float length, float damage)
        {
            if (!_health.IsAlive) return;

            Vector3 boxCenter = origin + direction * (length * 0.5f) + Vector3.up;
            Vector3 halfExtents = new Vector3(width * 0.5f, 1.5f, length * 0.5f);
            Quaternion rot = Quaternion.LookRotation(direction, Vector3.up);

            int count = Physics.OverlapBoxNonAlloc(boxCenter, halfExtents, _hitBuffer, rot, playerLayer);
            for (int i = 0; i < count; i++)
            {
                ApplyBossHit(_hitBuffer[i], damage, origin);
            }
        }

        private void ApplyBossHit(Collider col, float damage, Vector3 attackOrigin)
        {
            if (col == null || !col.TryGetComponent<IDamageable>(out var target) || !target.IsAlive)
            {
                return;
            }

            var info = new DamageInfo(
                amount: damage,
                isCritical: false,
                tags: SkillTag.Void | SkillTag.Area,
                appliedStatus: StatusEffectType.None,
                statusDuration: 0f,
                statusChance: 0f,
                source: gameObject,
                hitPoint: target.Transform.position + Vector3.up,
                hitDirection: (target.Transform.position - attackOrigin).normalized,
                triggerHitStop: true
            );
            target.TakeDamage(in info);
        }

        private void FinishPattern()
        {
            _isExecutingPattern = false;
            _attackTimer = _currentPhase >= 2 ? phaseTwoAttackInterval : phaseOneAttackInterval;
        }

        private void HandleHealthChanged(float current, float max)
        {
            OnBossHealthChanged?.Invoke(current, max);

            if (_currentPhase == 1 && max > 0f && (current / max) <= phaseTwoHealthThreshold)
            {
                _currentPhase = 2;
                OnPhaseChanged?.Invoke(_currentPhase);
            }
        }

        private void HandleBossDied(DamageInfo killingBlow)
        {
            OnBossDefeated?.Invoke();
        }
    }
}
