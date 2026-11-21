using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Gameplay
{
    /// <summary>
    /// Spins and bobs every active collectible from a single Update.
    ///
    /// A race has dozens of coins on screen at once. Giving each one its own Update costs a
    /// native-to-managed call per object per frame, which is one of the standard ways a
    /// mobile runner ends up CPU bound on a device like the Vivo Y20. One loop over a flat
    /// struct list is dramatically cheaper and allocates nothing in steady state.
    ///
    /// Collectibles register themselves on spawn and unregister on despawn.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CollectibleAnimationDriver : MonoBehaviour
    {
        /// <summary>
        /// One animated collectible. Held by value in a flat list so the loop is cache friendly
        /// and needs no virtual calls.
        /// </summary>
        private struct Entry
        {
            public Transform Transform;
            public Collectible Owner;
            public Vector3 BasePosition;
            public float SpinDegreesPerSecond;
            public float BobAmplitude;
            public float BobFrequency;
            public float PhaseOffset;
            public float SpinAngle;
            public Transform FlyTarget;
            public float FlyTimer;
        }

        /// <summary>Seconds a magnetised coin takes to fly into the pet.</summary>
        private const float FlySeconds = 0.28f;

        // P15 magnetic snap: a coin in the child's lane is pulled into the pet over its last
        // stretch, so collecting reads as a satisfying "zip". The brief's 0.3 m is a single frame
        // at race speed (invisible), so the pull covers the last metre and only bends coins the
        // pet was going to collect anyway (same lane) - it never changes what is collected.
        private const float SnapDistance = 1f;
        private const float SnapLaneHalfWidth = 0.7f;

        /// <summary>P15: the child's pet; its own coins snap in over the last metre. Null = off.</summary>
        public Transform SnapTarget { get; set; }

        private void Awake()
        {
            EdgePals.Core.ServiceLocator.Register(this);
        }

        private void OnDestroy()
        {
            if (EdgePals.Core.ServiceLocator.TryGet(out CollectibleAnimationDriver registered) && ReferenceEquals(registered, this))
            {
                EdgePals.Core.ServiceLocator.Unregister<CollectibleAnimationDriver>();
            }
        }

        /// <summary>
        /// Paw Magnet: collects, for <paramref name="powers"/>, every coin between the two
        /// distances in any lane. The player's own coins fly into the pet; a rival's are simply
        /// counted. Allocation-free.
        /// </summary>
        public void Attract(EdgePals.PowerUps.PowerUpController powers, float fromZ, float toZ)
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry entry = _entries[i];
                if (entry.FlyTarget != null || entry.Owner == null)
                {
                    continue;
                }

                float z = entry.BasePosition.z;
                if (z < fromZ || z > toZ)
                {
                    continue;
                }

                if (entry.Owner.CollectByMagnet(powers))
                {
                    entry.FlyTarget = powers.transform;
                    entry.FlyTimer = 0f;
                    entry.BasePosition = entry.Transform.position;
                    _entries[i] = entry;
                }
            }
        }

        private readonly List<Entry> _entries = new List<Entry>(128);

        /// <summary>
        /// Adds a collectible to the animation loop and returns its handle.
        /// The handle is an index into the list; <see cref="Unregister"/> keeps it correct.
        /// </summary>
        public int Register(
            Collectible owner,
            Transform target,
            float spinDegreesPerSecond,
            float bobAmplitude,
            float bobFrequency)
        {
            var entry = new Entry
            {
                Transform = target,
                Owner = owner,
                BasePosition = target.position,
                SpinDegreesPerSecond = spinDegreesPerSecond,
                BobAmplitude = bobAmplitude,
                BobFrequency = bobFrequency,

                // Offset by world position so a line of coins ripples instead of pulsing as
                // one block. Costs nothing and reads much better.
                PhaseOffset = target.position.z * 0.35f,
                SpinAngle = 0f
            };

            _entries.Add(entry);
            int handle = _entries.Count - 1;
            return handle;
        }

        /// <summary>
        /// Removes a collectible. The last entry is swapped into the hole, so removal stays
        /// O(1); the moved entry's owner is told its new handle.
        /// </summary>
        public void Unregister(int handle)
        {
            if (handle < 0 || handle >= _entries.Count)
            {
                return;
            }

            RemoveAt(handle);
        }

        /// <summary>
        /// Swap-removes one entry. The entry moved into the hole is told its new handle, so
        /// its owner can still unregister itself correctly afterwards.
        /// </summary>
        private void RemoveAt(int index)
        {
            int lastIndex = _entries.Count - 1;
            if (index != lastIndex)
            {
                Entry moved = _entries[lastIndex];
                _entries[index] = moved;

                if (moved.Owner != null)
                {
                    moved.Owner.OnAnimationHandleMoved(index);
                }
            }

            _entries.RemoveAt(lastIndex);
        }

        public void Clear()
        {
            _entries.Clear();
        }

        private void Update()
        {
            int count = _entries.Count;
            if (count == 0)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            float time = Time.time;
            bool snap = SnapTarget != null;
            Vector3 snapTo = snap ? SnapTarget.position + Vector3.up * 0.6f : Vector3.zero;

            for (int i = 0; i < count; i++)
            {
                Entry entry = _entries[i];

                // A pooled object can be destroyed between frames during teardown. Drop the
                // entry rather than skipping it, otherwise the list keeps growing with dead
                // rows that are walked every frame for the rest of the session.
                if (entry.Transform == null)
                {
                    RemoveAt(i);
                    count = _entries.Count;
                    i--;
                    continue;
                }

                if (entry.FlyTarget != null)
                {
                    // An arcing hop into the pet, then gone.
                    entry.FlyTimer += deltaTime;
                    float t = Mathf.Clamp01(entry.FlyTimer / FlySeconds);
                    Vector3 target = entry.FlyTarget.position + Vector3.up * 0.7f;
                    Vector3 flying = Vector3.Lerp(entry.BasePosition, target, t * t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.9f;
                    entry.Transform.SetPositionAndRotation(flying, Quaternion.Euler(0f, entry.SpinAngle + t * 720f, 0f));
                    _entries[i] = entry;

                    if (t >= 1f && entry.Owner != null)
                    {
                        // FinishFly unregisters this entry, which swaps the last one into slot i.
                        entry.Owner.FinishFly();
                        count = _entries.Count;
                        i--;
                    }

                    continue;
                }

                entry.SpinAngle += entry.SpinDegreesPerSecond * deltaTime;
                if (entry.SpinAngle >= 360f)
                {
                    entry.SpinAngle -= 360f;
                }

                Vector3 position = entry.BasePosition;
                position.y += Mathf.Sin((time + entry.PhaseOffset) * entry.BobFrequency * Mathf.PI * 2f)
                              * entry.BobAmplitude;

                if (snap)
                {
                    float ahead = position.z - snapTo.z;
                    if (ahead > 0f && ahead < SnapDistance && Mathf.Abs(position.x - snapTo.x) < SnapLaneHalfWidth &&
                        Mathf.Abs(position.y - snapTo.y) < 0.6f)
                    {
                        float k = 1f - ahead / SnapDistance;
                        position = Vector3.Lerp(position, snapTo, k * k * 0.8f);
                    }
                }

                // One combined write instead of separate position and rotation writes.
                entry.Transform.SetPositionAndRotation(position, Quaternion.Euler(0f, entry.SpinAngle, 0f));

                _entries[i] = entry;
            }
        }
    }
}
