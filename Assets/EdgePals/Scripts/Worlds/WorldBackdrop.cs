using UnityEngine;

namespace EdgePals.Worlds
{
    /// <summary>
    /// One world's distant scenery (hills, cliffs, waterfalls). During a world change the
    /// <see cref="WorldBlender"/> sinks the old backdrop below the horizon while the new one
    /// rises, which reads as the landscape changing in the fog - with opaque materials and no
    /// cross-fade, so it costs nothing extra. Fully sunk backdrops are switched off.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldBackdrop : MonoBehaviour
    {
        [Tooltip("The world this scenery belongs to.")]
        [SerializeField]
        private WorldTheme world;

        [Tooltip("How far below its resting height the backdrop sinks when its world is not shown, in metres.")]
        [SerializeField]
        [Range(5f, 80f)]
        private float sinkDepth = 38f;

        private float _restY;
        private float _weight = -1f;
        private bool _captured;

        public WorldTheme World => world;

        public void Configure(WorldTheme backdropWorld)
        {
            world = backdropWorld;
        }

        private void Awake()
        {
            Capture();
        }

        private void Capture()
        {
            if (!_captured)
            {
                _restY = transform.localPosition.y;
                _captured = true;
            }
        }

        /// <summary>1 = fully shown, 0 = sunk and switched off.</summary>
        public void SetWeight(float weight)
        {
            Capture();
            if (Mathf.Approximately(weight, _weight))
            {
                return;
            }

            _weight = weight;
            bool visible = weight > 0.001f;
            if (gameObject.activeSelf != visible)
            {
                gameObject.SetActive(visible);
            }

            // Eased so the rise starts and settles gently.
            float eased = weight * weight * (3f - 2f * weight);
            Vector3 position = transform.localPosition;
            position.y = _restY - sinkDepth * (1f - eased);
            transform.localPosition = position;
        }
    }
}
