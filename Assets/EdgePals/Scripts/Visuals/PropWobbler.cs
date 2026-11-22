using UnityEngine;

namespace EdgePals.Visuals
{
    /// <summary>
    /// P15 juice: roadside props (flowers, mushrooms, bushes) give a bouncy wobble as the child's
    /// pet runs past them. The prop scatterer hands each pooled prop over as it is placed; one
    /// fixed ring of entries is walked per frame (no allocation, no per-prop Update). Off on the
    /// Low tier and with Reduce Motion.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PropWobbler : MonoBehaviour
    {
        [Tooltip("How far from the track centre (metres) a prop may be and still wobble.")]
        [SerializeField]
        [Range(2f, 15f)]
        private float maxSideDistance = 8f;

        [Tooltip("Seconds a wobble lasts.")]
        [SerializeField]
        [Range(0.2f, 1.5f)]
        private float wobbleSeconds = 0.6f;

        [Tooltip("Size of the squash-and-stretch, as a fraction of the prop's height.")]
        [SerializeField]
        [Range(0f, 0.4f)]
        private float wobbleAmount = 0.16f;

        private const int Capacity = 64;

        private struct Entry
        {
            public Transform Transform;
            public float Scale;
            public float Z;
            public float Timer;
            public bool Done;
        }

        private readonly Entry[] _entries = new Entry[Capacity];
        private int _next;
        private Transform _target;

        /// <summary>The pet whose passing sets props wobbling; null switches the effect off.</summary>
        public Transform Target
        {
            get => _target;
            set => _target = value;
        }

        /// <summary>Wobbles started this race (tests).</summary>
        public int WobbleCount { get; private set; }

        /// <summary>Called by the prop scatterer for each runtime prop it places.</summary>
        public void Track(Transform prop, float scale)
        {
            if (prop == null || Mathf.Abs(prop.position.x) > maxSideDistance)
            {
                return;
            }

            ref Entry slot = ref _entries[_next];
            if (slot.Transform != null && slot.Timer > 0f)
            {
                slot.Transform.localScale = Vector3.one * slot.Scale;
            }

            slot.Transform = prop;
            slot.Scale = scale;
            slot.Z = prop.position.z;
            slot.Timer = 0f;
            slot.Done = false;
            _next = (_next + 1) % Capacity;
        }

        private void LateUpdate()
        {
            if (_target == null)
            {
                return;
            }

            float z = _target.position.z;
            float dt = Time.deltaTime;
            for (int i = 0; i < Capacity; i++)
            {
                ref Entry e = ref _entries[i];
                if (e.Transform == null)
                {
                    continue;
                }

                if (!e.Done && z >= e.Z)
                {
                    e.Done = true;
                    e.Timer = wobbleSeconds;
                    WobbleCount++;
                }

                if (e.Timer <= 0f)
                {
                    continue;
                }

                e.Timer -= dt;
                float k = Mathf.Clamp01(e.Timer / wobbleSeconds);
                float wobble = Mathf.Sin((1f - k) * Mathf.PI * 4f) * wobbleAmount * k;
                float s = e.Scale;
                e.Transform.localScale = e.Timer > 0f
                    ? new Vector3(s * (1f - wobble * 0.5f), s * (1f + wobble), s * (1f - wobble * 0.5f))
                    : new Vector3(s, s, s);
            }
        }
    }
}
