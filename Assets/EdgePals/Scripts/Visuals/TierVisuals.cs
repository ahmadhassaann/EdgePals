using EdgePals.Core;
using EdgePals.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdgePals.Visuals
{
    /// <summary>
    /// Applies the visual differences between device tiers in the race scene:
    ///
    /// | Tier   | Shadows                        | Dust     | Landing shake |
    /// |--------|--------------------------------|----------|---------------|
    /// | Low    | blob shadows                   | half     | half          |
    /// | Medium | blob shadows                   | full     | full          |
    /// | High   | real-time soft sun shadow      | full     | full          |
    ///
    /// Watches the active quality level rather than only the tier service, so it also follows
    /// a tier switched from the debug overlay in a scene started without the Bootstrap.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TierVisuals : MonoBehaviour
    {
        [Tooltip("The sun. Casts real-time shadows on the High tier only.")]
        [SerializeField]
        private Light sunLight;

        [Tooltip("Blob shadows under the racers. Shown on Low and Medium, hidden on High.")]
        [SerializeField]
        private BlobShadow[] blobShadows = new BlobShadow[0];

        [Tooltip("Renderers that cast real-time shadows on the High tier (the pets).")]
        [SerializeField]
        private Renderer[] shadowCasters = new Renderer[0];

        [Tooltip("Dust puff emitters on the racers.")]
        [SerializeField]
        private DustPuffEmitter[] dustEmitters = new DustPuffEmitter[0];

        [Tooltip("The race camera, for tier-scaled landing shake.")]
        [SerializeField]
        private RaceCameraFollow cameraFollow;

        private int _appliedQualityLevel = -1;

        public DeviceTier CurrentTier { get; private set; } = DeviceTier.Medium;

        private void Update()
        {
            int level = QualitySettings.GetQualityLevel();
            if (level == _appliedQualityLevel)
            {
                return;
            }

            _appliedQualityLevel = level;
            Apply(DeviceTierService.TierFromActiveQualityLevel());
        }

        /// <summary>Applies one tier's visuals. Public so tooling can preview a tier.</summary>
        public void Apply(DeviceTier tier)
        {
            CurrentTier = tier;
            bool realShadows = tier == DeviceTier.High;

            if (sunLight != null)
            {
                sunLight.shadows = realShadows ? LightShadows.Soft : LightShadows.None;
            }

            for (int i = 0; i < blobShadows.Length; i++)
            {
                if (blobShadows[i] != null)
                {
                    blobShadows[i].gameObject.SetActive(!realShadows);
                }
            }

            ShadowCastingMode casting = realShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            for (int i = 0; i < shadowCasters.Length; i++)
            {
                if (shadowCasters[i] != null)
                {
                    shadowCasters[i].shadowCastingMode = casting;
                }
            }

            float effectScale = tier == DeviceTier.Low ? 0.5f : 1f;
            for (int i = 0; i < dustEmitters.Length; i++)
            {
                if (dustEmitters[i] != null)
                {
                    dustEmitters[i].AmountScale = effectScale;
                }
            }

            if (cameraFollow != null)
            {
                cameraFollow.ShakeScale = effectScale;
            }
        }
    }
}
