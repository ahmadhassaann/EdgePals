using UnityEngine;

namespace EdgePals.PowerUps
{
    /// <summary>
    /// A floating, see-through bubble with its power-up's icon inside, so a child can see what
    /// they are steering towards. Pooled by the TrackStreamer.
    ///
    /// Every racer pops its own copy (one bit per racer). The bubble only disappears for the
    /// local player, so a rival never takes a bubble away from the child.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SphereCollider))]
    public sealed class PowerUpBubble : MonoBehaviour
    {
        [Tooltip("The bubble shell and icon, hidden once the player pops it.")]
        [SerializeField]
        private GameObject visualRoot;

        [Tooltip("Renders the power-up's icon mesh inside the bubble.")]
        [SerializeField]
        private MeshFilter iconFilter;

        [Tooltip("Renderer of the icon, given the power-up's icon material.")]
        [SerializeField]
        private MeshRenderer iconRenderer;

        [Tooltip("Gentle bob height in metres.")]
        [SerializeField]
        [Range(0f, 0.5f)]
        private float bobAmplitude = 0.15f;

        [Tooltip("How far the icon sways left and right, in degrees. Never a full spin: a flat icon " +
                 "seen edge-on cannot be read.")]
        [SerializeField]
        [Range(0f, 60f)]
        private float swayDegrees = 35f;

        private PowerUpDefinition _definition;
        private int _collectedMask;
        private Vector3 _restLocalPosition;
        private float _phase;

        public PowerUpDefinition Definition => _definition;

        /// <summary>Called by the streamer right after the bubble is taken from the pool.</summary>
        public void Configure(PowerUpDefinition definition)
        {
            _definition = definition;
            _collectedMask = 0;
            if (visualRoot != null)
            {
                visualRoot.SetActive(true);
                _restLocalPosition = visualRoot.transform.localPosition;
            }

            if (definition != null && iconFilter != null && definition.IconMesh != null)
            {
                iconFilter.sharedMesh = definition.IconMesh;
            }

            if (definition != null && iconRenderer != null && definition.IconMaterial != null)
            {
                iconRenderer.sharedMaterial = definition.IconMaterial;
            }

            _phase = transform.position.z * 0.37f;
        }

        private void Awake()
        {
            EdgePals.Core.PhysicsLayers.MakeTrackTrigger(gameObject);
            var sphere = GetComponent<SphereCollider>();
            sphere.isTrigger = true;
        }

        private void OnDisable()
        {
            _collectedMask = 0;
            _definition = null;
            if (visualRoot != null)
            {
                visualRoot.transform.localPosition = _restLocalPosition;
            }
        }

        private void Update()
        {
            if (visualRoot == null || !visualRoot.activeSelf)
            {
                return;
            }

            float time = Time.time;
            Transform visual = visualRoot.transform;
            visual.localPosition = _restLocalPosition + new Vector3(0f, Mathf.Sin(time * 2.2f + _phase) * bobAmplitude, 0f);
            if (iconFilter != null)
            {
                iconFilter.transform.localRotation = Quaternion.Euler(0f, Mathf.Sin(time * 1.7f + _phase) * swayDegrees, 0f);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_definition == null)
            {
                return;
            }

            var powers = other.GetComponentInParent<PowerUpController>();
            if (powers == null)
            {
                return;
            }

            int bit = powers.RacerBit;
            if ((_collectedMask & bit) != 0)
            {
                return;
            }

            _collectedMask |= bit;
            powers.Collect(_definition);

            if (powers.IsPlayer && visualRoot != null)
            {
                visualRoot.SetActive(false);
            }
        }
    }
}
