using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Utilities
{
    /// <summary>
    /// Pools GameObjects by source prefab.
    ///
    /// Obstacles, collectibles and track segments are spawned and despawned constantly as
    /// the race streams past, and Instantiate/Destroy churn is one of the fastest ways to
    /// cause GC hitches on a low-end Android device. Every repeatedly spawned object in a
    /// race goes through here.
    ///
    /// The pool parents inactive instances to its own transform so they stay out of the way
    /// in the hierarchy, and keeps no per-frame work of its own.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PrefabPool : MonoBehaviour
    {
        /// <summary>
        /// Maps a live instance back to the prefab it came from, so Release does not need the
        /// caller to remember. Instance id is used as the key to avoid hashing Unity objects.
        /// </summary>
        private readonly Dictionary<int, GameObject> _instanceToPrefab = new Dictionary<int, GameObject>(256);

        private readonly Dictionary<int, Stack<GameObject>> _available = new Dictionary<int, Stack<GameObject>>(32);

        private Transform _parkingTransform;

        private void Awake()
        {
            _parkingTransform = transform;
        }

        /// <summary>
        /// Creates <paramref name="count"/> inactive instances up front, so the first obstacles
        /// of a race do not cause an Instantiate spike during the opening seconds.
        /// </summary>
        public void Prewarm(GameObject prefab, int count)
        {
            if (prefab == null || count <= 0)
            {
                return;
            }

            Stack<GameObject> stack = GetStack(prefab);
            for (int i = 0; i < count; i++)
            {
                GameObject instance = CreateInstance(prefab);
                instance.SetActive(false);
                stack.Push(instance);
            }
        }

        /// <summary>Takes an instance from the pool, creating one only if the pool is empty.</summary>
        public GameObject Get(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (prefab == null)
            {
                GameLog.Error("PrefabPool.Get was called with a null prefab.");
                return null;
            }

            Stack<GameObject> stack = GetStack(prefab);
            GameObject instance = stack.Count > 0 ? stack.Pop() : CreateInstance(prefab);

            Transform instanceTransform = instance.transform;
            instanceTransform.SetParent(parent != null ? parent : _parkingTransform, false);
            instanceTransform.SetPositionAndRotation(position, rotation);

            instance.SetActive(true);
            return instance;
        }

        /// <summary>
        /// Returns an instance to the pool. Objects not created by this pool are destroyed
        /// instead, so a caller mistake cannot quietly corrupt the pool's bookkeeping.
        /// </summary>
        public void Release(GameObject instance)
        {
            if (instance == null)
            {
                return;
            }

            int id = instance.GetInstanceID();
            if (!_instanceToPrefab.TryGetValue(id, out GameObject prefab))
            {
                GameLog.Warning("PrefabPool.Release got an object it did not create: " + instance.name);
                Destroy(instance);
                return;
            }

            instance.SetActive(false);
            instance.transform.SetParent(_parkingTransform, false);
            GetStack(prefab).Push(instance);
        }

        /// <summary>Destroys every pooled instance. Called when a race tears down.</summary>
        public void Clear()
        {
            foreach (KeyValuePair<int, Stack<GameObject>> entry in _available)
            {
                while (entry.Value.Count > 0)
                {
                    GameObject instance = entry.Value.Pop();
                    if (instance != null)
                    {
                        Destroy(instance);
                    }
                }
            }

            _available.Clear();
            _instanceToPrefab.Clear();
        }

        private Stack<GameObject> GetStack(GameObject prefab)
        {
            int key = prefab.GetInstanceID();
            if (!_available.TryGetValue(key, out Stack<GameObject> stack))
            {
                stack = new Stack<GameObject>(16);
                _available.Add(key, stack);
            }

            return stack;
        }

        private GameObject CreateInstance(GameObject prefab)
        {
            GameObject instance = Instantiate(prefab, _parkingTransform);
            _instanceToPrefab[instance.GetInstanceID()] = prefab;
            return instance;
        }
    }
}
