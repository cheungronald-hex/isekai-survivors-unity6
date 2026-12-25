using System;
using UnityEngine;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.Combat
{
    /// <summary>
    /// Listens to CombatEvents and resolves cross-skill Isekai Tag Synergies:
    /// 1. Shattering a Frozen enemy triggers an Arcane Spark chain proc.
    /// 2. Critting an Ignited enemy with a Fire+Projectile skill splits Ember Lance bolts.
    /// 3. Hitting a Blight Totem with any Fire skill triggers Thermal Blast detonation.
    /// </summary>
    public sealed class SynergyResolver : MonoBehaviour
    {
        public static SynergyResolver Instance { get; private set; }

        [Header("Synergy Tuning")]
        [SerializeField] private float shatterSparkDamage = 35f;
        [SerializeField] private float thermalBlastRadius = 5.5f;
        [SerializeField] private float thermalBlastDamage = 90f;

        public event Action<Vector3, Transform, float> OnShatterArcaneSparkRequested;
        public event Action<Vector3, Vector3, float, GameObject> OnIgnitedCritSplitRequested;
        public event Action<Vector3, float, float> OnThermalBlastTriggered;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void OnEnable()
        {
            CombatEvents.OnDamageDealt += HandleDamageDealt;
            CombatEvents.OnEntityKilled += HandleEntityKilled;
        }

        private void OnDisable()
        {
            CombatEvents.OnDamageDealt -= HandleDamageDealt;
            CombatEvents.OnEntityKilled -= HandleEntityKilled;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void HandleDamageDealt(IDamageable target, DamageInfo info, float appliedDamage)
        {
            if (target == null || target.Transform == null)
            {
                return;
            }

            // Synergy: Fire + Projectile crit on an already-Ignited enemy splits into 2 bolts
            bool isFireProjectile = (info.Tags & (SkillTag.Fire | SkillTag.Projectile)) == (SkillTag.Fire | SkillTag.Projectile);
            if (isFireProjectile && info.IsCritical)
            {
                if (target.Transform.TryGetComponent<StatusEffectController>(out var status) && status.IsIgnited)
                {
                    OnIgnitedCritSplitRequested?.Invoke(
                        info.HitPoint,
                        info.HitDirection,
                        appliedDamage * 0.65f,
                        info.Source
                    );
                }
            }
        }

        private void HandleEntityKilled(IDamageable target, DamageInfo killingBlow)
        {
            if (target == null || target.Transform == null)
            {
                return;
            }

            // Synergy: Shattering a Frozen enemy triggers Arcane Spark chain
            if (target.Transform.TryGetComponent<StatusEffectController>(out var status) && status.IsFrozen)
            {
                Transform caster = killingBlow.Source != null ? killingBlow.Source.transform : null;
                OnShatterArcaneSparkRequested?.Invoke(target.Transform.position, caster, shatterSparkDamage);
            }
        }

        /// <summary>
        /// Invoked when a Fire skill intersects an active Blight Totem.
        /// </summary>
        public void NotifyThermalBlast(Vector3 position)
        {
            if (HitStopController.Instance != null)
            {
                HitStopController.Instance.TriggerHitStop(0.05f);
            }

            OnThermalBlastTriggered?.Invoke(position, thermalBlastRadius, thermalBlastDamage);
        }

        public float ThermalBlastRadius => thermalBlastRadius;
        public float ThermalBlastDamage => thermalBlastDamage;
    }
}
