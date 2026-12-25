using UnityEngine;
using IsekaiSurvivors.Core;

namespace IsekaiSurvivors.Skills
{
    /// <summary>
    /// Skill 5: Gravity Well (Void, Area)
    /// Spawns a Void singularity that pulls monsters inward for 3s before collapsing.
    /// </summary>
    public sealed class GravityWellSkill : MonoBehaviour, ISkillExecutor
    {
        public const string Id = "skill_gravity_well";

        [SerializeField] private GravityWellEntity wellPrefab;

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
            if (wellPrefab == null || ObjectPoolManager.Instance == null)
            {
                return;
            }

            Vector3 spawnPos = context.PrimaryTarget != null
                ? context.PrimaryTarget.position
                : context.CastOrigin + (context.AimDirection * Mathf.Min(6f, context.Skill.castRange));
            spawnPos.y = context.CastOrigin.y;

            GravityWellEntity well = ObjectPoolManager.Instance.Spawn(wellPrefab, spawnPos, Quaternion.identity);
            if (well != null)
            {
                float duration = context.Skill.duration > 0f ? context.Skill.duration : 3f;
                well.Initialize(
                    duration: duration,
                    radius: context.Skill.areaRadius * context.AreaMultiplier,
                    collapseDamage: context.Skill.baseDamage * context.DamageMultiplier,
                    owner: context.Caster.gameObject
                );
            }
        }
    }
}
