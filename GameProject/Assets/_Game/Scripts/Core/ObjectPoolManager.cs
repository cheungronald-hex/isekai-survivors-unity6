using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace IsekaiSurvivors.Core
{
    /// <summary>
    /// Optional lifecycle interface for pooled components to reset state on spawn/despawn.
    /// </summary>
    public interface IPoolable
    {
        void OnSpawnFromPool();
        void OnReturnToPool();
    }

    /// <summary>
    /// Centralized object pool manager built on UnityEngine.Pool.ObjectPool&lt;T&gt;.
    /// Mandatory for projectiles, magic circles, XP crystals, damage popups, and enemies
    /// to maintain 60+ FPS with 250+ active entities.
    /// </summary>
    public sealed class ObjectPoolManager : MonoBehaviour
    {
        public static ObjectPoolManager Instance { get; private set; }

        [Header("Default Pool Settings")]
        [SerializeField] private int defaultCapacity = 32;
        [SerializeField] private int defaultMaxSize = 512;
        [SerializeField] private bool collectionChecks = false;

        private readonly Dictionary<GameObject, IObjectPool<GameObject>> _pools = new Dictionary<GameObject, IObjectPool<GameObject>>();
        private readonly Dictionary<GameObject, GameObject> _instanceToPrefab = new Dictionary<GameObject, GameObject>();
        private readonly Dictionary<GameObject, Transform> _poolRoots = new Dictionary<GameObject, Transform>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void Prewarm(GameObject prefab, int count)
        {
            if (prefab == null || count <= 0)
            {
                return;
            }

            IObjectPool<GameObject> pool = GetOrCreatePool(prefab, Mathf.Max(count, defaultCapacity), defaultMaxSize);
            var warmed = new List<GameObject>(count);
            for (int i = 0; i < count; i++)
            {
                warmed.Add(pool.Get());
            }

            for (int i = 0; i < warmed.Count; i++)
            {
                pool.Release(warmed[i]);
            }
        }

        public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (prefab == null)
            {
                return null;
            }

            IObjectPool<GameObject> pool = GetOrCreatePool(prefab, defaultCapacity, defaultMaxSize);
            GameObject instance = pool.Get();

            Transform t = instance.transform;
            if (parent != null)
            {
                t.SetParent(parent, false);
            }

            t.SetPositionAndRotation(position, rotation);

            if (instance.TryGetComponent<IPoolable>(out var poolable))
            {
                poolable.OnSpawnFromPool();
            }

            return instance;
        }

        public T Spawn<T>(T prefabComponent, Vector3 position, Quaternion rotation, Transform parent = null)
            where T : Component
        {
            if (prefabComponent == null)
            {
                return null;
            }

            GameObject go = Spawn(prefabComponent.gameObject, position, rotation, parent);
            return go != null ? go.GetComponent<T>() : null;
        }

        public void Release(GameObject instance)
        {
            if (instance == null)
            {
                return;
            }

            if (!_instanceToPrefab.TryGetValue(instance, out GameObject prefabKey) ||
                !_pools.TryGetValue(prefabKey, out IObjectPool<GameObject> pool))
            {
                Destroy(instance);
                return;
            }

            if (instance.TryGetComponent<IPoolable>(out var poolable))
            {
                poolable.OnReturnToPool();
            }

            if (_poolRoots.TryGetValue(prefabKey, out Transform root))
            {
                instance.transform.SetParent(root, false);
            }

            pool.Release(instance);
        }

        private IObjectPool<GameObject> GetOrCreatePool(GameObject prefab, int capacity, int maxSize)
        {
            if (_pools.TryGetValue(prefab, out IObjectPool<GameObject> existing))
            {
                return existing;
            }

            var rootObj = new GameObject($"Pool_{prefab.name}");
            rootObj.transform.SetParent(transform, false);
            _poolRoots[prefab] = rootObj.transform;

            IObjectPool<GameObject> created = new ObjectPool<GameObject>(
                createFunc: () =>
                {
                    GameObject obj = Instantiate(prefab, rootObj.transform);
                    obj.SetActive(false);
                    _instanceToPrefab[obj] = prefab;
                    return obj;
                },
                actionOnGet: obj => obj.SetActive(true),
                actionOnRelease: obj => obj.SetActive(false),
                actionOnDestroy: obj =>
                {
                    if (obj != null)
                    {
                        _instanceToPrefab.Remove(obj);
                        Destroy(obj);
                    }
                },
                collectionCheck: collectionChecks,
                defaultCapacity: capacity,
                maxSize: maxSize
            );

            _pools[prefab] = created;
            return created;
        }
    }
}
