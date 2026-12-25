using UnityEngine;
using IsekaiSurvivors.Core;

namespace IsekaiSurvivors.Skills
{
    /// <summary>
    /// Skill 4: Blight Totem (Poison, Summon)
    /// Summons a stationary crystal turret that pulses Poison pools and detonates (Thermal Blast) if hit by Fire.
    /// </summary>
    public sealed class BlightTotemSkill : MonoBehaviour, ISkillExecutor
    {
        public const string Id = "skill_blight_totem";

        [SerializeField] private BlightTotemEntity totemPrefab;
        [SerializeField] private float spawnOffsetForward = 2.5f;

        public string SkillId => Id;

        private void Awake()
        {
            if (TryGetComponent<SkillCaster>(out var caster))
            {
                caster.RegisterExecutor(this);
            }
        }

        public void Execute(in SkillCastContext context)
        {
            if (totemPrefab == null || ObjectPoolManager.Instance == null)
            {
                return;
            }

            Vector3 spawnPos = context.CastOrigin + (context.AimDirection * spawnOffsetForward);
            spawnPos.y = context.CastOrigin.y;

            BlightTotemEntity totem = ObjectPoolManager.Instance.Spawn(totemPrefab, spawnPos, Quaternion.identity);
            if (totem != null)
            {
                float duration = context.Skill.duration > 0f ? context.Skill.duration : 8f;
                totem.Initialize(
                    duration: duration,
                    pulseDamage: context.Skill.baseDamage * context.DamageMultiplier,
                    pulseRadius: context.Skill.areaRadius * context.AreaMultiplier,
                    poisonDuration: context.Skill.statusDuration,
                    owner: context.Caster.gameObject
                );
            }
        }
    }
}
