using EdgePals.Utilities;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace EdgePals.Core
{
    /// <summary>
    /// P16 adaptive quality. Watches the real frame time in 5-second windows. When a whole window
    /// averages slower than the target allows (more than 33 ms at a 30 FPS target, with 10% slack),
    /// it steps in, gently:
    ///   1. during play it only lowers the render scale, 0.1 at a time down to 0.7 - the picture
    ///      gets a little softer, nothing pops in or out;
    ///   2. if that is not enough, the tier drops one level (fewer fur shells, particles,
    ///      props), but only at the next scene load, never mid-gameplay.
    /// It never raises quality by itself (no see-sawing). Frames over 250 ms (scene loads, the
    /// app returning from the background) and scene loads themselves are ignored.
    /// Created by the bootstrap; lives for the whole session.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FrameRateGuard : MonoBehaviour
    {
        public const float WindowSeconds = 5f;
        public const float MinRenderScale = 0.7f;
        public const float RenderScaleStep = 0.1f;
        private const float Slack = 1.1f;
        private const float IgnoreFramesOverSeconds = 0.25f;

        private IDeviceTierService _tiers;
        private ISceneLoadService _loader;
        private float _windowTime;
        private int _windowFrames;
        private bool _demotePending;

        // The pipeline asset whose render scale was lowered, and its original value (restored on
        // a tier change, and in the editor on exit so the asset file is never left modified).
        private UniversalRenderPipelineAsset _scaledAsset;
        private float _originalScale;

        public static FrameRateGuard Instance { get; private set; }

        /// <summary>Times quality was lowered this session (render-scale steps and tier drops).</summary>
        public int Downgrades { get; private set; }

        /// <summary>The last full window's average frame time, in milliseconds.</summary>
        public float LastWindowMs { get; private set; }

        /// <summary>Current render scale of the active pipeline asset (1 when unknown).</summary>
        public static float CurrentRenderScale
        {
            get
            {
                var asset = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
                if (asset == null)
                {
                    asset = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
                }

                return asset != null ? asset.renderScale : 1f;
            }
        }

        public static FrameRateGuard Create(Transform host)
        {
            if (Instance != null)
            {
                return Instance;
            }

            var guard = host.gameObject.AddComponent<FrameRateGuard>();
            return guard;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            Application.quitting += RestoreRenderScale;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            Application.quitting -= RestoreRenderScale;
            if (_tiers != null)
            {
                _tiers.TierChanged -= HandleTierChanged;
            }
        }

        private void OnDestroy()
        {
            RestoreRenderScale();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (_tiers == null && ServiceLocator.TryGet(out _tiers))
            {
                _tiers.TierChanged += HandleTierChanged;
            }

            if (_loader == null)
            {
                ServiceLocator.TryGet(out _loader);
            }

            float dt = Time.unscaledDeltaTime;
            if (dt > IgnoreFramesOverSeconds || (_loader != null && _loader.IsLoading))
            {
                ResetWindow();
                return;
            }

            _windowTime += dt;
            _windowFrames++;
            if (_windowTime < WindowSeconds)
            {
                return;
            }

            LastWindowMs = _windowTime * 1000f / Mathf.Max(1, _windowFrames);
            float allowedMs = 1000f / Mathf.Max(1, FramePacer.CurrentTarget) * Slack;
            ResetWindow();
            if (LastWindowMs > Mathf.Max(allowedMs, 33.4f * Slack))
            {
                StepDown();
            }
        }

        private void ResetWindow()
        {
            _windowTime = 0f;
            _windowFrames = 0;
        }

        private void StepDown()
        {
            var asset = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (asset != null && asset.renderScale > MinRenderScale + 0.001f)
            {
                if (_scaledAsset != asset)
                {
                    RestoreRenderScale();
                    _scaledAsset = asset;
                    _originalScale = asset.renderScale;
                }

                asset.renderScale = Mathf.Max(MinRenderScale, asset.renderScale - RenderScaleStep);
                Downgrades++;
                GameLog.Info("Frame-rate guard: " + LastWindowMs.ToString("0.0") + " ms average over 5 s; render scale now " +
                             asset.renderScale.ToString("0.00") + ".");
                return;
            }

            if (!_demotePending && _tiers != null && _tiers.CurrentTier != DeviceTier.Low && _tiers.IsAutomatic)
            {
                _demotePending = true;
                GameLog.Info("Frame-rate guard: still slow at the lowest render scale; lowering the tier at the next scene change.");
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ResetWindow();
            if (_demotePending && _tiers != null)
            {
                _demotePending = false;
                if (_tiers.Demote())
                {
                    Downgrades++;
                }
            }
        }

        private void HandleTierChanged(DeviceTier tier)
        {
            // A new tier brings its own pipeline asset (and render scale); start fresh.
            RestoreRenderScale();
            FramePacer.Apply(SceneManager.GetActiveScene().name, tier);
        }

        private void RestoreRenderScale()
        {
            if (_scaledAsset != null)
            {
                _scaledAsset.renderScale = _originalScale;
                _scaledAsset = null;
            }
        }
    }
}
