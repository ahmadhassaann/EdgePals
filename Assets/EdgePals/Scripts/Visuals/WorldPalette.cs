using System;
using UnityEngine;

namespace EdgePals.Visuals
{
    /// <summary>
    /// Every colour and atmosphere setting of one world: sky, fog, sun, ambient light, rim
    /// light, accents and the curved-world bend.
    ///
    /// All EdgePals shaders read these through global shader properties pushed by
    /// <see cref="PaletteApplier"/>, so a world's whole look - and later a smooth blend between
    /// two worlds - is one asset, not dozens of materials.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/World Palette", fileName = "Palette_World")]
    public sealed class WorldPalette : ScriptableObject
    {
        [Header("Sky")]
        [Tooltip("Colour straight overhead.")]
        [SerializeField]
        private Color skyTop = new Color(0.42f, 0.72f, 0.96f);

        [Tooltip("Colour at the horizon. Also the camera's fallback background.")]
        [SerializeField]
        private Color skyHorizon = new Color(0.80f, 0.93f, 0.98f);

        [Tooltip("Colour below the horizon, seen past the edges of the world. Keep it close to the " +
                 "distant ground colour so gaps at the horizon read as far-away grass.")]
        [SerializeField]
        private Color skyBottom = new Color(0.66f, 0.86f, 0.58f);

        [Header("Fog")]
        [Tooltip("Colour distant geometry fades into. Usually close to the horizon colour.")]
        [SerializeField]
        private Color fogColor = new Color(0.80f, 0.92f, 0.96f);

        [Tooltip("Distance in metres where fog starts.")]
        [SerializeField]
        [Range(0f, 200f)]
        private float fogStart = 45f;

        [Tooltip("Distance in metres where fog reaches its maximum. Keep at or below the camera far plane (140m).")]
        [SerializeField]
        [Range(1f, 300f)]
        private float fogEnd = 135f;

        [Tooltip("How opaque the fog gets at its end distance.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float fogMaximum = 0.95f;

        [Header("Sun")]
        [Tooltip("Sunlight colour.")]
        [SerializeField]
        private Color sunColor = new Color(1.00f, 0.96f, 0.88f);

        [Tooltip("Sunlight intensity.")]
        [SerializeField]
        [Range(0f, 3f)]
        private float sunIntensity = 1.05f;

        [Tooltip("Degrees above the horizon.")]
        [SerializeField]
        [Range(5f, 90f)]
        private float sunElevation = 50f;

        [Tooltip("Degrees around the vertical axis. 0 means light from behind the camera along the track.")]
        [SerializeField]
        [Range(-180f, 180f)]
        private float sunAzimuth = -30f;

        [Header("Ambient and rim")]
        [Tooltip("Ambient light on surfaces facing the sky. Also tints the shadowed side of everything.")]
        [SerializeField]
        private Color ambientColor = new Color(0.82f, 0.86f, 0.98f);

        [Tooltip("Ambient light bounced up from the ground onto surfaces facing down.")]
        [SerializeField]
        private Color groundTint = new Color(0.72f, 0.84f, 0.66f);

        [Tooltip("Colour of the soft glow on silhouettes.")]
        [SerializeField]
        private Color rimColor = new Color(1.00f, 0.97f, 0.90f);

        [Header("Accents")]
        [Tooltip("Signature colours of this world, for props, UI tints and effects.")]
        [SerializeField]
        private Color[] accents =
        {
            new Color(0.60f, 0.93f, 0.78f),
            new Color(1.00f, 0.84f, 0.25f),
            new Color(1.00f, 0.52f, 0.45f),
            new Color(0.78f, 0.70f, 0.95f)
        };

        [Header("Curved world")]
        [Tooltip("How fast the world bends down ahead, per metre squared. 0.0015 drops ~15m at 100m.")]
        [SerializeField]
        [Range(0f, 0.006f)]
        private float curveStrength = 0.0016f;

        [Tooltip("Sideways bend per metre squared. Small values give a gentle winding feel.")]
        [SerializeField]
        [Range(-0.003f, 0.003f)]
        private float curveSide = 0f;

        [Header("Textures")]
        [Tooltip("Optional gradient atlas shared by this world's props. Exposed globally as _EP_PaletteAtlas.")]
        [SerializeField]
        private Texture2D paletteAtlas;

        /// <summary>Raised when the asset is edited in the inspector, so the scene updates live.</summary>
        public event Action<WorldPalette> Changed;

        public Color SkyTop => skyTop;
        public Color SkyHorizon => skyHorizon;
        public Color SkyBottom => skyBottom;
        public Color FogColor => fogColor;
        public float FogStart => fogStart;
        public float FogEnd => Mathf.Max(fogStart + 1f, fogEnd);
        public float FogMaximum => fogMaximum;
        public Color SunColor => sunColor;
        public float SunIntensity => sunIntensity;
        public float SunElevation => sunElevation;
        public float SunAzimuth => sunAzimuth;
        public Color AmbientColor => ambientColor;
        public Color GroundTint => groundTint;
        public Color RimColor => rimColor;
        public float CurveStrength => curveStrength;
        public float CurveSide => curveSide;
        public Texture2D PaletteAtlas => paletteAtlas;

        public int AccentCount => accents != null ? accents.Length : 0;

        /// <summary>Accent colour by index, or white if there is none.</summary>
        public Color GetAccent(int index)
        {
            return accents != null && index >= 0 && index < accents.Length ? accents[index] : Color.white;
        }

        private void OnValidate()
        {
            Changed?.Invoke(this);
        }

#if UNITY_EDITOR
        /// <summary>Used by the world tooling (P06) to generate a palette. The class defaults are the meadow.</summary>
        public void EditorSetup(Color top, Color horizon, Color bottom, Color fog, float fogNear, float fogFar, float fogMax,
            Color sun, float sunPower, float elevation, float azimuth, Color ambient, Color ground, Color rim, Color[] accentColors,
            float curve)
        {
            skyTop = top;
            skyHorizon = horizon;
            skyBottom = bottom;
            fogColor = fog;
            fogStart = fogNear;
            fogEnd = fogFar;
            fogMaximum = fogMax;
            sunColor = sun;
            sunIntensity = sunPower;
            sunElevation = elevation;
            sunAzimuth = azimuth;
            ambientColor = ambient;
            groundTint = ground;
            rimColor = rim;
            accents = accentColors;
            curveStrength = curve;
        }
#endif
    }
}
