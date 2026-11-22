using UnityEngine;

namespace EdgePals.Visuals
{
    /// <summary>
    /// Pushes a <see cref="WorldPalette"/> - or a blend between two - into the global shader
    /// properties every EdgePals shader reads, the sun light, the ambient light and the fog.
    ///
    /// Runs in edit mode too, so the scene view shows the real look, and re-applies whenever
    /// the palette asset is edited, so tweaking colours in the inspector updates the scene live.
    /// P06 drives <see cref="SetBlend"/> to cross-fade between worlds.
    ///
    /// Allocation-free: property ids are cached and only value types are touched.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class PaletteApplier : MonoBehaviour
    {
        private static readonly int SkyTopId = Shader.PropertyToID("_EP_SkyTop");
        private static readonly int SkyHorizonId = Shader.PropertyToID("_EP_SkyHorizon");
        private static readonly int SkyBottomId = Shader.PropertyToID("_EP_SkyBottom");
        private static readonly int FogColorId = Shader.PropertyToID("_EP_FogColor");
        private static readonly int FogParamsId = Shader.PropertyToID("_EP_FogParams");
        private static readonly int AmbientColorId = Shader.PropertyToID("_EP_AmbientColor");
        private static readonly int GroundTintId = Shader.PropertyToID("_EP_GroundTint");
        private static readonly int RimColorId = Shader.PropertyToID("_EP_RimColor");
        private static readonly int CurveStrengthId = Shader.PropertyToID("_EP_CurveStrength");
        private static readonly int CurveSideId = Shader.PropertyToID("_EP_CurveSide");
        private static readonly int PaletteAtlasId = Shader.PropertyToID("_EP_PaletteAtlas");

        [Tooltip("The world's look.")]
        [SerializeField]
        private WorldPalette palette;

        [Tooltip("Optional second palette to blend towards (used for world transitions).")]
        [SerializeField]
        private WorldPalette blendTarget;

        [Tooltip("0 shows the palette, 1 shows the blend target.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float blend;

        [Tooltip("The directional light that acts as the sun. Its colour, intensity and angle follow the palette.")]
        [SerializeField]
        private Light sunLight;

        [Tooltip("Camera whose background colour falls back to the horizon colour if the sky dome is missing.")]
        [SerializeField]
        private Camera targetCamera;

        private WorldPalette _subscribedPalette;
        private WorldPalette _subscribedTarget;

        public WorldPalette Palette => palette;

        /// <summary>Shows one palette, with no blend.</summary>
        public void SetPalette(WorldPalette newPalette)
        {
            palette = newPalette;
            blendTarget = null;
            blend = 0f;
            Resubscribe();
            Apply();
        }

        /// <summary>Shows a blend from <paramref name="from"/> to <paramref name="to"/>, t in 0..1.</summary>
        public void SetBlend(WorldPalette from, WorldPalette to, float t)
        {
            if (from != palette || to != blendTarget)
            {
                palette = from;
                blendTarget = to;
                Resubscribe();
            }

            blend = Mathf.Clamp01(t);
            Apply();
        }

        private void OnEnable()
        {
            Resubscribe();
            Apply();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnValidate()
        {
            if (isActiveAndEnabled)
            {
                Resubscribe();
                Apply();
            }
        }

        private void HandlePaletteChanged(WorldPalette changed)
        {
            Apply();
        }

        private void Resubscribe()
        {
            Unsubscribe();

            if (palette != null)
            {
                palette.Changed += HandlePaletteChanged;
                _subscribedPalette = palette;
            }

            if (blendTarget != null && blendTarget != palette)
            {
                blendTarget.Changed += HandlePaletteChanged;
                _subscribedTarget = blendTarget;
            }
        }

        private void Unsubscribe()
        {
            if (_subscribedPalette != null)
            {
                _subscribedPalette.Changed -= HandlePaletteChanged;
                _subscribedPalette = null;
            }

            if (_subscribedTarget != null)
            {
                _subscribedTarget.Changed -= HandlePaletteChanged;
                _subscribedTarget = null;
            }
        }

        /// <summary>Writes the current (possibly blended) palette everywhere it is used.</summary>
        public void Apply()
        {
            if (palette == null)
            {
                return;
            }

            WorldPalette b = blendTarget != null ? blendTarget : palette;
            float t = blendTarget != null ? blend : 0f;

            Color skyTop = Color.Lerp(palette.SkyTop, b.SkyTop, t);
            Color skyHorizon = Color.Lerp(palette.SkyHorizon, b.SkyHorizon, t);
            Color skyBottom = Color.Lerp(palette.SkyBottom, b.SkyBottom, t);
            Color fogColor = Color.Lerp(palette.FogColor, b.FogColor, t);
            float fogStart = Mathf.Lerp(palette.FogStart, b.FogStart, t);
            float fogEnd = Mathf.Lerp(palette.FogEnd, b.FogEnd, t);
            float fogMaximum = Mathf.Lerp(palette.FogMaximum, b.FogMaximum, t);
            Color ambient = Color.Lerp(palette.AmbientColor, b.AmbientColor, t);

            // Written as vectors in linear space: vectors are never colour-converted, so there is
            // no doubt about gamma versus linear (the project uses linear colour space).
            Shader.SetGlobalVector(SkyTopId, skyTop.linear);
            Shader.SetGlobalVector(SkyHorizonId, skyHorizon.linear);
            Shader.SetGlobalVector(SkyBottomId, skyBottom.linear);
            Shader.SetGlobalVector(FogColorId, fogColor.linear);
            Shader.SetGlobalVector(FogParamsId, new Vector4(fogStart, fogEnd, fogMaximum, 0f));
            Shader.SetGlobalVector(AmbientColorId, ambient.linear);
            Shader.SetGlobalVector(GroundTintId, Color.Lerp(palette.GroundTint, b.GroundTint, t).linear);
            Shader.SetGlobalVector(RimColorId, Color.Lerp(palette.RimColor, b.RimColor, t).linear);
            Shader.SetGlobalFloat(CurveStrengthId, Mathf.Lerp(palette.CurveStrength, b.CurveStrength, t));
            Shader.SetGlobalFloat(CurveSideId, Mathf.Lerp(palette.CurveSide, b.CurveSide, t));

            Texture2D atlas = t < 0.5f ? palette.PaletteAtlas : b.PaletteAtlas;
            Shader.SetGlobalTexture(PaletteAtlasId, atlas != null ? atlas : Texture2D.whiteTexture);

            if (sunLight != null)
            {
                sunLight.color = Color.Lerp(palette.SunColor, b.SunColor, t);
                sunLight.intensity = Mathf.Lerp(palette.SunIntensity, b.SunIntensity, t);
                sunLight.transform.rotation = Quaternion.Euler(
                    Mathf.Lerp(palette.SunElevation, b.SunElevation, t),
                    Mathf.LerpAngle(palette.SunAzimuth, b.SunAzimuth, t),
                    0f);
            }

            // Kept in step for anything not drawn by an EdgePals shader.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;

            if (targetCamera != null)
            {
                targetCamera.backgroundColor = skyHorizon;
            }
        }
    }
}
