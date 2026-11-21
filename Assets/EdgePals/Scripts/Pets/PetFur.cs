using EdgePals.Core;
using EdgePals.Player;
using UnityEngine;

namespace EdgePals.Pets
{
    /// <summary>
    /// The pet's fluffy fur. The fur is drawn by the EdgePals/FluffShell shader from shells
    /// pre-built into the pet's mesh, so a pet is always a single draw call; this component
    /// picks how many shells that mesh has for the current device tier, and feeds the shader
    /// the pet's motion so the fur trails behind it.
    ///
    /// | Tier   | Player shells | Rival shells |
    /// |--------|---------------|--------------|
    /// | Low    | 3             | 2            |
    /// | Medium | 6             | 3            |
    /// | High   | 12            | 6            |
    ///
    /// Rivals get fewer shells: they are further from the camera and three of them share the
    /// budget. Owns the pet's material instance, which <see cref="PetFace"/> also uses.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    [DisallowMultipleComponent]
    public sealed class PetFur : MonoBehaviour
    {
        private static readonly int FurMotionId = Shader.PropertyToID("_FurMotion");
        private static readonly int FurTintId = Shader.PropertyToID("_FurTint");

        [Tooltip("The pet's skinned renderer.")]
        [SerializeField]
        private SkinnedMeshRenderer furRenderer;

        [Tooltip("The same pet mesh with different shell counts, fewest first.")]
        [SerializeField]
        private Mesh[] shellMeshes = new Mesh[0];

        [Tooltip("Shell count of each mesh above, same order.")]
        [SerializeField]
        private int[] shellCounts = new int[0];

        [Tooltip("How far fur trails behind movement, per metre/second of speed.")]
        [SerializeField]
        [Range(0f, 0.2f)]
        private float motionDrag = 0.045f;

        [Tooltip("Seconds for the trailing to catch up with a change of speed.")]
        [SerializeField]
        [Range(0.02f, 1f)]
        private float motionSmoothing = 0.15f;

        private static readonly int[] PlayerShells = { 3, 6, 12 };
        private static readonly int[] RivalShells = { 2, 3, 6 };

        private RunnerController _runner;
        private Vector3 _lastPosition;
        private Vector3 _smoothedVelocity;
        private int _appliedQualityLevel = -1;

        /// <summary>This pet's own material instance.</summary>
        public Material Material { get; private set; }

        /// <summary>Wardrobe fur colour (P10): white = the pet's own colours.</summary>
        public void SetTint(Color tint)
        {
            if (Material == null && furRenderer != null)
            {
                Material = furRenderer.material;
            }

            if (Material != null)
            {
                Material.SetColor(FurTintId, tint);
            }
        }

        /// <summary>Shells currently drawn.</summary>
        public int CurrentShells { get; private set; }

        public void Configure(SkinnedMeshRenderer target, Mesh[] meshes, int[] counts)
        {
            furRenderer = target;
            shellMeshes = meshes;
            shellCounts = counts;
        }

        private void Awake()
        {
            _runner = GetComponent<RunnerController>();
            if (furRenderer != null)
            {
                // One instance per pet, made once, so each pet's face and fur motion are its own.
                Material = furRenderer.material;
            }

            _lastPosition = transform.position;
        }

        private void OnDestroy()
        {
            if (Material != null)
            {
                Destroy(Material);
            }
        }

        private void LateUpdate()
        {
            int level = QualitySettings.GetQualityLevel();
            if (level != _appliedQualityLevel)
            {
                _appliedQualityLevel = level;
                ApplyTier(DeviceTierService.TierFromActiveQualityLevel());
            }

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f || Material == null)
            {
                return;
            }

            Vector3 position = transform.position;
            Vector3 velocity = (position - _lastPosition) / deltaTime;
            _lastPosition = position;

            // A restart teleports the pet; ignore that frame rather than flinging the fur.
            if (velocity.sqrMagnitude > 900f)
            {
                velocity = _smoothedVelocity;
            }

            _smoothedVelocity = Vector3.Lerp(_smoothedVelocity, velocity, 1f - Mathf.Exp(-deltaTime / motionSmoothing));
            Vector3 trail = Vector3.ClampMagnitude(-_smoothedVelocity * motionDrag, 1f);
            Material.SetVector(FurMotionId, trail);
        }

        /// <summary>Swaps in the mesh with the right number of shells for this tier and role.</summary>
        public void ApplyTier(DeviceTier tier)
        {
            if (furRenderer == null || shellMeshes == null || shellMeshes.Length == 0)
            {
                return;
            }

            bool isPlayer = _runner == null || _runner.IsPlayerControlled;
            int wanted = (isPlayer ? PlayerShells : RivalShells)[(int)tier];

            // The mesh with the most shells that does not exceed the wanted count.
            int best = 0;
            for (int i = 0; i < shellMeshes.Length && i < shellCounts.Length; i++)
            {
                if (shellCounts[i] <= wanted && shellMeshes[i] != null)
                {
                    best = i;
                }
            }

            if (furRenderer.sharedMesh != shellMeshes[best])
            {
                furRenderer.sharedMesh = shellMeshes[best];
            }

            CurrentShells = shellCounts[best];
        }
    }
}
