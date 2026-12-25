using System;
using System.Collections.Generic;
using UnityEngine;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Player;

namespace IsekaiSurvivors.Enemies
{
    /// <summary>
    /// Orchestrates the 12-Minute Isekai Run:
    /// - Escalates waves across 4 Monster Archetypes up to 250+ pooled active enemies
    /// - Spawns 3 destructible Demon Rift Obelisks in the Ancient Mana Courtyard
    /// - Triggers the multi-phase Demon Lord General Stage Boss at 12:00 (or after all 3 obelisks fall).
    /// </summary>
    public sealed class WaveDirector : MonoBehaviour
    {
        public const float TargetRunDurationSeconds = 720f; // 12-minute run
        public const int TotalObelisksPerRun = 3;

        [Header("Player & Arena")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private PlayerExperience playerExperience;
        [SerializeField] private float spawnMinRadius = 15f;
        [SerializeField] private float spawnMaxRadius = 22f;
        [SerializeField] private float arenaHalfExtent = 38f;
        [SerializeField] private int maxActiveEnemies = 250;

        [Header("4 MVP Monster Archetypes")]
        [SerializeField] private EnemyArchetypeData swarmArchetype;
        [SerializeField] private EnemyArchetypeData rangedArchetype;
        [SerializeField] private EnemyArchetypeData chargerArchetype;
        [SerializeField] private EnemyArchetypeData tankArchetype;

        [Header("Obelisks & Stage Boss")]
        [SerializeField] private DemonRiftObelisk obeliskPrefab;
        [SerializeField] private DemonLordBossController stageBossPrefab;
        [SerializeField] private EnemyArchetypeData stageBossData;
        [SerializeField] private float[] obeliskSpawnTimesSeconds = { 150f, 360f, 570f }; // 2:30, 6:00, 9:30

        [Header("Spawn Pacing")]
        [SerializeField] private float initialSpawnInterval = 1.35f;
        [SerializeField] private float minSpawnInterval = 0.22f;
        [SerializeField] private int initialBatchSize = 2;
        [SerializeField] private int maxBatchSize = 8;

        private readonly HashSet<EnemyController> _activeEnemies = new HashSet<EnemyController>();

        private float _elapsedSeconds;
        private float _spawnTimer;
        private int _obelisksSpawned;
        private int _obelisksDestroyed;
        private bool _bossSpawned;
        private bool _runEnded;

        public float ElapsedSeconds => _elapsedSeconds;
        public float RemainingSeconds => Mathf.Max(0f, TargetRunDurationSeconds - _elapsedSeconds);
        public int ActiveEnemyCount => _activeEnemies.Count;
        public int ObelisksDestroyed => _obelisksDestroyed;

        public event Action<float> OnRunTimerUpdated;
        public event Action<int, int> OnObeliskProgressChanged;
        public event Action<EnemyArchetypeData, DemonLordBossController> OnBossEncounterStarted;
        public event Action<bool> OnRunEnded; // true = victory

        private void Update()
        {
            if (_runEnded || playerTransform == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            _elapsedSeconds += dt;
            OnRunTimerUpdated?.Invoke(_elapsedSeconds);

            CheckObeliskSpawns();

            if (!_bossSpawned && _elapsedSeconds >= TargetRunDurationSeconds)
            {
                SpawnStageBoss();
            }

            UpdateHordeSpawning(dt);
        }

        private void UpdateHordeSpawning(float dt)
        {
            if (_activeEnemies.Count >= maxActiveEnemies || ObjectPoolManager.Instance == null)
            {
                return;
            }

            _spawnTimer -= dt;
            if (_spawnTimer > 0f)
            {
                return;
            }

            float progress = Mathf.Clamp01(_elapsedSeconds / TargetRunDurationSeconds);
            _spawnTimer = Mathf.Lerp(initialSpawnInterval, minSpawnInterval, progress);

            int batchCount = Mathf.RoundToInt(Mathf.Lerp(initialBatchSize, maxBatchSize, progress));
            for (int i = 0; i < batchCount && _activeEnemies.Count < maxActiveEnemies; i++)
            {
                EnemyArchetypeData chosen = PickArchetypeForTime(_elapsedSeconds);
                SpawnEnemy(chosen);
            }
        }

        private EnemyArchetypeData PickArchetypeForTime(float seconds)
        {
            float roll = UnityEngine.Random.value;

            // Minutes 0-2: Swarm focus
            if (seconds < 120f)
            {
                return swarmArchetype;
            }

            // Minutes 2-5: Swarm + Skeleton Archer
            if (seconds < 300f)
            {
                return (roll < 0.72f || rangedArchetype == null) ? swarmArchetype : rangedArchetype;
            }

            // Minutes 5-8: Swarm + Ranged + Dire Wolf Charger
            if (seconds < 480f)
            {
                if (roll < 0.50f) return swarmArchetype;
                if (roll < 0.78f && rangedArchetype != null) return rangedArchetype;
                return chargerArchetype != null ? chargerArchetype : swarmArchetype;
            }

            // Minutes 8-12: Full roster including Armored Ogre Tank
            if (roll < 0.42f) return swarmArchetype;
            if (roll < 0.65f && rangedArchetype != null) return rangedArchetype;
            if (roll < 0.85f && chargerArchetype != null) return chargerArchetype;
            return tankArchetype != null ? tankArchetype : swarmArchetype;
        }

        private void SpawnEnemy(EnemyArchetypeData data)
        {
            if (data == null || data.prefab == null)
            {
                return;
            }

            Vector3 spawnPos = ComputeRingSpawnPosition(spawnMinRadius, spawnMaxRadius);
            GameObject go = ObjectPoolManager.Instance.Spawn(data.prefab, spawnPos, Quaternion.identity);
            if (go != null && go.TryGetComponent<EnemyController>(out var enemy))
            {
                enemy.Initialize(data, playerTransform, playerExperience, _elapsedSeconds / 60f);
                enemy.OnEnemyDefeated += HandleEnemyDefeated;
                _activeEnemies.Add(enemy);
            }
        }

        private void CheckObeliskSpawns()
        {
            if (obeliskPrefab == null || _obelisksSpawned >= TotalObelisksPerRun)
            {
                return;
            }

            if (_obelisksSpawned < obeliskSpawnTimesSeconds.Length &&
                _elapsedSeconds >= obeliskSpawnTimesSeconds[_obelisksSpawned])
            {
                Vector3 pos = ComputeRingSpawnPosition(14f, 20f);
                DemonRiftObelisk obelisk = ObjectPoolManager.Instance != null
                    ? ObjectPoolManager.Instance.Spawn(obeliskPrefab, pos, Quaternion.identity)
                    : null;

                if (obelisk != null)
                {
                    obelisk.Initialize(playerTransform, playerExperience, _elapsedSeconds / 60f);
                    obelisk.OnObeliskDestroyed += HandleObeliskDestroyed;
                    _obelisksSpawned++;
                }
            }
        }

        private void HandleObeliskDestroyed(DemonRiftObelisk obelisk, EnemyController miniBoss)
        {
            obelisk.OnObeliskDestroyed -= HandleObeliskDestroyed;
            _obelisksDestroyed++;
            OnObeliskProgressChanged?.Invoke(_obelisksDestroyed, TotalObelisksPerRun);

            if (miniBoss != null)
            {
                miniBoss.OnEnemyDefeated += HandleEnemyDefeated;
                _activeEnemies.Add(miniBoss);
            }

            // Destroying all 3 obelisks summons the Stage Boss early
            if (!_bossSpawned && _obelisksDestroyed >= TotalObelisksPerRun)
            {
                SpawnStageBoss();
            }
        }

        private void SpawnStageBoss()
        {
            if (_bossSpawned || stageBossPrefab == null || ObjectPoolManager.Instance == null)
            {
                return;
            }

            _bossSpawned = true;
            Vector3 bossPos = ComputeRingSpawnPosition(16f, 20f);
            DemonLordBossController boss = ObjectPoolManager.Instance.Spawn(stageBossPrefab, bossPos, Quaternion.identity);
            if (boss != null)
            {
                boss.Initialize(playerTransform, _elapsedSeconds / 60f);
                boss.OnBossDefeated += HandleBossDefeated;
                OnBossEncounterStarted?.Invoke(stageBossData, boss);
            }
        }

        private void HandleEnemyDefeated(EnemyController enemy)
        {
            if (enemy != null)
            {
                enemy.OnEnemyDefeated -= HandleEnemyDefeated;
                _activeEnemies.Remove(enemy);
            }
        }

        private void HandleBossDefeated()
        {
            _runEnded = true;
            OnRunEnded?.Invoke(true);
        }

        private Vector3 ComputeRingSpawnPosition(float minR, float maxR)
        {
            float angle = UnityEngine.Random.value * Mathf.PI * 2f;
            float dist = UnityEngine.Random.Range(minR, maxR);
            Vector3 offset = new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
            Vector3 candidate = playerTransform.position + offset;
            candidate.x = Mathf.Clamp(candidate.x, -arenaHalfExtent, arenaHalfExtent);
            candidate.z = Mathf.Clamp(candidate.z, -arenaHalfExtent, arenaHalfExtent);
            candidate.y = playerTransform.position.y;
            return candidate;
        }
    }
}
