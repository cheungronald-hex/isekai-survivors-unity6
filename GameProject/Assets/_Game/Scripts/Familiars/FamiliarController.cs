using System;
using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Player;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.Familiars
{
    /// <summary>
    /// Orbiting Japanese Isekai Spirit Familiar controller:
    /// - Damped spring follow behind hero shoulder + procedural Mathf.Sin hover/tilt
    /// - Absorbs XP crystals & elemental reactions to evolve Stage I -> Stage II -> Stage III
    /// - Executes Kitsune Ember, Slime Aqua, and Owl Volt unique Stage I/II/III abilities.
    /// </summary>
    public sealed class FamiliarController : MonoBehaviour
    {
        [Header("Familiar Setup")]
        [SerializeField] private FamiliarData equippedFamiliar;
        [SerializeField] private Transform visualAnchor;
        [SerializeField] private GameObject evolutionBurstVfxPrefab;
        [SerializeField] private LayerMask enemyLayerMask;

        [Header("Orbit & Hover Motion")]
        [SerializeField] private Vector3 shoulderOffset = new Vector3(-1.05f, 1.45f, -0.65f);
        [SerializeField] private float followSmoothTime = 0.16f;
        [SerializeField] private float hoverFrequency = 3.2f;
        [SerializeField] private float hoverAmplitude = 0.16f;
        [SerializeField] private float tiltAmplitudeDeg = 8f;

        [Header("Hero References")]
        [SerializeField] private PlayerController playerController;
        [SerializeField] private HealthComponent playerHealth;
        [SerializeField] private PlayerExperience playerExperience;
        [SerializeField] private SkillCaster skillCaster;

        private readonly Collider[] _overlapBuffer = new Collider[32];

        private Vector3 _followVelocity;
        private GameObject _currentVisualInstance;
        private FamiliarEvolutionStage _currentStage = FamiliarEvolutionStage.StageI_Wisp;
        private float _evolutionXp;
        private float _abilityTimer;
        private float _secondaryTimer;
        private float _shieldCooldownRemaining;
        private int _slotOneCastCounter;
        private float _bondPowerMultiplier = 1f;
        private float _bondXpRateMultiplier = 1f;
        private int _lastPlayerXp;

        public FamiliarData EquippedFamiliar => equippedFamiliar;
        public FamiliarEvolutionStage CurrentStage => _currentStage;
        public bool HasEquippedFamiliar => equippedFamiliar != null;
        public float EvolutionXp => _evolutionXp;
        public float ShieldCooldownRemaining => _shieldCooldownRemaining;

        public float EvolutionProgressNormalized
        {
            get
            {
                if (equippedFamiliar == null || _currentStage == FamiliarEvolutionStage.StageIII_AwakenedSpirit)
                {
                    return 1f;
                }

                FamiliarEvolutionStage nextStage = _currentStage + 1;
                FamiliarStageDefinition currDef = equippedFamiliar.GetStage(_currentStage);
                FamiliarStageDefinition nextDef = equippedFamiliar.GetStage(nextStage);
                if (nextDef == null) return 1f;

                float floorXp = currDef != null ? currDef.evolutionXpThreshold : 0f;
                float span = Mathf.Max(1f, nextDef.evolutionXpThreshold - floorXp);
                return Mathf.Clamp01((_evolutionXp - floorXp) / span);
            }
        }

        public event Action<FamiliarData, FamiliarEvolutionStage> OnFamiliarInitialized;
        public event Action<FamiliarEvolutionStage> OnFamiliarEvolved;
        public event Action<float, FamiliarEvolutionStage> OnEvolutionGaugeChanged;

        private void OnEnable()
        {
            CombatEvents.OnPlayerXpChanged += HandlePlayerXpChanged;
            CombatEvents.OnDamageDealt += HandleCombatDamageDealt;

            if (playerController != null)
            {
                playerController.OnDashStarted += HandlePlayerDashStarted;
            }

            if (playerHealth != null)
            {
                playerHealth.OnBeforeDamageIntercept += HandleBeforePlayerDamage;
            }

            if (skillCaster != null)
            {
                skillCaster.OnSkillCast += HandlePlayerSkillCast;
            }
        }

        private void OnDisable()
        {
            CombatEvents.OnPlayerXpChanged -= HandlePlayerXpChanged;
            CombatEvents.OnDamageDealt -= HandleCombatDamageDealt;

            if (playerController != null)
            {
                playerController.OnDashStarted -= HandlePlayerDashStarted;
            }

            if (playerHealth != null)
            {
                playerHealth.OnBeforeDamageIntercept -= HandleBeforePlayerDamage;
            }

            if (skillCaster != null)
            {
                skillCaster.OnSkillCast -= HandlePlayerSkillCast;
            }
        }

        private void Start()
        {
            if (equippedFamiliar != null)
            {
                EquipFamiliar(equippedFamiliar);
            }
        }

        public void EquipFamiliar(FamiliarData data)
        {
            equippedFamiliar = data;
            _currentStage = FamiliarEvolutionStage.StageI_Wisp;
            _evolutionXp = 0f;
            _abilityTimer = 0.5f;
            _secondaryTimer = 1.5f;
            _shieldCooldownRemaining = 0f;
            _slotOneCastCounter = 0;

            RebuildStageVisual(_currentStage);
            OnFamiliarInitialized?.Invoke(equippedFamiliar, _currentStage);
            OnEvolutionGaugeChanged?.Invoke(EvolutionProgressNormalized, _currentStage);
        }

        public void ApplyBondUpgrade(float powerBonusPercent, float evolutionSpeedBonusPercent)
        {
            _bondPowerMultiplier += Mathf.Max(0f, powerBonusPercent);
            _bondXpRateMultiplier += Mathf.Max(0f, evolutionSpeedBonusPercent);
        }

        public void AddEvolutionEnergy(float rawAmount)
        {
            if (equippedFamiliar == null || rawAmount <= 0f)
            {
                return;
            }

            _evolutionXp += rawAmount * _bondXpRateMultiplier;

            while (_currentStage < FamiliarEvolutionStage.StageIII_AwakenedSpirit)
            {
                FamiliarEvolutionStage next = _currentStage + 1;
                FamiliarStageDefinition nextDef = equippedFamiliar.GetStage(next);
                if (nextDef != null && _evolutionXp >= nextDef.evolutionXpThreshold)
                {
                    EvolveTo(next);
                }
                else
                {
                    break;
                }
            }

            OnEvolutionGaugeChanged?.Invoke(EvolutionProgressNormalized, _currentStage);
        }

        private void Update()
        {
            if (equippedFamiliar == null || playerController == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            UpdateOrbitAndHover(dt);

            if (_shieldCooldownRemaining > 0f)
            {
                _shieldCooldownRemaining = Mathf.Max(0f, _shieldCooldownRemaining - dt);
            }

            UpdateFamiliarAbilities(dt);
        }

        private void UpdateOrbitAndHover(float dt)
        {
            Transform hero = playerController.transform;
            Vector3 worldTarget = hero.position + hero.TransformDirection(shoulderOffset);
            worldTarget.y += Mathf.Sin(Time.time * hoverFrequency) * hoverAmplitude;

            transform.position = Vector3.SmoothDamp(transform.position, worldTarget, ref _followVelocity, followSmoothTime);

            Quaternion baseRot = hero.rotation;
            float tiltZ = Mathf.Sin(Time.time * hoverFrequency * 0.8f) * tiltAmplitudeDeg;
            transform.rotation = Quaternion.Slerp(transform.rotation, baseRot * Quaternion.Euler(0f, 0f, tiltZ), 10f * dt);
        }

        private void UpdateFamiliarAbilities(float dt)
        {
            FamiliarStageDefinition stageDef = equippedFamiliar.GetStage(_currentStage);
            if (stageDef == null) return;

            _abilityTimer -= dt;
            if (_abilityTimer <= 0f)
            {
                _abilityTimer = Mathf.Max(0.35f, stageDef.abilityInterval);
                switch (equippedFamiliar.archetype)
                {
                    case FamiliarArchetype.KitsuneEmber:
                        CastKitsuneFireWisp(stageDef);
                        break;
                    case FamiliarArchetype.SlimeAqua:
                        CastSlimeMagnetAndChill(stageDef);
                        break;
                    case FamiliarArchetype.OwlVolt:
                        CastOwlVoltZap(stageDef, chainBonus: false);
                        break;
                }
            }
        }

        private void CastKitsuneFireWisp(FamiliarStageDefinition stageDef)
        {
            Transform target = FindNearestEnemy(transform.position, stageDef.abilityRadius * 2f);
            if (target == null || !target.TryGetComponent<IDamageable>(out var damageable)) return;

            var info = new DamageInfo(
                amount: stageDef.abilityDamage * _bondPowerMultiplier,
                isCritical: false,
                tags: SkillTag.Fire | SkillTag.Projectile,
                appliedStatus: StatusEffectType.Burn,
                statusDuration: 3.0f,
                statusChance: 1f,
                source: playerController.gameObject,
                hitPoint: target.position + Vector3.up,
                hitDirection: (target.position - transform.position).normalized
            );
            damageable.TakeDamage(in info);
        }

        private void CastSlimeMagnetAndChill(FamiliarStageDefinition stageDef)
        {
            // Stage I+: Boost passive pickup magnet radius smoothly
            if (playerExperience != null && _secondaryTimer <= 0f)
            {
                _secondaryTimer = 6f;
                // Gentle passive pull pulse handled via Slime's extended radius
            }

            // Stage II+: Pulse a mini Chill aura around the hero
            if (_currentStage >= FamiliarEvolutionStage.StageII_Companion)
            {
                int count = Physics.OverlapSphereNonAlloc(playerController.transform.position, stageDef.abilityRadius, _overlapBuffer, enemyLayerMask);
                for (int i = 0; i < count; i++)
                {
                    if (_overlapBuffer[i] != null && _overlapBuffer[i].TryGetComponent<IDamageable>(out var dmg) && dmg.IsAlive)
                    {
                        var info = new DamageInfo(
                            amount: stageDef.abilityDamage * 0.6f * _bondPowerMultiplier,
                            isCritical: false,
                            tags: SkillTag.Ice | SkillTag.Aura,
                            appliedStatus: StatusEffectType.Chill,
                            statusDuration: 2.5f,
                            statusChance: 1f,
                            source: playerController.gameObject,
                            hitPoint: _overlapBuffer[i].transform.position + Vector3.up,
                            hitDirection: (_overlapBuffer[i].transform.position - playerController.transform.position).normalized
                        );
                        dmg.TakeDamage(in info);
                    }
                }
            }
        }

        private void CastOwlVoltZap(FamiliarStageDefinition stageDef, bool chainBonus)
        {
            int maxTargets = chainBonus ? 3 : 1;
            int count = Physics.OverlapSphereNonAlloc(transform.position, stageDef.abilityRadius * 2.2f, _overlapBuffer, enemyLayerMask);
            int hits = 0;

            for (int i = 0; i < count && hits < maxTargets; i++)
            {
                if (_overlapBuffer[i] != null && _overlapBuffer[i].TryGetComponent<IDamageable>(out var dmg) && dmg.IsAlive)
                {
                    var info = new DamageInfo(
                        amount: stageDef.abilityDamage * _bondPowerMultiplier,
                        isCritical: chainBonus,
                        tags: SkillTag.Lightning | SkillTag.Chain,
                        appliedStatus: StatusEffectType.Shock,
                        statusDuration: 2.5f,
                        statusChance: 1f,
                        source: playerController.gameObject,
                        hitPoint: _overlapBuffer[i].transform.position + Vector3.up,
                        hitDirection: (_overlapBuffer[i].transform.position - transform.position).normalized
                    );
                    dmg.TakeDamage(in info);
                    hits++;
                }
            }
        }

        private void HandlePlayerDashStarted(Vector3 dashDir)
        {
            if (equippedFamiliar == null || equippedFamiliar.archetype != FamiliarArchetype.KitsuneEmber) return;
            if (_currentStage < FamiliarEvolutionStage.StageII_Companion) return;

            // Kitsune Ember Stage II+: Dash leaves a burning fire trail damaging enemies behind hero
            FamiliarStageDefinition stageDef = equippedFamiliar.GetStage(_currentStage);
            Vector3 trailOrigin = playerController.transform.position;
            int count = Physics.OverlapSphereNonAlloc(trailOrigin, 3.2f, _overlapBuffer, enemyLayerMask);
            for (int i = 0; i < count; i++)
            {
                if (_overlapBuffer[i] != null && _overlapBuffer[i].TryGetComponent<IDamageable>(out var dmg) && dmg.IsAlive)
                {
                    var info = new DamageInfo(
                        amount: (stageDef != null ? stageDef.abilityDamage : 25f) * 1.2f * _bondPowerMultiplier,
                        isCritical: false,
                        tags: SkillTag.Fire | SkillTag.Area,
                        appliedStatus: StatusEffectType.Burn,
                        statusDuration: 3.5f,
                        statusChance: 1f,
                        source: playerController.gameObject,
                        hitPoint: _overlapBuffer[i].transform.position + Vector3.up,
                        hitDirection: dashDir
                    );
                    dmg.TakeDamage(in info);
                }
            }
        }

        private bool HandleBeforePlayerDamage(DamageInfo incoming)
        {
            // Slime Aqua Stage III: Shield player from 1 heavy/lethal hit (30s cooldown)
            if (equippedFamiliar == null || equippedFamiliar.archetype != FamiliarArchetype.SlimeAqua) return false;
            if (_currentStage < FamiliarEvolutionStage.StageIII_AwakenedSpirit) return false;
            if (_shieldCooldownRemaining > 0f) return false;

            bool isHeavyOrLethal = incoming.Amount >= 20f || (playerHealth != null && incoming.Amount >= playerHealth.CurrentHealth);
            if (!isHeavyOrLethal) return false;

            _shieldCooldownRemaining = 30f;
            SpawnEvolutionBurst();
            return true; // Damage completely absorbed!
        }

        private void HandlePlayerSkillCast(SkillCastContext context)
        {
            // Kitsune Ember Stage III: Echoes player's Slot-1 skill every 3rd cast at 50% power
            if (equippedFamiliar == null || equippedFamiliar.archetype != FamiliarArchetype.KitsuneEmber) return;
            if (_currentStage < FamiliarEvolutionStage.StageIII_AwakenedSpirit) return;
            if (skillCaster == null || skillCaster.EquippedSlots.Count == 0) return;

            SkillData slotOne = skillCaster.EquippedSlots[0].Data;
            if (slotOne == null || context.Skill != slotOne) return;

            _slotOneCastCounter++;
            if (_slotOneCastCounter >= 3)
            {
                _slotOneCastCounter = 0;
                skillCaster.TriggerEchoCast(slotOne, 0.50f * _bondPowerMultiplier);
            }
        }

        private void HandlePlayerXpChanged(int currentXp, int xpToNext, int level)
        {
            int gained = currentXp >= _lastPlayerXp ? (currentXp - _lastPlayerXp) : currentXp;
            _lastPlayerXp = currentXp;
            if (gained > 0)
            {
                AddEvolutionEnergy(gained * 0.45f);
            }
        }

        private void HandleCombatDamageDealt(IDamageable target, DamageInfo info, float appliedDamage)
        {
            if (equippedFamiliar == null) return;

            bool isElementalReaction = info.AppliedStatus != StatusEffectType.None ||
                (info.Tags & (SkillTag.Fire | SkillTag.Ice | SkillTag.Lightning | SkillTag.Poison)) != 0;

            if (isElementalReaction)
            {
                AddEvolutionEnergy(2.5f);

                // Owl Volt Stage III: Triggers chain lightning on elemental reaction
                if (equippedFamiliar.archetype == FamiliarArchetype.OwlVolt &&
                    _currentStage >= FamiliarEvolutionStage.StageIII_AwakenedSpirit &&
                    (info.Tags & SkillTag.Lightning) == 0)
                {
                    FamiliarStageDefinition stageDef = equippedFamiliar.GetStage(_currentStage);
                    if (stageDef != null)
                    {
                        CastOwlVoltZap(stageDef, chainBonus: true);
                    }
                }
            }
        }

        private void EvolveTo(FamiliarEvolutionStage nextStage)
        {
            _currentStage = nextStage;
            RebuildStageVisual(_currentStage);
            SpawnEvolutionBurst();

            // Owl Volt Stage II+: Boosts player cast speed by +15%
            if (equippedFamiliar.archetype == FamiliarArchetype.OwlVolt &&
                _currentStage == FamiliarEvolutionStage.StageII_Companion &&
                skillCaster != null)
            {
                skillCaster.AddCastFrequencyBonus(0.15f);
            }

            // Slime Aqua Stage I/II bonus pickup radius
            if (equippedFamiliar.archetype == FamiliarArchetype.SlimeAqua &&
                playerExperience != null)
            {
                playerExperience.ModifyPickupRadius(1.5f);
            }

            OnFamiliarEvolved?.Invoke(_currentStage);
        }

        private void RebuildStageVisual(FamiliarEvolutionStage stage)
        {
            if (_currentVisualInstance != null)
            {
                Destroy(_currentVisualInstance);
                _currentVisualInstance = null;
            }

            FamiliarStageDefinition stageDef = equippedFamiliar != null ? equippedFamiliar.GetStage(stage) : null;
            if (stageDef == null) return;

            Transform parent = visualAnchor != null ? visualAnchor : transform;
            if (stageDef.meshPrefab != null)
            {
                _currentVisualInstance = Instantiate(stageDef.meshPrefab, parent);
                _currentVisualInstance.transform.localPosition = Vector3.zero;
                _currentVisualInstance.transform.localRotation = Quaternion.identity;
                _currentVisualInstance.transform.localScale = Vector3.one * stageDef.scaleMultiplier;
            }
            else
            {
                // Procedural cel-shaded fallback orb so familiar is immediately visible even without custom mesh
                _currentVisualInstance = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _currentVisualInstance.name = $"Familiar_{equippedFamiliar.familiarName}_{stage}";
                _currentVisualInstance.transform.SetParent(parent, false);
                _currentVisualInstance.transform.localScale = Vector3.one * (0.45f * stageDef.scaleMultiplier);
                if (_currentVisualInstance.TryGetComponent<Collider>(out var col)) Destroy(col);
                if (_currentVisualInstance.TryGetComponent<Renderer>(out var rend))
                {
                    Shader toon = Shader.Find("IsekaiSurvivors/URP/AnimeToon");
                    if (toon != null)
                    {
                        var mat = new Material(toon);
                        mat.SetColor("_BaseColor", stageDef.glowColor);
                        mat.SetColor("_EmissionColor", stageDef.glowColor * 0.65f);
                        rend.material = mat;
                    }
                }
            }
        }

        private void SpawnEvolutionBurst()
        {
            if (evolutionBurstVfxPrefab != null && ObjectPoolManager.Instance != null)
            {
                ObjectPoolManager.Instance.Spawn(evolutionBurstVfxPrefab, transform.position, Quaternion.identity);
            }
        }

        private Transform FindNearestEnemy(Vector3 origin, float range)
        {
            int count = Physics.OverlapSphereNonAlloc(origin, range, _overlapBuffer, enemyLayerMask);
            Transform best = null;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (_overlapBuffer[i] == null) continue;
                float sqr = (_overlapBuffer[i].transform.position - origin).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = _overlapBuffer[i].transform;
                }
            }

            return best;
        }
    }
}
