using System;
using System.Collections.Generic;
using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Player;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.Enemies
{
    public readonly struct RunSummaryData
    {
        public readonly bool Extracted;
        public readonly int CycleReached;
        public readonly int TotalKills;
        public readonly int BossesDefeated;
        public readonly int SoulstonesEarned;
        public readonly float DurationSeconds;

        public RunSummaryData(bool extracted, int cycleReached, int totalKills, int bossesDefeated, int soulstonesEarned, float durationSeconds)
        {
            Extracted = extracted;
            CycleReached = cycleReached;
            TotalKills = totalKills;
            BossesDefeated = bossesDefeated;
            SoulstonesEarned = soulstonesEarned;
            DurationSeconds = durationSeconds;
        }
    }

    /// <summary>
    /// Full Soulstone Survivors Run Director:
    /// - Kill-Paced Boss Summon Gauge (accelerated by breaking 3 Demon Rift Obelisks -> Skill Evolution Chests)
    /// - Pooled Destructible Mana Crystals (Healing Orbs, Soul Magnets, Haste/Frenzy Shrines)
    /// - Post-Boss 3-Portal Loop (Blue Extract, Yellow Endless Cycle, Red Overlord Multi-Boss Rush)
    /// - Curse/Threat Tier scaling & Soulstone reward calculation.
    /// </summary>
    public sealed class RunDirector : MonoBehaviour
    {
        public const int TotalObelisksPerCycle = 3;

        [Header("Player & Systems")]
        [SerializeField] private PlayerController playerController;
        [SerializeField] private HealthComponent playerHealth;
        [SerializeField] private PlayerExperience playerExperience;
        [SerializeField] private SkillCaster skillCaster;
        [SerializeField] private UpgradeDraftManager upgradeDraftManager;
        [SerializeField] private PostBossPortalManager portalManager;

        [Header("Arena & Spawn Cap")]
        [SerializeField] private float spawnMinRadius = 15f;
        [SerializeField] private float spawnMaxRadius = 22f;
        [SerializeField] private float arenaHalfExtent = 38f;
        [SerializeField] private int maxActiveEnemies = 250;

        [Header("Kill-Paced Boss Gauge")]
        [SerializeField] private int baseKillsToSummonBoss = 120;
        [SerializeField] private int obeliskKillGaugeBonus = 30;
        [SerializeField] private float crystalSpawnInterval = 28f;

        [Header("4 MVP Monster Archetypes & Prefabs")]
        [SerializeField] private EnemyArchetypeData swarmArchetype;
        [SerializeField] private EnemyArchetypeData rangedArchetype;
        [SerializeField] private EnemyArchetypeData chargerArchetype;
        [SerializeField] private EnemyArchetypeData tankArchetype;
        [SerializeField] private DemonRiftObelisk obeliskPrefab;
        [SerializeField] private DestructibleManaCrystal manaCrystalPrefab;
        [SerializeField] private DemonLordBossController stageBossPrefab;
        [SerializeField] private EnemyArchetypeData stageBossData;

        private readonly HashSet<EnemyController> _activeEnemies = new HashSet<EnemyController>();
        private readonly List<DemonLordBossController> _activeBosses = new List<DemonLordBossController>();

        private bool _runActive;
        private int _cycleCount = 1;
        private int _cycleKills;
        private int _totalKills;
        private int _bossesDefeated;
        private int _obelisksDestroyedInCycle;
        private int _obelisksSpawnedInCycle;
        private float _elapsedSeconds;
        private float _spawnTimer;
        private float _crystalTimer;
        private bool _bossEncounterActive;
        private float _curseHealthMult = 1f;
        private float _curseRewardMult = 1f;

        public int CycleCount => _cycleCount;
        public int TotalKills => _totalKills;
        public float BossGaugeNormalized => Mathf.Clamp01((float)_cycleKills / Mathf.Max(1, GetKillsRequiredForCycle()));

        public event Action<float> OnRunTimerUpdated;
        public event Action<float, int> OnBossGaugeUpdated;           // normalized, cycleCount
        public event Action<int, int> OnObeliskProgressChanged;
        public event Action<EnemyArchetypeData, DemonLordBossController> OnBossEncounterStarted;
        public event Action<RunSummaryData> OnRunFinished;

        private void OnEnable()
        {
            if (portalManager != null)
            {
                portalManager.OnPortalChosen += HandlePortalChosen;
            }

            if (playerHealth != null)
            {
                playerHealth.OnDied += HandlePlayerDied;
            }
        }

        private void OnDisable()
        {
            if (portalManager != null)
            {
                portalManager.OnPortalChosen -= HandlePortalChosen;
            }

            if (playerHealth != null)
            {
                playerHealth.OnDied -= HandlePlayerDied;
            }
        }

        public void BeginNewRun(float curseHpMult = 1f, float curseRewardMult = 1f)
        {
            _curseHealthMult = Mathf.Max(1f, curseHpMult);
            _curseRewardMult = Mathf.Max(1f, curseRewardMult);
            _cycleCount = 1;
            _cycleKills = 0;
            _totalKills = 0;
            _bossesDefeated = 0;
            _elapsedSeconds = 0f;
            _spawnTimer = 0.4f;
            _crystalTimer = 12f;
            _bossEncounterActive = false;
            _runActive = true;

            ResetCycleObelisks();
            OnBossGaugeUpdated?.Invoke(0f, _cycleCount);
        }

        public void StopRun()
        {
            _runActive = false;
            if (portalManager != null)
            {
                portalManager.ClearPortals();
            }
        }

        private void Update()
        {
            if (!_runActive || playerController == null) return;

            float dt = Time.deltaTime;
            _elapsedSeconds += dt;
            OnRunTimerUpdated?.Invoke(_elapsedSeconds);

            UpdateManaCrystalSpawning(dt);
            UpdateHordeSpawning(dt);
        }

        private int GetKillsRequiredForCycle() => Mathf.RoundToInt(baseKillsToSummonBoss * (1f + (_cycleCount - 1) * 0.35f));

        private void UpdateHordeSpawning(float dt)
        {
            if (_activeEnemies.Count >= maxActiveEnemies || ObjectPoolManager.Instance == null) return;

            _spawnTimer -= dt;
            if (_spawnTimer > 0f) return;

            float intensity = Mathf.Clamp01((_elapsedSeconds / 600f) + (_cycleCount - 1) * 0.25f);
            _spawnTimer = Mathf.Lerp(1.25f, 0.22f, intensity);

            int batch = Mathf.RoundToInt(Mathf.Lerp(2, 8, intensity));
            for (int i = 0; i < batch && _activeEnemies.Count < maxActiveEnemies; i++)
            {
                SpawnEnemy(PickArchetype(intensity));
            }
        }

        private void UpdateManaCrystalSpawning(float dt)
        {
            if (manaCrystalPrefab == null || ObjectPoolManager.Instance == null) return;

            _crystalTimer -= dt;
            if (_crystalTimer > 0f) return;

            _crystalTimer = crystalSpawnInterval;
            Vector3 pos = ComputeRingSpawn(10f, 18f);
            DestructibleManaCrystal crystal = ObjectPoolManager.Instance.Spawn(manaCrystalPrefab, pos, Quaternion.identity);
            if (crystal != null)
            {
                crystal.Initialize(playerController.transform, playerHealth, playerController, skillCaster);
            }
        }

        private EnemyArchetypeData PickArchetype(float intensity)
        {
            float roll = UnityEngine.Random.value;
            if (intensity < 0.20f) return swarmArchetype;
            if (intensity < 0.45f) return (roll < 0.7f || rangedArchetype == null) ? swarmArchetype : rangedArchetype;
            if (intensity < 0.70f)
            {
                if (roll < 0.50f) return swarmArchetype;
                if (roll < 0.78f && rangedArchetype != null) return rangedArchetype;
                return chargerArchetype != null ? chargerArchetype : swarmArchetype;
            }

            if (roll < 0.42f) return swarmArchetype;
            if (roll < 0.64f && rangedArchetype != null) return rangedArchetype;
            if (roll < 0.84f && chargerArchetype != null) return chargerArchetype;
            return tankArchetype != null ? tankArchetype : swarmArchetype;
        }

        private void SpawnEnemy(EnemyArchetypeData data)
        {
            if (data == null || data.prefab == null) return;

            Vector3 pos = ComputeRingSpawn(spawnMinRadius, spawnMaxRadius);
            GameObject go = ObjectPoolManager.Instance.Spawn(data.prefab, pos, Quaternion.identity);
            if (go != null && go.TryGetComponent<EnemyController>(out var enemy))
            {
                float effectiveMinutes = (_elapsedSeconds / 60f) + ((_cycleCount - 1) * 4f) + ((_curseHealthMult - 1f) * 3f);
                enemy.Initialize(data, playerController.transform, playerExperience, effectiveMinutes);
                enemy.OnEnemyDefeated += HandleEnemyDefeated;
                _activeEnemies.Add(enemy);
            }
        }

        private void ResetCycleObelisks()
        {
            _obelisksDestroyedInCycle = 0;
            _obelisksSpawnedInCycle = 0;
            OnObeliskProgressChanged?.Invoke(0, TotalObelisksPerCycle);

            if (obeliskPrefab == null || ObjectPoolManager.Instance == null) return;

            for (int i = 0; i < TotalObelisksPerCycle; i++)
            {
                float angle = (i * 120f + 30f) * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 22f;
                DemonRiftObelisk obelisk = ObjectPoolManager.Instance.Spawn(obeliskPrefab, pos, Quaternion.identity);
                if (obelisk != null)
                {
                    obelisk.Initialize(playerController.transform, playerExperience, _elapsedSeconds / 60f);
                    obelisk.OnObeliskDestroyed += HandleObeliskDestroyed;
                    _obelisksSpawnedInCycle++;
                }
            }
        }

        private void HandleObeliskDestroyed(DemonRiftObelisk obelisk, EnemyController miniBoss)
        {
            obelisk.OnObeliskDestroyed -= HandleObeliskDestroyed;
            _obelisksDestroyedInCycle++;
            OnObeliskProgressChanged?.Invoke(_obelisksDestroyedInCycle, TotalObelisksPerCycle);

            if (miniBoss != null)
            {
                miniBoss.OnEnemyDefeated += HandleEnemyDefeated;
                _activeEnemies.Add(miniBoss);
            }

            // Obelisks drop a Skill Evolution Chest bonus draft and accelerate the Kill-Paced Boss Gauge
            if (upgradeDraftManager != null)
            {
                upgradeDraftManager.TriggerBonusDraft();
            }

            AddKillProgress(obeliskKillGaugeBonus);
        }

        private void HandleEnemyDefeated(EnemyController enemy)
        {
            if (enemy != null)
            {
                enemy.OnEnemyDefeated -= HandleEnemyDefeated;
                _activeEnemies.Remove(enemy);
            }

            _totalKills++;
            AddKillProgress(1);
        }

        private void AddKillProgress(int amount)
        {
            if (_bossEncounterActive) return;

            _cycleKills += amount;
            OnBossGaugeUpdated?.Invoke(BossGaugeNormalized, _cycleCount);

            if (_cycleKills >= GetKillsRequiredForCycle())
            {
                SpawnBossWave(bossCount: 1);
            }
        }

        private void SpawnBossWave(int bossCount)
        {
            if (stageBossPrefab == null || ObjectPoolManager.Instance == null) return;

            _bossEncounterActive = true;
            _activeBosses.Clear();

            for (int i = 0; i < bossCount; i++)
            {
                Vector3 pos = ComputeRingSpawn(15f, 19f);
                DemonLordBossController boss = ObjectPoolManager.Instance.Spawn(stageBossPrefab, pos, Quaternion.identity);
                if (boss != null)
                {
                    float effectiveMinutes = (_elapsedSeconds / 60f) + ((_cycleCount - 1) * 6f) + ((_curseHealthMult - 1f) * 4f);
                    boss.Initialize(playerController.transform, effectiveMinutes);
                    boss.OnBossDefeated += () => HandleSingleBossDefeated(boss);
                    _activeBosses.Add(boss);

                    if (i == 0)
                    {
                        OnBossEncounterStarted?.Invoke(stageBossData, boss);
                    }
                }
            }
        }

        private void HandleSingleBossDefeated(DemonLordBossController boss)
        {
            _bossesDefeated++;
            _activeBosses.Remove(boss);

            if (_activeBosses.Count == 0 && _runActive)
            {
                _bossEncounterActive = false;
                if (portalManager != null)
                {
                    portalManager.SpawnPostBossPortals(playerController.transform.position + Vector3.forward * 5f, playerController);
                }
                else
                {
                    FinishRun(extracted: true);
                }
            }
        }

        private void HandlePortalChosen(PostBossPortalType portalType)
        {
            switch (portalType)
            {
                case PostBossPortalType.Blue_Extract:
                    FinishRun(extracted: true);
                    break;

                case PostBossPortalType.Yellow_EndlessCycle:
                    _cycleCount++;
                    _cycleKills = 0;
                    ResetCycleObelisks();
                    OnBossGaugeUpdated?.Invoke(0f, _cycleCount);
                    break;

                case PostBossPortalType.Red_OverlordBossRush:
                    _cycleCount++;
                    _cycleKills = GetKillsRequiredForCycle();
                    OnBossGaugeUpdated?.Invoke(1f, _cycleCount);
                    SpawnBossWave(bossCount: Mathf.Min(3, 1 + _cycleCount));
                    break;
            }
        }

        private void HandlePlayerDied(DamageInfo killingBlow)
        {
            if (_runActive)
            {
                FinishRun(extracted: false);
            }
        }

        private void FinishRun(bool extracted)
        {
            _runActive = false;
            if (portalManager != null) portalManager.ClearPortals();

            int baseEssence = (_totalKills / 2) + (_bossesDefeated * 120) + (_cycleCount * 40);
            float extractBonus = extracted ? 1.25f : 0.70f;
            int finalSoulstones = Mathf.RoundToInt(baseEssence * extractBonus * _curseRewardMult);

            var summary = new RunSummaryData(
                extracted: extracted,
                cycleReached: _cycleCount,
                totalKills: _totalKills,
                bossesDefeated: _bossesDefeated,
                soulstonesEarned: finalSoulstones,
                durationSeconds: _elapsedSeconds
            );

            OnRunFinished?.Invoke(summary);
        }

        private Vector3 ComputeRingSpawn(float minR, float maxR)
        {
            float angle = UnityEngine.Random.value * Mathf.PI * 2f;
            float dist = UnityEngine.Random.Range(minR, maxR);
            Vector3 candidate = playerController.transform.position + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
            candidate.x = Mathf.Clamp(candidate.x, -arenaHalfExtent, arenaHalfExtent);
            candidate.z = Mathf.Clamp(candidate.z, -arenaHalfExtent, arenaHalfExtent);
            candidate.y = playerController.transform.position.y;
            return candidate;
        }
    }
}
