using System;
using System.Collections.Generic;
using UnityEngine;
using IsekaiSurvivors.Player;

namespace IsekaiSurvivors.Skills
{
    /// <summary>
    /// Runtime context passed when SkillCaster fires a skill.
    /// </summary>
    public readonly struct SkillCastContext
    {
        public readonly Transform Caster;
        public readonly Transform PrimaryTarget;
        public readonly Vector3 CastOrigin;
        public readonly Vector3 AimDirection;
        public readonly SkillData Skill;
        public readonly float DamageMultiplier;
        public readonly float AreaMultiplier;

        public SkillCastContext(
            Transform caster,
            Transform primaryTarget,
            Vector3 castOrigin,
            Vector3 aimDirection,
            SkillData skill,
            float damageMultiplier,
            float areaMultiplier)
        {
            Caster = caster;
            PrimaryTarget = primaryTarget;
            CastOrigin = castOrigin;
            AimDirection = aimDirection;
            Skill = skill;
            DamageMultiplier = damageMultiplier;
            AreaMultiplier = areaMultiplier;
        }
    }

    /// <summary>
    /// Modular strategy interface implemented by each concrete skill behavior
    /// (Ember Lance, Frost Nova, Arcane Spark, Blight Totem, Gravity Well, Blade Waltz).
    /// </summary>
    public interface ISkillExecutor
    {
        string SkillId { get; }
        void Execute(in SkillCastContext context);
    }

    /// <summary>
    /// Manages up to 6 equipped auto-cast skills (enforcing the 6-active-skill cap),
    /// twin-stick aim override, MultiCast, CastFrequency, StatusPotency, and Familiar Echo casts.
    /// </summary>
    public sealed class SkillCaster : MonoBehaviour
    {
        public const int MaxSkillSlots = 6;

        [Header("Configuration")]
        [SerializeField] private List<SkillData> startingSkills = new List<SkillData>(MaxSkillSlots);
        [SerializeField] private LayerMask enemyLayerMask;
        [SerializeField] private Transform castOriginOverride;
        [SerializeField] private PlayerController playerController;

        [Header("Runtime Stat Multipliers")]
        [SerializeField] private float cooldownMultiplier = 1f;
        [SerializeField] private float damageMultiplier = 1f;
        [SerializeField] private float areaMultiplier = 1f;
        [SerializeField] private float castFrequencyBonus = 0f;
        [SerializeField] private int extraMultiCastCount = 0;
        [SerializeField] private float statusPotencyMultiplier = 1f;
        [SerializeField] private float crossTagSynergyMultiplier = 1f;

        private readonly List<SkillSlotState> _slots = new List<SkillSlotState>(MaxSkillSlots);
        private readonly Dictionary<string, ISkillExecutor> _executors = new Dictionary<string, ISkillExecutor>(StringComparer.Ordinal);
        private readonly Collider[] _targetBuffer = new Collider[64];

        private float _tempCastSpeedBonus;
        private float _tempCastSpeedTimer;

        public IReadOnlyList<SkillSlotState> EquippedSlots => _slots;
        public bool IsFull => _slots.Count >= MaxSkillSlots;
        public float StatusPotencyMultiplier => statusPotencyMultiplier;
        public float CrossTagSynergyMultiplier => crossTagSynergyMultiplier;

        public event Action<SkillCastContext> OnSkillCast;
        public event Action<int, SkillData> OnSkillEquipped;

        public sealed class SkillSlotState
        {
            public SkillData Data;
            public float CooldownRemaining;
            public float EffectiveCooldown;

            public float NormalizedCooldown => EffectiveCooldown > 0f
                ? Mathf.Clamp01(CooldownRemaining / EffectiveCooldown)
                : 0f;
        }

        private void Awake()
        {
            if (playerController == null)
            {
                playerController = GetComponent<PlayerController>();
            }

            foreach (SkillData skill in startingSkills)
            {
                if (skill != null)
                {
                    EquipSkill(skill);
                }
            }
        }

        public void RegisterExecutor(ISkillExecutor executor)
        {
            if (executor != null && !string.IsNullOrEmpty(executor.SkillId))
            {
                _executors[executor.SkillId] = executor;
            }
        }

        public bool HasSkill(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return false;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Data != null && _slots[i].Data.skillId == skillId)
                {
                    return true;
                }
            }

            return false;
        }

        public bool EquipSkill(SkillData skill)
        {
            if (skill == null || IsFull || HasSkill(skill.skillId))
            {
                return false;
            }

            float effectiveCd = ComputeEffectiveCooldown(skill.baseCooldown);
            _slots.Add(new SkillSlotState
            {
                Data = skill,
                CooldownRemaining = 0.25f,
                EffectiveCooldown = effectiveCd
            });

            OnSkillEquipped?.Invoke(_slots.Count - 1, skill);
            return true;
        }

        public void ResetEquippedSkills()
        {
            _slots.Clear();
            foreach (SkillData skill in startingSkills)
            {
                if (skill != null)
                {
                    EquipSkill(skill);
                }
            }
        }

        public void SetStatMultipliers(float newDamageMult, float newCooldownMult, float newAreaMult)
        {
            damageMultiplier = Mathf.Max(0.1f, newDamageMult);
            cooldownMultiplier = Mathf.Clamp(newCooldownMult, 0.2f, 3f);
            areaMultiplier = Mathf.Max(0.25f, newAreaMult);
        }

        public void AddCastFrequencyBonus(float delta) => castFrequencyBonus = Mathf.Max(0f, castFrequencyBonus + delta);
        public void AddMultiCastCount(int delta) => extraMultiCastCount = Mathf.Clamp(extraMultiCastCount + delta, 0, 5);
        public void AddStatusPotencyMultiplier(float delta) => statusPotencyMultiplier = Mathf.Max(0.5f, statusPotencyMultiplier + delta);
        public void AddCrossTagSynergyMultiplier(float delta) => crossTagSynergyMultiplier = Mathf.Max(0.5f, crossTagSynergyMultiplier + delta);

        public void ApplyTemporaryCastFrenzy(float castSpeedBonus, float duration)
        {
            _tempCastSpeedBonus = Mathf.Max(_tempCastSpeedBonus, castSpeedBonus);
            _tempCastSpeedTimer = Mathf.Max(_tempCastSpeedTimer, duration);
        }

        /// <summary>
        /// Triggers an immediate echo cast (used by Kitsune Ember Stage III at 50% power).
        /// Does not raise OnSkillCast to avoid recursive echo loops.
        /// </summary>
        public void TriggerEchoCast(SkillData skill, float powerScale)
        {
            if (skill == null || !_executors.TryGetValue(skill.skillId, out ISkillExecutor executor))
            {
                return;
            }

            Vector3 origin = castOriginOverride != null ? castOriginOverride.position : transform.position;
            Transform target = FindNearestEnemy(origin, skill.castRange);
            Vector3 aimDir = ResolveAimDirection(origin, target);

            var echoContext = new SkillCastContext(
                caster: transform,
                primaryTarget: target,
                castOrigin: origin,
                aimDirection: aimDir,
                skill: skill,
                damageMultiplier: damageMultiplier * Mathf.Max(0.1f, powerScale),
                areaMultiplier: areaMultiplier
            );
            executor.Execute(in echoContext);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_tempCastSpeedTimer > 0f)
            {
                _tempCastSpeedTimer -= dt;
                if (_tempCastSpeedTimer <= 0f)
                {
                    _tempCastSpeedTimer = 0f;
                    _tempCastSpeedBonus = 0f;
                }
            }

            for (int i = 0; i < _slots.Count; i++)
            {
                SkillSlotState slot = _slots[i];
                if (slot.Data == null) continue;

                slot.CooldownRemaining -= dt;
                if (slot.CooldownRemaining <= 0f)
                {
                    TryCastSlot(slot);
                }
            }
        }

        private void TryCastSlot(SkillSlotState slot)
        {
            SkillData skill = slot.Data;
            Vector3 origin = castOriginOverride != null ? castOriginOverride.position : transform.position;

            bool requiresTarget = skill.HasTag(SkillTag.Projectile) || skill.HasTag(SkillTag.Chain);
            Transform target = FindNearestEnemy(origin, skill.castRange);

            if (requiresTarget && target == null && (playerController == null || !playerController.HasAimOverride))
            {
                slot.CooldownRemaining = 0.1f;
                return;
            }

            Vector3 aimDir = ResolveAimDirection(origin, target);
            int totalCasts = 1 + extraMultiCastCount;

            for (int c = 0; c < totalCasts; c++)
            {
                var context = new SkillCastContext(
                    caster: transform,
                    primaryTarget: target,
                    castOrigin: origin,
                    aimDirection: aimDir,
                    skill: skill,
                    damageMultiplier: damageMultiplier * crossTagSynergyMultiplier,
                    areaMultiplier: areaMultiplier
                );

                if (_executors.TryGetValue(skill.skillId, out ISkillExecutor executor))
                {
                    executor.Execute(in context);
                }

                if (c == 0)
                {
                    OnSkillCast?.Invoke(context);
                }
            }

            slot.EffectiveCooldown = ComputeEffectiveCooldown(skill.baseCooldown);
            slot.CooldownRemaining = slot.EffectiveCooldown;
        }

        private float ComputeEffectiveCooldown(float baseCd)
        {
            float freqFactor = 1f + castFrequencyBonus + _tempCastSpeedBonus;
            return Mathf.Max(0.15f, (baseCd * cooldownMultiplier) / Mathf.Max(0.25f, freqFactor));
        }

        private Vector3 ResolveAimDirection(Vector3 origin, Transform target)
        {
            // Twin-stick Right Stick / Steam Deck Trackpad aim override takes top priority
            if (playerController != null && playerController.HasAimOverride)
            {
                return playerController.AimDirection;
            }

            Vector3 aimDir = target != null ? (target.position - origin) : transform.forward;
            aimDir.y = 0f;
            return aimDir.sqrMagnitude > 0.001f ? aimDir.normalized : transform.forward;
        }

        private Transform FindNearestEnemy(Vector3 origin, float range)
        {
            int hitCount = Physics.OverlapSphereNonAlloc(origin, range, _targetBuffer, enemyLayerMask);
            Transform nearest = null;
            float bestSqrDist = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _targetBuffer[i];
                if (col == null || col.transform == transform || col.GetComponent<PlayerController>() != null)
                {
                    continue;
                }

                if (col.GetComponent<IsekaiSurvivors.Combat.IDamageable>() == null)
                {
                    continue;
                }

                float sqrDist = (col.transform.position - origin).sqrMagnitude;
                if (sqrDist < bestSqrDist)
                {
                    bestSqrDist = sqrDist;
                    nearest = col.transform;
                }
            }

            return nearest;
        }
    }
}
