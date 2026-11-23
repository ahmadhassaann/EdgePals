using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Gameplay;
using EdgePals.Visuals;
using Unity.Profiling;
using UnityEngine;

namespace EdgePals.Worlds
{
    /// <summary>
    /// Changes the world smoothly while the pets run (GAME_DESIGN.md section 6).
    ///
    /// The blend is a pure function of how far along the track the camera is: across a gateway
    /// segment it goes from 0 to 1 with a smoothstep (30 m, about 3 s at race speed), so it is
    /// frame-rate independent, identical on every run, and a restart simply snaps back.
    /// It drives the <see cref="PaletteApplier"/> (sky, fog, sun, ambient, rim, curve), sinks
    /// the old world's <see cref="WorldBackdrop"/> while raising the new one, and cross-fades
    /// each <see cref="WorldWeather"/>. Nothing is loaded or instantiated; nothing allocates.
    /// </summary>
    [DefaultExecutionOrder(120)]
    [DisallowMultipleComponent]
    public sealed class WorldBlender : MonoBehaviour
    {
        [Tooltip("Writes the palette to the shaders, the sun and the fog.")]
        [SerializeField]
        private PaletteApplier paletteApplier;

        [Tooltip("The race camera. Its distance along the track drives the blend.")]
        [SerializeField]
        private Transform cameraTransform;

        [Tooltip("Metres ahead of the camera that count as 'here' - roughly where the player's pet is.")]
        [SerializeField]
        [Range(0f, 20f)]
        private float lookAhead = 6f;

        [Tooltip("Each world's distant scenery in this scene.")]
        [SerializeField]
        private WorldBackdrop[] backdrops = new WorldBackdrop[0];

        [Tooltip("Each world's weather in this scene (usually children of the camera).")]
        [SerializeField]
        private WorldWeather[] weathers = new WorldWeather[0];

        /// <summary>Profiler marker, so tests and the Profiler can confirm a world change costs well under 2 ms.</summary>
        public static readonly ProfilerMarker BlendMarker = new ProfilerMarker(ProfilerCategory.Scripts, "EdgePals.WorldBlender");

        private RaceDirector _director;
        private IReadOnlyList<WorldTransition> _transitions;
        private IReadOnlyList<WorldTheme> _legWorlds;
        private bool _initialised;

        private WorldTheme _appliedFrom;
        private WorldTheme _appliedTo;
        private float _appliedT = -1f;
        private int _qualityLevel = -1;
        private float _tierScale = 1f;

        /// <summary>The world the camera is in, or the one it is entering past the gateway's middle.</summary>
        public WorldTheme CurrentWorld { get; private set; }

        /// <summary>0 outside gateways; inside one, how far the blend has gone.</summary>
        public float Blend { get; private set; }

        public void Configure(PaletteApplier applier, Transform cameraRoot, WorldBackdrop[] worldBackdrops, WorldWeather[] worldWeathers)
        {
            paletteApplier = applier;
            cameraTransform = cameraRoot;
            backdrops = worldBackdrops ?? new WorldBackdrop[0];
            weathers = worldWeathers ?? new WorldWeather[0];
        }

        private void LateUpdate()
        {
            using (BlendMarker.Auto())
            {
                Step();
            }
        }

        private void Step()
        {
            if (!_initialised && !TryInitialise())
            {
                return;
            }

            UpdateTierScale();

            float distance = cameraTransform.position.z + lookAhead;
            Evaluate(distance, out WorldTheme from, out WorldTheme to, out float t);
            Blend = t;
            CurrentWorld = t < 0.5f ? from : to;

            if (from == _appliedFrom && to == _appliedTo && Mathf.Abs(t - _appliedT) < 0.0005f)
            {
                return;
            }

            _appliedFrom = from;
            _appliedTo = to;
            _appliedT = t;
            Apply(from, to, t);
        }

        private bool TryInitialise()
        {
            if (cameraTransform == null)
            {
                return false;
            }

            if (_director == null && !ServiceLocator.TryGet(out _director))
            {
                return false;
            }

            TrackPlan plan = _director.Plan;
            if (plan == null)
            {
                return false;
            }

            _transitions = plan.WorldTransitions;
            _legWorlds = plan.LegWorlds;
            _initialised = true;
            return true;
        }

        /// <summary>Which two worlds are blended at a track distance, and how far. Outside gateways from == to.</summary>
        private void Evaluate(float distance, out WorldTheme from, out WorldTheme to, out float t)
        {
            WorldTheme current = _legWorlds.Count > 0 ? _legWorlds[0] : null;
            for (int i = 0; i < _transitions.Count; i++)
            {
                WorldTransition transition = _transitions[i];
                if (distance < transition.StartDistance)
                {
                    break;
                }

                if (distance < transition.EndDistance)
                {
                    float x = Mathf.InverseLerp(transition.StartDistance, transition.EndDistance, distance);
                    from = transition.From;
                    to = transition.To;
                    t = x * x * (3f - 2f * x);
                    return;
                }

                current = transition.To;
            }

            from = current;
            to = current;
            t = 0f;
        }

        private void Apply(WorldTheme from, WorldTheme to, float t)
        {
            if (paletteApplier != null && from != null && from.Palette != null)
            {
                if (from == to || to == null || to.Palette == null)
                {
                    paletteApplier.SetBlend(from.Palette, from.Palette, 0f);
                }
                else
                {
                    paletteApplier.SetBlend(from.Palette, to.Palette, t);
                }
            }

            for (int i = 0; i < backdrops.Length; i++)
            {
                if (backdrops[i] != null)
                {
                    backdrops[i].SetWeight(WeightOf(backdrops[i].World, from, to, t));
                }
            }

            ApplyWeather(from, to, t);
        }

        private void ApplyWeather(WorldTheme from, WorldTheme to, float t)
        {
            for (int i = 0; i < weathers.Length; i++)
            {
                if (weathers[i] != null)
                {
                    weathers[i].SetWeight(WeightOf(weathers[i].World, from, to, t), _tierScale);
                }
            }
        }

        private static float WeightOf(WorldTheme world, WorldTheme from, WorldTheme to, float t)
        {
            if (from == to)
            {
                return world == from ? 1f : 0f;
            }

            if (world == from)
            {
                return 1f - t;
            }

            return world == to ? t : 0f;
        }

        /// <summary>Weather is halved on the Low tier. The tier lookup allocates, so it runs only when the quality level changes.</summary>
        private void UpdateTierScale()
        {
            int level = QualitySettings.GetQualityLevel();
            if (level == _qualityLevel)
            {
                return;
            }

            _qualityLevel = level;
            _tierScale = DeviceTierService.TierFromActiveQualityLevel() == DeviceTier.Low ? 0.5f : 1f;
            if (_appliedFrom != null)
            {
                ApplyWeather(_appliedFrom, _appliedTo, _appliedT);
            }
        }
    }
}
