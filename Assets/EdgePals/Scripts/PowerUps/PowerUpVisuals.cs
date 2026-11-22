using EdgePals.Core;
using EdgePals.Gameplay;
using EdgePals.Pets;
using UnityEngine;

namespace EdgePals.PowerUps
{
    /// <summary>
    /// What a pet's power-ups look like. Reads <see cref="PowerUpController.State"/> every frame
    /// and only switches pre-built objects on and off, so it never allocates:
    ///
    ///   - Bubble Shield: a soap bubble around the pet, blinking in its last two seconds.
    ///   - Paw Magnet: a golden arc circling the pet.
    ///   - Spring Paws / Super Hop: springs under the front paws while spring jumps remain.
    ///   - Zoomies / Cat Dash: a rainbow trail (not on Low tier) and ears blown back.
    ///   - Player only: speed lines and a field-of-view kick while boosting, and a warm tint on
    ///     every Paw Coin during Double Coins.
    ///
    /// Every state also has a shape, not just a colour (bubble, arc, springs, trail, lines).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PowerUpController))]
    public sealed class PowerUpVisuals : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Header("Shield")]
        [Tooltip("Sphere mesh for the Bubble Shield.")]
        [SerializeField]
        private Mesh shieldMesh;

        [Tooltip("EdgePals/Bubble material for the shield.")]
        [SerializeField]
        private Material shieldMaterial;

        [Tooltip("Shield diameter in metres.")]
        [SerializeField]
        [Range(0.5f, 3f)]
        private float shieldSize = 1.6f;

        [Header("Magnet")]
        [Tooltip("Arc mesh circling the pet during Paw Magnet.")]
        [SerializeField]
        private Mesh magnetMesh;

        [Tooltip("Material for the magnet arc.")]
        [SerializeField]
        private Material magnetMaterial;

        [Header("Springs")]
        [Tooltip("Coil mesh shown under each front paw while spring jumps remain.")]
        [SerializeField]
        private Mesh coilMesh;

        [Tooltip("Material for the coils.")]
        [SerializeField]
        private Material coilMaterial;

        [Header("Zoomies")]
        [Tooltip("EdgePals/Ribbon material for the rainbow trail. Leave empty for no trail.")]
        [SerializeField]
        private Material trailMaterial;

        [Tooltip("Rainbow colours along the trail, from the pet backwards.")]
        [SerializeField]
        private Gradient trailColors = new Gradient();

        [Tooltip("Backwards pull on the ears while boosting, in m/s².")]
        [SerializeField]
        [Range(0f, 30f)]
        private float earWind = 12f;

        [Header("Player camera")]
        [Tooltip("Mesh of streaks placed in front of the camera while the player boosts.")]
        [SerializeField]
        private Mesh speedLinesMesh;

        [Tooltip("EdgePals/Ribbon material with dashes for the speed lines.")]
        [SerializeField]
        private Material speedLinesMaterial;

        [Tooltip("Extra field of view while the player boosts, in degrees.")]
        [SerializeField]
        [Range(0f, 15f)]
        private float boostFovKick = 8f;

        [Tooltip("The Paw Coin material, tinted during Double Coins and restored afterwards.")]
        [SerializeField]
        private Material coinMaterial;

        [Tooltip("Coin colour during Double Coins.")]
        [SerializeField]
        private Color doubleCoinsTint = new Color(1f, 0.62f, 0.5f, 1f);

        private PowerUpController _powers;
        private GameObject _shield;
        private MeshRenderer _shieldRenderer;
        private Transform _magnet;
        private GameObject[] _coils;
        private Mesh _coilsMesh;
        private TrailRenderer _trail;
        private bool _trailWanted;
        private float _trailOffTimer;
        private SpringBone[] _ears;
        private bool _earsBlown;
        private GameObject _speedLines;
        private RaceCameraFollow _cameraFollow;
        private Color _coinRestColor;
        private bool _coinTinted;
        private bool _playerSetupDone;

        private void Awake()
        {
            _powers = GetComponent<PowerUpController>();

            _shield = CreatePart("PU_Shield", transform, shieldMesh, shieldMaterial, new Vector3(0f, 0.6f, 0f), Vector3.one * shieldSize);
            _shieldRenderer = _shield != null ? _shield.GetComponent<MeshRenderer>() : null;

            GameObject magnet = CreatePart("PU_Magnet", transform, magnetMesh, magnetMaterial, new Vector3(0f, 0.55f, 0f), Vector3.one);
            _magnet = magnet != null ? magnet.transform : null;

            _coils = new GameObject[1];
            _coils[0] = CreateCoils("Leg_FL", "Leg_FR");

            if (trailMaterial != null)
            {
                var trailObject = new GameObject("PU_Trail");
                trailObject.transform.SetParent(transform, false);
                trailObject.transform.localPosition = new Vector3(0f, 0.5f, -0.25f);
                _trail = trailObject.AddComponent<TrailRenderer>();
                _trail.sharedMaterial = trailMaterial;
                _trail.time = 0.35f;
                _trail.minVertexDistance = 0.4f;
                _trail.widthMultiplier = 0.55f;
                _trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.1f);
                _trail.colorGradient = trailColors;
                _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _trail.receiveShadows = false;
                _trail.emitting = false;
                _trail.enabled = false;
            }

            // Ears are the SpringBones whose bone is named Ear_*.
            SpringBone[] springs = GetComponentsInChildren<SpringBone>(true);
            int earCount = 0;
            for (int i = 0; i < springs.Length; i++)
            {
                if (springs[i].name.StartsWith("Ear"))
                {
                    earCount++;
                }
            }

            _ears = new SpringBone[earCount];
            for (int i = 0, e = 0; i < springs.Length; i++)
            {
                if (springs[i].name.StartsWith("Ear"))
                {
                    _ears[e++] = springs[i];
                }
            }
        }

        private void OnDisable()
        {
            RestoreCoins();
            if (_cameraFollow != null)
            {
                _cameraFollow.FovBoost = 0f;
            }

            if (_speedLines != null)
            {
                _speedLines.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            RestoreCoins();
            if (_coilsMesh != null)
            {
                Destroy(_coilsMesh);
            }

            if (_speedLines != null)
            {
                Destroy(_speedLines);
            }
        }

        private void LateUpdate()
        {
            PowerUpState state = _powers.State;
            float time = Time.time;

            if (_shield != null)
            {
                bool on = state.HasShield;
                if (_shield.activeSelf != on)
                {
                    _shield.SetActive(on);
                }

                if (on)
                {
                    float pulse = 1f + Mathf.Sin(time * 5f) * 0.03f;
                    _shield.transform.localScale = Vector3.one * (shieldSize * pulse);

                    // About to pop: blink, so the warning is a shape change, not a colour.
                    _shieldRenderer.enabled = state.ShieldRemaining > 2f || Mathf.Repeat(time * 6f, 1f) > 0.35f;
                }
            }

            if (_magnet != null)
            {
                bool on = state.MagnetRadius > 0f;
                if (_magnet.gameObject.activeSelf != on)
                {
                    _magnet.gameObject.SetActive(on);
                }

                if (on)
                {
                    _magnet.localRotation = Quaternion.Euler(0f, time * 240f, 0f);
                }
            }

            bool springs = state.SpringJumpsLeft > 0;
            for (int i = 0; i < _coils.Length; i++)
            {
                if (_coils[i] != null && _coils[i].activeSelf != springs)
                {
                    _coils[i].SetActive(springs);
                }
            }

            bool fast = state.IsObstacleImmune;
            if (_trail != null && fast != _trailWanted)
            {
                // The tier lookup allocates, so it runs only when the trail would switch.
                _trailWanted = fast;
                bool emit = fast && DeviceTierService.TierFromActiveQualityLevel() != DeviceTier.Low;
                if (emit && !_trail.enabled)
                {
                    _trail.Clear();
                    _trail.enabled = true;
                }

                _trail.emitting = emit;
                _trailOffTimer = _trail.time;
            }

            // An idle trail renderer still costs a draw: switch it off once its tail has faded.
            if (_trail != null && _trail.enabled && !_trail.emitting)
            {
                _trailOffTimer -= Time.deltaTime;
                if (_trailOffTimer <= 0f)
                {
                    _trail.enabled = false;
                }
            }

            if (_earsBlown != state.IsBoosting)
            {
                _earsBlown = state.IsBoosting;
                Vector3 wind = _earsBlown ? -transform.forward * earWind : Vector3.zero;
                for (int i = 0; i < _ears.Length; i++)
                {
                    _ears[i].ExternalForce = wind;
                }
            }

            if (_powers.IsPlayer)
            {
                UpdatePlayerEffects(state);
            }
        }

        private void UpdatePlayerEffects(PowerUpState state)
        {
            if (!_playerSetupDone)
            {
                SetUpPlayerCamera();
            }

            bool boosting = state.IsBoosting;
            if (_cameraFollow != null)
            {
                _cameraFollow.FovBoost = boosting ? boostFovKick : 0f;
            }

            if (_speedLines != null && _speedLines.activeSelf != boosting)
            {
                _speedLines.SetActive(boosting);
            }

            bool doubled = state.CoinMultiplier > 1f;
            if (coinMaterial != null && doubled != _coinTinted)
            {
                if (doubled)
                {
                    _coinRestColor = coinMaterial.GetColor(BaseColorId);
                    coinMaterial.SetColor(BaseColorId, doubleCoinsTint);
                    _coinTinted = true;
                }
                else
                {
                    RestoreCoins();
                }
            }
        }

        /// <summary>Once, on the player's first frame: the race camera, and speed lines parented to it.</summary>
        private void SetUpPlayerCamera()
        {
            _playerSetupDone = true;
            Camera camera = Camera.main;
            if (camera == null)
            {
                return;
            }

            _cameraFollow = camera.GetComponent<RaceCameraFollow>();
            _speedLines = CreatePart("PU_SpeedLines", camera.transform, speedLinesMesh, speedLinesMaterial,
                new Vector3(0f, 0f, 1.5f), Vector3.one);
        }

        /// <summary>The shared coin material is an asset: put its colour back whenever the tint ends.</summary>
        private void RestoreCoins()
        {
            if (_coinTinted && coinMaterial != null)
            {
                coinMaterial.SetColor(BaseColorId, _coinRestColor);
            }

            _coinTinted = false;
        }

        /// <summary>
        /// Springs under both front paws, merged once at load into a single mesh: one draw per pet
        /// instead of two (P06 budget, when every pet has Spring Paws at once).
        /// </summary>
        private GameObject CreateCoils(string leftLeg, string rightLeg)
        {
            Transform left = FindDeep(transform, leftLeg);
            Transform right = FindDeep(transform, rightLeg);
            if (left == null || right == null || coilMesh == null || coilMaterial == null)
            {
                return null;
            }

            var combine = new CombineInstance[2];
            for (int i = 0; i < 2; i++)
            {
                Vector3 foot = transform.InverseTransformPoint((i == 0 ? left : right).position);
                foot.y = 0.02f;
                combine[i] = new CombineInstance { mesh = coilMesh, transform = Matrix4x4.Translate(foot) };
            }

            _coilsMesh = new Mesh { name = "PU_PawCoils" };
            _coilsMesh.CombineMeshes(combine, true, true);
            _coilsMesh.bounds = new Bounds(_coilsMesh.bounds.center, _coilsMesh.bounds.size + coilMesh.bounds.size);
            return CreatePart("PU_PawCoils", transform, _coilsMesh, coilMaterial, Vector3.zero, Vector3.one);
        }

        private static GameObject CreatePart(string partName, Transform parent, Mesh mesh, Material material,
            Vector3 localPosition, Vector3 localScale)
        {
            if (mesh == null || material == null)
            {
                return null;
            }

            var part = new GameObject(partName);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            part.SetActive(false);
            return part;
        }

        private static Transform FindDeep(Transform root, string childName)
        {
            if (root.name == childName)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), childName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

#if UNITY_EDITOR
        public void EditorSetup(Mesh shield, Material shieldMat, Mesh magnet, Material magnetMat, Mesh coil, Material coilMat,
            Material trail, Gradient rainbow, Mesh speedLines, Material speedLinesMat, Material coins)
        {
            shieldMesh = shield;
            shieldMaterial = shieldMat;
            magnetMesh = magnet;
            magnetMaterial = magnetMat;
            coilMesh = coil;
            coilMaterial = coilMat;
            trailMaterial = trail;
            trailColors = rainbow;
            speedLinesMesh = speedLines;
            speedLinesMaterial = speedLinesMat;
            coinMaterial = coins;
        }
#endif
    }
}
