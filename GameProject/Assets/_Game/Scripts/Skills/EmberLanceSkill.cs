using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Core;

namespace IsekaiSurvivors.Skills
{
    /// <summary>
    /// Skill 1: Ember Lance (Fire, Projectile)
    /// Fires piercing mana bolts that apply Burn. Crits on Ignited enemies split into 2 bolts.
    /// </summary>
    public sealed class EmberLanceSkill : MonoBehaviour, ISkillExecutor
    {
        public const string Id = "skill_ember_lance";

        [SerializeField] private EmberBoltProjectile boltPrefab;
        [SerializeField] private float spreadAngleDeg = 12f;
        [SerializeField] private float splitAngleDeg = 22f;

        public string SkillId => Id;

        private void Awake()
        {
            if (TryGetComponent<SkillCaster>(out var caster))
            {
                caster.RegisterExecutor(this);
            }
        }

        private void OnEnable()
        {
            if (SynergyResolver.Instance != null)
            {
                SynergyResolver.Instance.OnIgnitedCritSplitRequested += HandleIgnitedCritSplit;
            }
        }

        private void OnDisable()
        {
            if (SynergyResolver.Instance != null)
            {
                SynergyResolver.Instance.OnIgnitedCritSplitRequested -= HandleIgnitedCritSplit;
            }
        }

        public void Execute(in SkillCastContext context)
        {
            if (boltPrefab == null || ObjectPoolManager.Instance == null)
            {
                return;
            }

            int count = Mathf.Max(1, context.Skill.projectileOrHitCount);
            float halfSpread = (count - 1) * 0.5f * spreadAngleDeg;

            for (int i = 0; i < count; i++)
            {
                float yaw = -halfSpread + (i * spreadAngleDeg);
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * context.AimDirection;
                SpawnBolt(
                    origin: context.CastOrigin + Vector3.up * 0.9f,
                    direction: dir,
                    damage: context.Skill.baseDamage * context.DamageMultiplier,
                    critChance: context.Skill.critChance,
                    critMultiplier: context.Skill.critMultiplier,
                    burnDuration: context.Skill.statusDuration,
                    owner: context.Caster.gameObject,
                    canSplit: true
                );
            }
        }

        private void HandleIgnitedCritSplit(Vector3 hitPoint, Vector3 baseDir, float splitDamage, GameObject owner)
        {
            if (boltPrefab == null || ObjectPoolManager.Instance == null)
            {
                return;
            }

            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 splitDir = Quaternion.Euler(0f, sign * splitAngleDeg, 0f) * baseDir;
                SpawnBolt(
                    origin: hitPoint,
                    direction: splitDir,
                    damage: splitDamage,
                    critChance: 0.1f,
                    critMultiplier: 1.5f,
                    burnDuration: 2.5f,
                    owner: owner,
                    canSplit: false // Prevent infinite recursive splitting
                );
            }
        }

        private void SpawnBolt(
            Vector3 origin,
            Vector3 direction,
            float damage,
            float critChance,
            float critMultiplier,
            float burnDuration,
            GameObject owner,
            bool canSplit)
        {
            EmberBoltProjectile bolt = ObjectPoolManager.Instance.Spawn(
                boltPrefab,
                origin,
                Quaternion.LookRotation(direction, Vector3.up)
            );
            if (bolt != null)
            {
                bolt.Launch(direction, damage, critChance, critMultiplier, burnDuration, owner, canSplit);
            }
        }
    }
}
