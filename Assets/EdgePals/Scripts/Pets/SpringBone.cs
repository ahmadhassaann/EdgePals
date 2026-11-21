using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Pets
{
    /// <summary>
    /// A bouncy bone: ears, tails, cheeks. The bone's tip follows its rest pose through a
    /// damped spring, so it lags behind motion, overshoots on landing and settles - purely
    /// visual, no physics engine, no colliders.
    ///
    /// Bones do not update themselves: <see cref="SpringBoneSystem"/> ticks every active one
    /// in a single LateUpdate, after all other animation has been applied.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SpringBone : MonoBehaviour
    {
        [Tooltip("Where the bone's tip is, in the bone's own space at rest. Its direction is the way the bone points.")]
        [SerializeField]
        private Vector3 tipOffset = new Vector3(0f, 0.2f, 0f);

        [Tooltip("How strongly the bone pulls back to its rest pose. Higher is snappier.")]
        [SerializeField]
        [Range(5f, 400f)]
        private float stiffness = 90f;

        [Tooltip("How quickly the wobble dies away.")]
        [SerializeField]
        [Range(0.5f, 30f)]
        private float damping = 7f;

        [Tooltip("Extra droop in metres/second squared. Floppy ears like a lot, perky ears a little.")]
        [SerializeField]
        [Range(0f, 30f)]
        private float gravity = 3f;

        [Tooltip("Furthest the bone may swing from its rest pose, in degrees.")]
        [SerializeField]
        [Range(5f, 90f)]
        private float maxAngle = 45f;

        [Tooltip("Tick when another animator (e.g. the tail wag) sets this bone's rotation every frame. " +
                 "The spring then follows that animated pose instead of a fixed rest pose.")]
        [SerializeField]
        private bool animatedRest;

        private Quaternion _restLocal;
        private Quaternion _animatedRest;
        private Quaternion _appliedLocal;
        private bool _hasApplied;
        private Vector3 _tip;
        private Vector3 _velocity;

        /// <summary>Extra world-space acceleration, e.g. wind on the ears during Zoomies (P05).</summary>
        public Vector3 ExternalForce { get; set; }
        private bool _hasTip;

        /// <summary>Called by the pet builder.</summary>
        public void Configure(Vector3 tip, float springStiffness, float springDamping, float droop, float limit, bool followAnimation)
        {
            tipOffset = tip;
            stiffness = springStiffness;
            damping = springDamping;
            gravity = droop;
            maxAngle = limit;
            animatedRest = followAnimation;
        }

        private void OnEnable()
        {
            _restLocal = transform.localRotation;
            _animatedRest = _restLocal;
            _hasApplied = false;
            _hasTip = false;
            SpringBoneSystem.Register(this);
        }

        private void OnDisable()
        {
            SpringBoneSystem.Unregister(this);
            transform.localRotation = _restLocal;
        }

        /// <summary>
        /// Advances the spring by <paramref name="steps"/> sub-steps of <paramref name="step"/>
        /// seconds. The rest pose is read once per frame, before this bone is moved.
        /// Called by <see cref="SpringBoneSystem"/> only.
        /// </summary>
        internal void Tick(float step, int steps)
        {
            Transform bone = transform;
            Transform parent = bone.parent;
            if (parent == null)
            {
                return;
            }

            Quaternion rest = _restLocal;
            if (animatedRest)
            {
                // Follow the animator's pose - but only if it actually wrote one this frame.
                // When nothing animates the bone (a pet standing still in a menu), its rotation is
                // still what this spring wrote last frame, and reading that back as the rest pose
                // would feed the spring its own output until it drifts away.
                Quaternion current = bone.localRotation;
                if (!_hasApplied || current != _appliedLocal)
                {
                    _animatedRest = current;
                }

                rest = _animatedRest;
            }
            Quaternion restWorld = parent.rotation * rest;
            Vector3 origin = bone.position;
            Vector3 restDirection = restWorld * tipOffset;
            Vector3 restTip = origin + restDirection;
            float length = restDirection.magnitude;

            // First frame, or a teleport (race restart): start at rest instead of whipping across.
            if (!_hasTip || (_tip - restTip).sqrMagnitude > 1f)
            {
                _tip = restTip;
                _velocity = Vector3.zero;
                _hasTip = true;
            }

            float decay = Mathf.Exp(-damping * step);
            for (int i = 0; i < steps; i++)
            {
                Vector3 acceleration = (restTip - _tip) * stiffness + Vector3.down * gravity + ExternalForce;
                _velocity += acceleration * step;
                _velocity *= decay;
                _tip += _velocity * step;
            }

            // Keep the bone its own length, and inside its swing limit.
            Vector3 direction = _tip - origin;
            if (direction.sqrMagnitude < 1e-8f)
            {
                direction = restDirection;
            }

            float angle = Vector3.Angle(restDirection, direction);
            if (angle > maxAngle)
            {
                direction = Vector3.Slerp(restDirection.normalized, direction.normalized, maxAngle / angle);
            }

            direction = direction.normalized * length;
            _tip = origin + direction;

            Quaternion result = Quaternion.FromToRotation(restDirection, direction) * restWorld;
            if (float.IsNaN(result.x) || float.IsNaN(_tip.x))
            {
                // Never let a bad frame reach the skinned mesh: start again from rest.
                _hasTip = false;
                result = restWorld;
            }

            bone.rotation = result;
            _appliedLocal = bone.localRotation;
            _hasApplied = true;
        }
    }

    /// <summary>
    /// Ticks every <see cref="SpringBone"/> from one LateUpdate over a flat list, late in the
    /// frame so springs react to everything else that moved. Created on first use.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public sealed class SpringBoneSystem : MonoBehaviour
    {
        private const float MaxStep = 1f / 30f;

        private static readonly List<SpringBone> Bones = new List<SpringBone>(32);
        private static SpringBoneSystem _instance;

        internal static void Register(SpringBone bone)
        {
            if (!Bones.Contains(bone))
            {
                Bones.Add(bone);
            }

            if (_instance == null && Application.isPlaying)
            {
                var host = new GameObject("[SpringBones]");
                DontDestroyOnLoad(host);
                _instance = host.AddComponent<SpringBoneSystem>();
            }
        }

        internal static void Unregister(SpringBone bone)
        {
            Bones.Remove(bone);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Bones.Clear();
            _instance = null;
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
            {
                return;
            }

            // Sub-step long frames so a hitch cannot make the spring explode.
            int steps = Mathf.CeilToInt(deltaTime / MaxStep);
            float step = deltaTime / steps;

            for (int i = Bones.Count - 1; i >= 0; i--)
            {
                SpringBone bone = Bones[i];
                if (bone == null)
                {
                    Bones.RemoveAt(i);
                    continue;
                }

                bone.Tick(step, steps);
            }
        }
    }
}
