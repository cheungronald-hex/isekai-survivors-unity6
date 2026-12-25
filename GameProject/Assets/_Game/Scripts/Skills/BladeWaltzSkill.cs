using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Player;

namespace IsekaiSurvivors.Skills
{
    /// <summary>
    /// Skill 6: Blade Waltz (Physical, Melee)
    /// Wide anime crescent slash while moving; refunds 20% Dash cooldown when hitting 5+ enemies.
    /// </summary>
    public sealed class BladeWaltzSkill : MonoBehaviour, ISkillExecutor
    {
        public const string Id = "skill_blade_waltz";

        [SerializeField] private LayerMask enemyLayers;
        [SerializeField] private float slashArcDegrees = 170f;
        [SerializeField] private int enemiesRequiredForDashRefund = 5;
        [SerializeField] private float dashRefundFraction = 0.20f;

        private readonly Collider[] _hitBuffer = new Collider[48];
        private PlayerController _playerController;

        public string SkillId => Id;

        private void Awake()
        {
            _playerController = GetComponent<PlayerController>();
            if (TryGetComponent<SkillCaster>(out var caster))
            {
                caster.RegisterExecutor(this);
            }
        }

        public void Execute(in SkillCastContext context)
        {
            float radius = context.Skill.areaRadius * context.AreaMultiplier;
            Vector3 origin = context.CastOrigin;
            Vector3 forward = context.AimDirection;

            if (context.Skill.effectPrefab != null && ObjectPoolManager.Instance != null)
            {
                GameObject vfx = ObjectPoolManager.Instance.Spawn(
                    context.Skill.effectPrefab,
                    origin + Vector3.up * 0.9f,
                    Quaternion.LookRotation(forward, Vector3.up)
                );
                if (vfx != null)
                {
                    vfx.transform.localScale = Vector3.one * (radius * 0.5f);
                }
            }

            float minDot = Mathf.Cos(slashArcDegrees * 0.5f * Mathf.Deg2Rad);
            int overlapCount = Physics.OverlapSphereNonAlloc(origin, radius, _hitBuffer, enemyLayers);
            float baseDmg = context.Skill.baseDamage * context.DamageMultiplier;
            int enemiesHit = 0;

            for (int i = 0; i < overlapCount; i++)
            {
                Collider col = _hitBuffer[i];
                if (col == null || !col.TryGetComponent<IDamageable>(out var damageable) || !damageable.IsAlive)
                {
                    continue;
                }

                Vector3 toEnemy = col.transform.position - origin;
                toEnemy.y = 0f;
                if (toEnemy.sqrMagnitude > 0.001f && Vector3.Dot(forward, toEnemy.normalized) < minDot)
                {
                    continue;
                }

                bool isCrit = Random.value <= context.Skill.critChance;
                float finalDmg = isCrit ? baseDmg * context.Skill.critMultiplier : baseDmg;

                var info = new DamageInfo(
                    amount: finalDmg,
                    isCritical: isCrit,
                    tags: SkillTag.Physical | SkillTag.Melee,
                    appliedStatus: StatusEffectType.None,
                    statusDuration: 0f,
                    statusChance: 0f,
                    source: context.Caster.gameObject,
                    hitPoint: col.transform.position + Vector3.up,
                    hitDirection: toEnemy.normalized,
                    triggerHitStop: context.Skill.triggersHitStop || isCrit
                );

                damageable.TakeDamage(in info);
                enemiesHit++;
            }

            // Synergy: hitting 5+ enemies refunds 20% Dash cooldown
            if (enemiesHit >= enemiesRequiredForDashRefund && _playerController != null)
            {
                _playerController.RefundDashCooldown(dashRefundFraction);
            }
        }
    }
}
