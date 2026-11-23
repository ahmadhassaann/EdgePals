using UnityEngine;

namespace EdgePals.Worlds
{
    /// <summary>
    /// A world's weather: camera-attached particle systems (petals, spray, snow...). The
    /// <see cref="WorldBlender"/> cross-fades worlds by scaling each system's emission rate, so
    /// the particles already in the air finish their life naturally. Rates are halved on the
    /// Low tier. Allocation-free: only emission-module values change.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldWeather : MonoBehaviour
    {
        [Tooltip("The world this weather belongs to.")]
        [SerializeField]
        private WorldTheme world;

        [Tooltip("The weather's particle systems. Their authored emission rate is the full-strength rate.")]
        [SerializeField]
        private ParticleSystem[] systems = new ParticleSystem[0];

        private float[] _fullRates;
        private ParticleSystemRenderer[] _renderers;
        private float _weight = -1f;
        private float _tierScale = 1f;
        private bool _waitingToHide;

        public WorldTheme World => world;

        public void Configure(WorldTheme weatherWorld, ParticleSystem[] particleSystems)
        {
            world = weatherWorld;
            systems = particleSystems ?? new ParticleSystem[0];
        }

        private void Awake()
        {
            _fullRates = new float[systems.Length];
            _renderers = new ParticleSystemRenderer[systems.Length];
            for (int i = 0; i < systems.Length; i++)
            {
                _fullRates[i] = systems[i] != null ? systems[i].emission.rateOverTimeMultiplier : 0f;
                _renderers[i] = systems[i] != null ? systems[i].GetComponent<ParticleSystemRenderer>() : null;
            }
        }

        /// <summary>
        /// A weather at zero strength switches its renderers off once its last particles have
        /// faded, so the scene can hold every world's weather and only the shown ones cost a draw.
        /// </summary>
        private void Update()
        {
            if (!_waitingToHide)
            {
                return;
            }

            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] != null && systems[i].particleCount > 0)
                {
                    return;
                }
            }

            SetRenderersEnabled(false);
            _waitingToHide = false;
        }

        private void SetRenderersEnabled(bool on)
        {
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null && _renderers[i].enabled != on)
                {
                    _renderers[i].enabled = on;
                }
            }
        }

        /// <summary>Weather strength, 0..1, and the tier's particle scale.</summary>
        public void SetWeight(float weight, float tierScale)
        {
            if (Mathf.Approximately(weight, _weight) && Mathf.Approximately(tierScale, _tierScale))
            {
                return;
            }

            _weight = weight;
            _tierScale = tierScale;
            _waitingToHide = weight <= 0f;
            if (weight > 0f)
            {
                SetRenderersEnabled(true);
            }

            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem system = systems[i];
                if (system == null)
                {
                    continue;
                }

                ParticleSystem.EmissionModule emission = system.emission;
                emission.rateOverTimeMultiplier = _fullRates[i] * weight * tierScale;
                if (weight > 0f && !system.isPlaying)
                {
                    system.Play();
                }
            }
        }
    }
}
