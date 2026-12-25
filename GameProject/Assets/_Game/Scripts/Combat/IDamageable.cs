using UnityEngine;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.Combat
{
    /// <summary>
    /// Immutable payload describing a single combat hit, including tags and status metadata
    /// required by the Isekai Synergy Matrix.
    /// </summary>
    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly bool IsCritical;
        public readonly SkillTag Tags;
        public readonly StatusEffectType AppliedStatus;
        public readonly float StatusDuration;
        public readonly float StatusChance;
        public readonly GameObject Source;
        public readonly Vector3 HitPoint;
        public readonly Vector3 HitDirection;
        public readonly bool TriggerHitStop;

        public DamageInfo(
            float amount,
            bool isCritical,
            SkillTag tags,
            StatusEffectType appliedStatus,
            float statusDuration,
            float statusChance,
            GameObject source,
            Vector3 hitPoint,
            Vector3 hitDirection,
            bool triggerHitStop = false)
        {
            Amount = amount;
            IsCritical = isCritical;
            Tags = tags;
            AppliedStatus = appliedStatus;
            StatusDuration = statusDuration;
            StatusChance = statusChance;
            Source = source;
            HitPoint = hitPoint;
            HitDirection = hitDirection;
            TriggerHitStop = triggerHitStop;
        }
    }

    public interface IDamageable
    {
        bool IsAlive { get; }
        Transform Transform { get; }
        float TakeDamage(in DamageInfo damageInfo);
    }
}
