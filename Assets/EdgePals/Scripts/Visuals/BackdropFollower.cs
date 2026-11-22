using UnityEngine;

namespace EdgePals.Visuals
{
    /// <summary>
    /// Keeps distant scenery (hills, clouds) travelling with the camera along the track, so a
    /// handful of backdrop meshes cover a race of any length. A small parallax factor lets the
    /// backdrop drift slowly backwards, which reads as depth.
    /// </summary>
    [DefaultExecutionOrder(110)]
    [DisallowMultipleComponent]
    public sealed class BackdropFollower : MonoBehaviour
    {
        [Tooltip("Usually the race camera.")]
        [SerializeField]
        private Transform target;

        [Tooltip("1 = locked to the camera. Slightly below 1 makes the backdrop drift back slowly, " +
                 "like distant scenery. The drift wraps, so it never runs out.")]
        [SerializeField]
        [Range(0.8f, 1f)]
        private float followFactor = 0.97f;

        [Tooltip("Metres of drift after which the backdrop wraps back. Match the repeat length of the backdrop meshes.")]
        [SerializeField]
        [Range(10f, 400f)]
        private float wrapLength = 120f;

        private float _startTargetZ;
        private float _startZ;

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            CaptureStart();
        }

        private void Start()
        {
            CaptureStart();
        }

        private void CaptureStart()
        {
            if (target != null)
            {
                _startTargetZ = target.position.z;
                _startZ = transform.position.z;
            }
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            float travelled = target.position.z - _startTargetZ;
            float lag = Mathf.Repeat(travelled * (1f - followFactor), wrapLength);

            Vector3 position = transform.position;
            position.z = _startZ + travelled - lag;
            transform.position = position;
        }
    }
}
