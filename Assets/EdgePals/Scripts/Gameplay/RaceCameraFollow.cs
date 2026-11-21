using EdgePals.Player;
using UnityEngine;

namespace EdgePals.Gameplay
{
    /// <summary>
    /// Chase camera for a race.
    ///
    /// Follows the racer forward rigidly but eases sideways, so a lane change reads as the
    /// pet moving across the screen rather than the whole world sliding. On top of that, all
    /// purely for feel: a gentle bank into lane changes, a field of view that widens with
    /// speed, and a tiny shake on landing (scaled down on low-end devices).
    ///
    /// No Cinemachine dependency, no per-frame allocation.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class RaceCameraFollow : MonoBehaviour
    {
        [Tooltip("The racer to follow.")]
        [SerializeField]
        private Transform target;

        [Tooltip("Offset from the racer, in metres. Z should be negative to sit behind.")]
        [SerializeField]
        private Vector3 offset = new Vector3(0f, 4.2f, -7.5f);

        [Tooltip("How far ahead of the racer the camera aims.")]
        [SerializeField]
        [Range(0f, 20f)]
        private float lookAheadDistance = 9f;

        [Tooltip("Seconds for the camera to catch up sideways. Higher is floatier.")]
        [SerializeField]
        [Range(0.02f, 0.5f)]
        private float horizontalSmoothing = 0.12f;

        [Header("Feel")]
        [Tooltip("Most the camera rolls into a lane change, in degrees.")]
        [SerializeField]
        [Range(0f, 8f)]
        private float maxBankDegrees = 2.5f;

        [Tooltip("Degrees of roll per metre/second of sideways camera movement.")]
        [SerializeField]
        [Range(0f, 2f)]
        private float bankPerSidewaysSpeed = 0.35f;

        [Tooltip("Field of view at or below Slow Speed.")]
        [SerializeField]
        [Range(40f, 80f)]
        private float slowFieldOfView = 60f;

        [Tooltip("Field of view at or above Fast Speed.")]
        [SerializeField]
        [Range(40f, 90f)]
        private float fastFieldOfView = 66f;

        [Tooltip("Forward speed (m/s) at which the field of view starts widening.")]
        [SerializeField]
        [Range(0f, 20f)]
        private float slowSpeed = 9f;

        [Tooltip("Forward speed (m/s) at which the field of view is widest.")]
        [SerializeField]
        [Range(1f, 30f)]
        private float fastSpeed = 13f;

        [Tooltip("Seconds for the field of view to follow a speed change.")]
        [SerializeField]
        [Range(0.05f, 2f)]
        private float fieldOfViewSmoothing = 0.5f;

        [Tooltip("Vertical shake in metres on a hard landing. Scaled by device tier.")]
        [SerializeField]
        [Range(0f, 0.3f)]
        private float landingShakeAmplitude = 0.07f;

        [Tooltip("Seconds the landing shake lasts.")]
        [SerializeField]
        [Range(0.05f, 0.5f)]
        private float landingShakeDuration = 0.18f;

        private Camera _camera;
        private JumpController _jump;
        private float _horizontalVelocity;
        private float _fieldOfViewVelocity;
        private float _lastTargetZ;
        private float _smoothedSpeed;
        private float _shakeTimer;
        private float _shakeStrength;
        private float _punchApplied;

        /// <summary>Multiplier on the landing shake, set per device tier. 0 disables it.</summary>
        public float ShakeScale { get; set; } = 1f;

        /// <summary>Extra degrees of field of view, e.g. the Zoomies kick (P05). Smoothed like the speed FOV.</summary>
        public float FovBoost { get; set; }

        /// <summary>
        /// P15 Reduce Motion (Settings): no landing shake, no lane-change roll and no punch. The
        /// camera still follows the pet, just calmly.
        /// </summary>
        public bool ReduceMotion { get; set; }

        private float _punch;
        private const float PunchSeconds = 0.35f;
        private float _punchTimer;

        /// <summary>
        /// P15 juice: a quick lens "punch" (the view widens then settles) - a power-up starting.
        /// Strength is in degrees of field of view. Ignored with Reduce Motion.
        /// </summary>
        public void Punch(float degrees)
        {
            if (ReduceMotion)
            {
                return;
            }

            _punch = degrees * ShakeScale;
            _punchTimer = PunchSeconds;
        }

        public void SetTarget(Transform racerTransform)
        {
            UnbindTarget();
            target = racerTransform;
            BindTarget();
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void OnEnable()
        {
            BindTarget();
        }

        private void OnDisable()
        {
            UnbindTarget();
        }

        private void BindTarget()
        {
            if (target == null)
            {
                return;
            }

            _lastTargetZ = target.position.z;
            _jump = target.GetComponent<JumpController>();
            if (_jump != null)
            {
                _jump.Landed += HandleLanded;
            }
        }

        private void UnbindTarget()
        {
            if (_jump != null)
            {
                _jump.Landed -= HandleLanded;
                _jump = null;
            }
        }

        private void HandleLanded(float impactSpeed)
        {
            _shakeStrength = ReduceMotion ? 0f : Mathf.Clamp01(impactSpeed / 8f) * landingShakeAmplitude * ShakeScale;
            _shakeTimer = landingShakeDuration;
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            Vector3 targetPosition = target.position;

            // Forward and vertical follow are rigid: the sense of speed should never wobble.
            float x = Mathf.SmoothDamp(
                transform.position.x,
                targetPosition.x + offset.x,
                ref _horizontalVelocity,
                horizontalSmoothing);

            float shake = 0f;
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= deltaTime;
                float fade = Mathf.Clamp01(_shakeTimer / landingShakeDuration);
                shake = Mathf.Sin(_shakeTimer * 70f) * _shakeStrength * fade;
            }

            transform.position = new Vector3(x, offset.y + shake, targetPosition.z + offset.z);

            Vector3 lookAt = new Vector3(
                targetPosition.x * 0.5f,
                offset.y * 0.35f,
                targetPosition.z + lookAheadDistance);

            float bank = ReduceMotion ? 0f : Mathf.Clamp(-_horizontalVelocity * bankPerSidewaysSpeed, -maxBankDegrees, maxBankDegrees);
            transform.rotation = Quaternion.LookRotation(lookAt - transform.position, Vector3.up) *
                                 Quaternion.Euler(0f, 0f, bank);

            UpdateFieldOfView(targetPosition.z, deltaTime);
        }

        private void UpdateFieldOfView(float targetZ, float deltaTime)
        {
            if (_camera == null || deltaTime <= 0f)
            {
                return;
            }

            float speed = Mathf.Max(0f, (targetZ - _lastTargetZ) / deltaTime);
            _lastTargetZ = targetZ;

            // Measured speed is noisy frame to frame; smooth it before it drives the lens.
            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, speed, 1f - Mathf.Exp(-deltaTime * 6f));

            float t = Mathf.InverseLerp(slowSpeed, fastSpeed, _smoothedSpeed);
            float wanted = Mathf.Lerp(slowFieldOfView, fastFieldOfView, t) + FovBoost;
            float fov = Mathf.SmoothDamp(_camera.fieldOfView - _punchApplied, wanted, ref _fieldOfViewVelocity, fieldOfViewSmoothing);

            // The punch sits on top of the smoothed lens, so it snaps out and eases back
            // without disturbing the speed-driven widening underneath.
            _punchApplied = 0f;
            if (_punchTimer > 0f)
            {
                _punchTimer -= deltaTime;
                float k = Mathf.Clamp01(_punchTimer / PunchSeconds);
                _punchApplied = _punch * Mathf.Sin(k * Mathf.PI * 0.5f) * k;
            }

            _camera.fieldOfView = fov + _punchApplied;
        }
    }
}
