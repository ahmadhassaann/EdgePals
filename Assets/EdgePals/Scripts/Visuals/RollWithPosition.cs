using UnityEngine;

namespace EdgePals.Visuals
{
    /// <summary>
    /// Rolls a visual (a barrel, a snowball) as its obstacle drifts sideways: the angle is a
    /// pure function of the sideways position, so it never slides and needs no state.
    /// Runs after <see cref="EdgePals.Gameplay.MovingObstacle"/> has moved the root.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    public sealed class RollWithPosition : MonoBehaviour
    {
        [Tooltip("Rolling radius in metres: the visual turns once per 2*pi*radius of sideways travel.")]
        [SerializeField]
        [Min(0.05f)]
        private float radius = 0.6f;

        [Tooltip("Local axis the visual spins around (the barrel's long axis).")]
        [SerializeField]
        private Vector3 axis = Vector3.forward;

        private Quaternion _rest;

        private void Awake()
        {
            _rest = transform.localRotation;
        }

        private void LateUpdate()
        {
            float degrees = -transform.position.x / radius * Mathf.Rad2Deg;
            transform.localRotation = _rest * Quaternion.AngleAxis(degrees, axis);
        }

#if UNITY_EDITOR
        public void EditorSetup(float rollRadius, Vector3 rollAxis)
        {
            radius = rollRadius;
            axis = rollAxis;
        }
#endif
    }
}
