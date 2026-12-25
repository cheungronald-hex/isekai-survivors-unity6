using System;
using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Player;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.Enemies
{
    /// <summary>
    /// Pooled AI controller supporting all 4 MVP monster archetypes:
    /// Swarm (melee rush), Ranged (kite + shoot), Charger (linear telegraph + dash), Tank (radial slam telegraph).
    /// Respects StatusEffectController slow/freeze and spawns pooled XP crystals on death.
    /// </summary>
    [RequireComponent(typeof(HealthComponent))]
    public sealed class EnemyController : MonoBehaviour, IPoolable
    {
        [Header("Data & Prefab References")]
        [SerializeField] private EnemyArchetypeData archetype;
        [SerializeField] private EnemyProjectile rangedProjectilePrefab;
        [SerializeField] private GroundTelegraph radialTelegraphPrefab;
        [SerializeField] private GroundTelegraph linearTelegraphPrefab;
        [SerializeField] private XpCrystalPickup xpCrystalPrefab;
        [SerializeField] private LayerMask playerLayer;

        private readonly Collider[] _hitBuffer = new Collider[4];

        private HealthComponent _health;
        private StatusEffectController _status;
        private Transform _playerTransform;
        private PlayerExperience _playerExperience;

        private float _attackCooldownTimer;
        private bool _isTelegraphing;
        private bool _isCharging;
        private Vector3 _chargeDirection;
        private float _chargeRemainingDistance;
        private GroundTelegraph _activeTelegraph;

        public EnemyArchetypeData Archetype => archetype;

        public event Action<EnemyController> OnEnemyDefeated;

        private void Awake()
        {
            _health = GetComponent<HealthComponent>();
            _status = GetComponent<StatusEffectController>();
        }

        private void OnEnable()
        {
            _health.OnDied += HandleDied;
        }

        private void OnDisable()
        {
            _health.OnDied -= HandleDied;
            CancelActiveTelegraph();
        }

        public void Initialize(EnemyArchetypeData data, Transform playerTransform, PlayerExperience playerExperience, float elapsedMinutes)
        {
            if (data != null)
            {
                archetype = data;
            }

            _playerTransform = playerTransform;
            _playerExperience = playerExperience;
            _attackCooldownTimer = UnityEngine.Random.Range(0.2f, 0.8f);
            _isTelegraphing = false;
            _isCharging = false;

            if (archetype != null)
            {
                float scaledHp = archetype.maxHealth * (1f + archetype.healthScalingPerMinute * elapsedMinutes);
                _health.InitializeHealth(scaledHp);
            }
        }

        private void Update()
        {
            if (!_health.IsAlive || _playerTransform == null || archetype == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            float speedMult = _status != null ? _status.MoveSpeedMultiplier : 1f;

            // Frozen enemies pause movement and attack windups
            if (speedMult <= 0.001f)
            {
                return;
            }

            if (_attackCooldownTimer > 0f)
            {
                _attackCooldownTimer -= dt;
            }

            if (_isCharging)
            {
                UpdateCharge(dt);
                return;
            }

            if (_isTelegraphing)
            {
                return;
            }

            Vector3 toPlayer = _playerTransform.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            Vector3 dir = dist > 0.001f ? toPlayer / dist : transform.forward;

            RotateToward(dir, dt);

            switch (archetype.archetypeType)
            {
                case EnemyArchetypeType.Ranged:
                    UpdateRangedBehavior(dir, dist, speedMult, dt);
                    break;

                case EnemyArchetypeType.Charger:
                    UpdateChargerBehavior(dir, dist, speedMult, dt);
                    break;

                case EnemyArchetypeType.Tank:
                case EnemyArchetypeType.MiniBoss:
                    UpdateTankBehavior(dir, dist, speedMult, dt);
                    break;

                default: // Swarm
                    UpdateSwarmBehavior(dir, dist, speedMult, dt);
                    break;
            }
        }

        private void UpdateSwarmBehavior(Vector3 dir, float dist, float speedMult, float dt)
        {
            if (dist > archetype.attackRange * 0.85f)
            {
                transform.position += dir * (archetype.moveSpeed * speedMult * dt);
            }
            else if (_attackCooldownTimer <= 0f)
            {
                DealMeleeDamageToPlayer(archetype.contactDamage, archetype.attackRange);
                _attackCooldownTimer = archetype.attackCooldown;
            }
        }

        private void UpdateRangedBehavior(Vector3 dir, float dist, float speedMult, float dt)
        {
            float preferred = Mathf.Max(4f, archetype.preferredRange);
            if (dist > preferred)
            {
                transform.position += dir * (archetype.moveSpeed * speedMult * dt);
            }
            else if (dist < preferred * 0.55f)
            {
                transform.position -= dir * (archetype.moveSpeed * 0.7f * speedMult * dt);
            }

            if (dist <= archetype.attackRange && _attackCooldownTimer <= 0f)
            {
                FireProjectile(dir);
                _attackCooldownTimer = archetype.attackCooldown;
            }
        }

        private void UpdateChargerBehavior(Vector3 dir, float dist, float speedMult, float dt)
        {
            if (dist > archetype.attackRange)
            {
                transform.position += dir * (archetype.moveSpeed * speedMult * dt);
                return;
            }

            if (_attackCooldownTimer <= 0f)
            {
                _isTelegraphing = true;
                _chargeDirection = dir;
                _chargeRemainingDistance = archetype.chargeDistance;

                if (linearTelegraphPrefab != null && ObjectPoolManager.Instance != null)
                {
                    _activeTelegraph = ObjectPoolManager.Instance.Spawn(linearTelegraphPrefab, transform.position, Quaternion.identity);
                    _activeTelegraph.BeginLinear(
                        transform.position,
                        _chargeDirection,
                        archetype.specialRadiusOrWidth,
                        archetype.chargeDistance,
                        archetype.telegraphDuration,
                        BeginChargeDash
                    );
                }
                else
                {
                    BeginChargeDash();
                }
            }
        }

        private void BeginChargeDash()
        {
            _activeTelegraph = null;
            _isTelegraphing = false;
            if (!_health.IsAlive) return;
            _isCharging = true;
            _attackCooldownTimer = archetype.attackCooldown;
        }

        private void UpdateCharge(float dt)
        {
            float step = archetype.chargeSpeed * dt;
            transform.position += _chargeDirection * step;
            _chargeRemainingDistance -= step;

            DealMeleeDamageToPlayer(archetype.specialDamage, archetype.specialRadiusOrWidth * 0.6f);

            if (_chargeRemainingDistance <= 0f)
            {
                _isCharging = false;
            }
        }

        private void UpdateTankBehavior(Vector3 dir, float dist, float speedMult, float dt)
        {
            if (dist > archetype.attackRange)
            {
                transform.position += dir * (archetype.moveSpeed * speedMult * dt);
                return;
            }

            if (_attackCooldownTimer <= 0f)
            {
                _isTelegraphing = true;
                Vector3 slamCenter = transform.position;
                float slamRadius = archetype.specialRadiusOrWidth;

                if (radialTelegraphPrefab != null && ObjectPoolManager.Instance != null)
                {
                    _activeTelegraph = ObjectPoolManager.Instance.Spawn(radialTelegraphPrefab, slamCenter, Quaternion.identity);
                    _activeTelegraph.BeginRadial(
                        slamCenter,
                        slamRadius,
                        archetype.telegraphDuration,
                        () => ExecuteRadialSlam(slamCenter, slamRadius)
                    );
                }
                else
                {
                    ExecuteRadialSlam(slamCenter, slamRadius);
                }
            }
        }

        private void ExecuteRadialSlam(Vector3 center, float radius)
        {
            _activeTelegraph = null;
            _isTelegraphing = false;
            _attackCooldownTimer = archetype.attackCooldown;

            if (!_health.IsAlive) return;

            int count = Physics.OverlapSphereNonAlloc(center, radius, _hitBuffer, playerLayer);
            for (int i = 0; i < count; i++)
            {
                if (_hitBuffer[i] != null && _hitBuffer[i].TryGetComponent<IDamageable>(out var target) && target.IsAlive)
                {
                    var info = new DamageInfo(
                        amount: archetype.specialDamage,
                        isCritical: false,
                        tags: SkillTag.Physical | SkillTag.Area,
                        appliedStatus: StatusEffectType.None,
                        statusDuration: 0f,
                        statusChance: 0f,
                        source: gameObject,
                        hitPoint: target.Transform.position + Vector3.up,
                        hitDirection: (target.Transform.position - center).normalized
                    );
                    target.TakeDamage(in info);
                }
            }
        }

        private void FireProjectile(Vector3 dir)
        {
            if (rangedProjectilePrefab == null || ObjectPoolManager.Instance == null)
            {
                return;
            }

            EnemyProjectile proj = ObjectPoolManager.Instance.Spawn(
                rangedProjectilePrefab,
                transform.position + Vector3.up * 0.9f,
                Quaternion.LookRotation(dir, Vector3.up)
            );
            if (proj != null)
            {
                proj.Launch(dir, archetype.contactDamage, gameObject);
            }
        }

        private void DealMeleeDamageToPlayer(float damage, float radius)
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, radius, _hitBuffer, playerLayer);
            for (int i = 0; i < count; i++)
            {
                if (_hitBuffer[i] != null && _hitBuffer[i].TryGetComponent<IDamageable>(out var target) && target.IsAlive)
                {
                    var info = new DamageInfo(
                        amount: damage,
                        isCritical: false,
                        tags: SkillTag.Physical | SkillTag.Melee,
                        appliedStatus: StatusEffectType.None,
                        statusDuration: 0f,
                        statusChance: 0f,
                        source: gameObject,
                        hitPoint: target.Transform.position + Vector3.up,
                        hitDirection: (target.Transform.position - transform.position).normalized
                    );
                    target.TakeDamage(in info);
                }
            }
        }

        private void RotateToward(Vector3 dir, float dt)
        {
            if (dir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 480f * dt);
            }
        }

        private void HandleDied(DamageInfo killingBlow)
        {
            CancelActiveTelegraph();
            SpawnXpCrystal();
            OnEnemyDefeated?.Invoke(this);
        }

        private void SpawnXpCrystal()
        {
            if (xpCrystalPrefab == null || ObjectPoolManager.Instance == null || archetype == null)
            {
                return;
            }

            XpCrystalPickup crystal = ObjectPoolManager.Instance.Spawn(
                xpCrystalPrefab,
                transform.position + Vector3.up * 0.35f,
                Quaternion.identity
            );
            if (crystal != null)
            {
                crystal.Configure(archetype.xpDropValue, _playerTransform, _playerExperience);
            }
        }

        private void CancelActiveTelegraph()
        {
            if (_activeTelegraph != null)
            {
                _activeTelegraph.Cancel();
                _activeTelegraph = null;
            }
        }

        public void OnSpawnFromPool()
        {
            _isTelegraphing = false;
            _isCharging = false;
            _activeTelegraph = null;
        }

        public void OnReturnToPool()
        {
            CancelActiveTelegraph();
            _isTelegraphing = false;
            _isCharging = false;
            OnEnemyDefeated = null;
        }
    }
}
