using System.Collections.Generic;
using UnityEngine;
using IsekaiSurvivors.Combat;

namespace IsekaiSurvivors.Skills
{
    /// <summary>
    /// Skill 3: Arcane Spark (Lightning, Chain)
    /// Zaps primary target and chains to 3 nearby enemies.
    /// Deals bonus damage to Chilled/Shocked targets and procs on Frozen enemy shatter.
    /// </summary>
    public sealed class ArcaneSparkSkill : MonoBehaviour, ISkillExecutor
    {
        public const string Id = "skill_arcane_spark";

        [SerializeField] private LayerMask enemyLayers;
        [SerializeField] private float chainJumpRadius = 7.5f;
        [SerializeField] private int defaultChainCount = 3;

        private readonly Collider[] _searchBuffer = new Collider[48];
        private readonly HashSet<int> _visitedIds = new HashSet<int>();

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
                SynergyResolver.Instance.OnShatterArcaneSparkRequested += HandleShatterProc;
            }
        }

        private void OnDisable()
        {
            if (SynergyResolver.Instance != null)
            {
                SynergyResolver.Instance.OnShatterArcaneSparkRequested -= HandleShatterProc;
            }
        }

        public void Execute(in SkillCastContext context)
        {
            if (context.PrimaryTarget == null)
            {
                return;
            }

            int totalTargets = 1 + Mathf.Max(1, context.Skill.projectileOrHitCount > 1 ? context.Skill.projectileOrHitCount : defaultChainCount);
            float baseDmg = context.Skill.baseDamage * context.DamageMultiplier;

            ExecuteChain(
                startPoint: context.PrimaryTarget.position,
                initialTarget: context.PrimaryTarget,
                maxHits: totalTargets,
                damage: baseDmg,
                critChance: context.Skill.critChance,
                critMultiplier: context.Skill.critMultiplier,
                shockDuration: context.Skill.statusDuration,
                source: context.Caster.gameObject
            );
        }

        private void HandleShatterProc(Vector3 shatterPosition, Transform caster, float procDamage)
        {
            ExecuteChain(
                startPoint: shatterPosition,
                initialTarget: null,
                maxHits: defaultChainCount,
                damage: procDamage,
                critChance: 0.15f,
                critMultiplier: 1.75f,
                shockDuration: 2.5f,
                source: caster != null ? caster.gameObject : gameObject
            );
        }

        private void ExecuteChain(
            Vector3 startPoint,
            Transform initialTarget,
            int maxHits,
            float damage,
            float critChance,
            float critMultiplier,
            float shockDuration,
            GameObject source)
        {
            _visitedIds.Clear();
            Vector3 currentPoint = startPoint;
            Transform nextTarget = initialTarget;

            for (int jump = 0; jump < maxHits; jump++)
            {
                if (nextTarget == null)
                {
                    nextTarget = FindNextChainTarget(currentPoint);
                }

                if (nextTarget == null)
                {
                    break;
                }

                _visitedIds.Add(nextTarget.GetInstanceID());

                if (nextTarget.TryGetComponent<IDamageable>(out var damageable) && damageable.IsAlive)
                {
                    bool isCrit = Random.value <= critChance;
                    float finalDmg = isCrit ? damage * critMultiplier : damage;

                    var info = new DamageInfo(
                        amount: finalDmg,
                        isCritical: isCrit,
                        tags: SkillTag.Lightning | SkillTag.Chain,
                        appliedStatus: StatusEffectType.Shock,
                        statusDuration: shockDuration,
                        statusChance: 1f,
                        source: source,
                        hitPoint: nextTarget.position + Vector3.up,
                        hitDirection: (nextTarget.position - currentPoint).normalized
                    );

                    damageable.TakeDamage(in info);
                }

                currentPoint = nextTarget.position;
                nextTarget = null;
            }
        }

        private Transform FindNextChainTarget(Vector3 origin)
        {
            int count = Physics.OverlapSphereNonAlloc(origin, chainJumpRadius, _searchBuffer, enemyLayers);
            Transform best = null;
            float bestSqrDist = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Collider col = _searchBuffer[i];
                if (col == null || _visitedIds.Contains(col.transform.GetInstanceID()))
                {
                    continue;
                }

                if (!col.TryGetComponent<IDamageable>(out var dmg) || !dmg.IsAlive)
                {
                    continue;
                }

                float sqrDist = (col.transform.position - origin).sqrMagnitude;
                if (sqrDist < bestSqrDist)
                {
                    bestSqrDist = sqrDist;
                    best = col.transform;
                }
            }

            return best;
        }
    }
}
