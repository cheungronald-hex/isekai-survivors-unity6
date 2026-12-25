using System;
using UnityEngine;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.Combat
{
    /// <summary>
    /// Tracks active elemental statuses (Burn/Ignited, Chill/Frozen, Shocked, Poisoned) on an entity,
    /// ticks DoT effects, and exposes queries for the Tag-Based Synergy Matrix.
    /// </summary>
    public sealed class StatusEffectController : MonoBehaviour
    {
        [Header("DoT Tuning")]
        [SerializeField] private float burnDps = 12f;
        [SerializeField] private float poisonDps = 10f;
        [SerializeField] private float dotTickInterval = 0.5f;

        [Header("Chill / Freeze Tuning")]
        [SerializeField] private int chillStacksToFreeze = 2;
        [SerializeField] private float chillMoveSpeedMultiplier = 0.65f;

        private float _burnTimer;
        private float _chillTimer;
        private float _shockTimer;
        private float _poisonTimer;
        private int _chillStacks;
        private float _dotAccumulator;

        private GameObject _burnSource;
        private GameObject _poisonSource;
        private HealthComponent _health;

        public bool IsIgnited => _burnTimer > 0f;
        public bool IsChilled => _chillTimer > 0f;
        public bool IsFrozen => _chillTimer > 0f && _chillStacks >= chillStacksToFreeze;
        public bool IsShocked => _shockTimer > 0f;
        public bool IsPoisoned => _poisonTimer > 0f;

        public float MoveSpeedMultiplier
        {
            get
            {
                if (IsFrozen) return 0f;
                if (IsChilled) return chillMoveSpeedMultiplier;
                return 1f;
            }
        }

        public event Action<StatusEffectType> OnStatusApplied;

        private void Awake()
        {
            _health = GetComponent<HealthComponent>();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool hasDot = false;

            if (_burnTimer > 0f)
            {
                _burnTimer = Mathf.Max(0f, _burnTimer - dt);
                hasDot = true;
            }

            if (_chillTimer > 0f)
            {
                _chillTimer = Mathf.Max(0f, _chillTimer - dt);
                if (_chillTimer <= 0f)
                {
                    _chillStacks = 0;
                }
            }

            if (_shockTimer > 0f)
            {
                _shockTimer = Mathf.Max(0f, _shockTimer - dt);
            }

            if (_poisonTimer > 0f)
            {
                _poisonTimer = Mathf.Max(0f, _poisonTimer - dt);
                hasDot = true;
            }

            if (hasDot && _health != null && _health.IsAlive)
            {
                _dotAccumulator += dt;
                if (_dotAccumulator >= dotTickInterval)
                {
                    _dotAccumulator -= dotTickInterval;
                    TickDamageOverTime(dotTickInterval);
                }
            }
            else
            {
                _dotAccumulator = 0f;
            }
        }

        public void ApplyStatus(StatusEffectType status, float duration, GameObject source)
        {
            if (status == StatusEffectType.None || duration <= 0f)
            {
                return;
            }

            switch (status)
            {
                case StatusEffectType.Burn:
                    _burnTimer = Mathf.Max(_burnTimer, duration);
                    _burnSource = source;
                    break;

                case StatusEffectType.Chill:
                    _chillTimer = Mathf.Max(_chillTimer, duration);
                    _chillStacks = Mathf.Min(chillStacksToFreeze, _chillStacks + 1);
                    break;

                case StatusEffectType.Shock:
                    _shockTimer = Mathf.Max(_shockTimer, duration);
                    break;

                case StatusEffectType.Poison:
                    _poisonTimer = Mathf.Max(_poisonTimer, duration);
                    _poisonSource = source;
                    break;
            }

            OnStatusApplied?.Invoke(status);
        }

        /// <summary>
        /// Computes incoming damage bonus from active status synergies
        /// (e.g. Lightning deals +35% bonus damage to Chilled or Shocked targets).
        /// </summary>
        public float GetIncomingDamageMultiplier(SkillTag incomingTags)
        {
            float mult = 1f;
            if ((incomingTags & SkillTag.Lightning) != 0 && (IsChilled || IsShocked))
            {
                mult *= 1.35f;
            }

            return mult;
        }

        public void ClearAllStatuses()
        {
            _burnTimer = 0f;
            _chillTimer = 0f;
            _shockTimer = 0f;
            _poisonTimer = 0f;
            _chillStacks = 0;
            _dotAccumulator = 0f;
        }

        private void TickDamageOverTime(float interval)
        {
            if (_burnTimer > 0f)
            {
                var burnInfo = new DamageInfo(
                    amount: burnDps * interval,
                    isCritical: false,
                    tags: SkillTag.Fire,
                    appliedStatus: StatusEffectType.None,
                    statusDuration: 0f,
                    statusChance: 0f,
                    source: _burnSource,
                    hitPoint: transform.position + Vector3.up,
                    hitDirection: Vector3.up
                );
                _health.TakeDamage(in burnInfo);
            }

            if (_poisonTimer > 0f && _health.IsAlive)
            {
                var poisonInfo = new DamageInfo(
                    amount: poisonDps * interval,
                    isCritical: false,
                    tags: SkillTag.Poison,
                    appliedStatus: StatusEffectType.None,
                    statusDuration: 0f,
                    statusChance: 0f,
                    source: _poisonSource,
                    hitPoint: transform.position + Vector3.up,
                    hitDirection: Vector3.up
                );
                _health.TakeDamage(in poisonInfo);
            }
        }
    }
}
