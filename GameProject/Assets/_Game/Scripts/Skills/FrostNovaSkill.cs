using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Core;

namespace IsekaiSurvivors.Skills
{
    /// <summary>
    /// Skill 2: Frost Nova (Ice, Aura)
    /// Expanding magic-circle ring around the player applying Chill/Freeze.
    /// Shattering frozen enemies triggers Arcane Spark via SynergyResolver.
    /// </summary>
    public sealed class FrostNovaSkill : MonoBehaviour, ISkillExecutor
    {
        public const string Id = "skill_frost_nova";

        [SerializeField] private LayerMask enemyLayers;

        private readonly Collider[] _hitBuffer = new Collider[64];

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
            float radius = context.Skill.areaRadius * context.AreaMultiplier;
            Vector3 center = context.CastOrigin;

            if (context.Skill.effectPrefab != null && ObjectPoolManager.Instance != null)
            {
                GameObject vfx = ObjectPoolManager.Instance.Spawn(
                    context.Skill.effectPrefab,
                    center + Vector3.up * 0.05f,
                    Quaternion.identity
                );
                if (vfx != null)
                {
                    vfx.transform.localScale = Vector3.one * radius;
                }
            }

            int hitCount = Physics.OverlapSphereNonAlloc(center, radius, _hitBuffer, enemyLayers);
            float baseDmg = context.Skill.baseDamage * context.DamageMultiplier;

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _hitBuffer[i];
                if (col == null || !col.TryGetComponent<IDamageable>(out var damageable) || !damageable.IsAlive)
                {
                    continue;
                }

                bool isCrit = Random.value <= context.Skill.critChance;
                float finalDmg = isCrit ? baseDmg * context.Skill.critMultiplier : baseDmg;

                var info = new DamageInfo(
                    amount: finalDmg,
                    isCritical: isCrit,
                    tags: context.Skill.tags,
                    appliedStatus: StatusEffectType.Chill,
                    statusDuration: context.Skill.statusDuration,
                    statusChance: context.Skill.statusChance,
                    source: context.Caster.gameObject,
                    hitPoint: col.transform.position + Vector3.up,
                    hitDirection: (col.transform.position - center).normalized,
                    triggerHitStop: context.Skill.triggersHitStop
                );

                damageable.TakeDamage(in info);
            }
        }
    }
}
