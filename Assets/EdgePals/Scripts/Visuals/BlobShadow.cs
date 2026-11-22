using UnityEngine;

namespace EdgePals.Visuals
{
    /// <summary>
    /// Keeps a soft round shadow quad on the ground under a racer, shrinking it while the racer
    /// is in the air. The cheap stand-in for real-time shadows on the Low and Medium tiers;
    /// <see cref="TierVisuals"/> switches it off on High.
    /// </summary>
    [DefaultExecutionOrder(90)]
    [DisallowMultipleComponent]
    public sealed class BlobShadow : MonoBehaviour
    {
        [Tooltip("The racer this shadow belongs to. Defaults to the parent.")]
        [SerializeField]
        private Transform racer;

        [Tooltip("Height of the track surface the shadow lies on.")]
        [SerializeField]
        private float groundHeight;

        [Tooltip("Shadow diameter in metres when the racer is on the ground.")]
        [SerializeField]
        [Range(0.2f, 3f)]
        private float groundedSize = 1.0f;

        [Tooltip("Shadow size, as a fraction of grounded size, at Fade Height.")]
        [SerializeField]
        [Range(0.1f, 1f)]
        private float airborneScale = 0.55f;

        [Tooltip("Racer height in metres at which the shadow reaches its smallest.")]
        [SerializeField]
        [Range(0.2f, 4f)]
        private float fadeHeight = 1.4f;

        private void Awake()
        {
            if (racer == null && transform.parent != null)
            {
                racer = transform.parent;
            }
        }

        private void LateUpdate()
        {
            if (racer == null)
            {
                return;
            }

            Vector3 racerPosition = racer.position;
            float height = Mathf.Max(0f, racerPosition.y - groundHeight);
            float scale = groundedSize * Mathf.Lerp(1f, airborneScale, Mathf.Clamp01(height / fadeHeight));

            transform.SetPositionAndRotation(
                new Vector3(racerPosition.x, groundHeight + 0.03f, racerPosition.z),
                Quaternion.identity);
            transform.localScale = new Vector3(scale, 1f, scale);
        }
    }
}
