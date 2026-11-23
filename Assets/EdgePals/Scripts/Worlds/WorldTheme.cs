using System;
using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Visuals;
using UnityEngine;

namespace EdgePals.Worlds
{
    /// <summary>One obstacle kind's look in a world. The prefab keeps the original collider.</summary>
    [Serializable]
    public struct ObstacleSkin
    {
        [Tooltip("Which validated obstacle kind this re-skins.")]
        public ObstacleKind kind;

        [Tooltip("Full obstacle prefab: same root, collider and components as the default, different Visual child.")]
        public GameObject prefab;
    }

    /// <summary>One collectible kind's look in a world.</summary>
    [Serializable]
    public struct CollectibleSkin
    {
        [Tooltip("Which collectible this re-skins.")]
        public CollectibleKind kind;

        [Tooltip("Full collectible prefab with the same collider and components as the default.")]
        public GameObject prefab;
    }

    /// <summary>
    /// Everything that makes a world look and sound like itself. Gameplay never changes
    /// between worlds: segments come from this world's library but share the validated
    /// layouts, and skins only replace visuals. See GAME_DESIGN.md section 6.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/World Theme", fileName = "World_New")]
    public sealed class WorldTheme : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Stable id, e.g. 'meadow', 'river'. Sent with WorldChanged events. Never rename once shipped.")]
        [SerializeField]
        private string worldId = "world";

        [Tooltip("Localisation key for the world's name (P10).")]
        [SerializeField]
        private string nameKey = "world.name";

        [Tooltip("Name used until localisation exists.")]
        [SerializeField]
        private string displayName = "World";

        [Tooltip("World icon for the HUD and menus (P09/P10).")]
        [SerializeField]
        private Sprite icon;

        [Header("Look")]
        [Tooltip("Sky, fog, sun, ambient and curve.")]
        [SerializeField]
        private WorldPalette palette;

        [Tooltip("Roadside props. Baked ones are already in this world's segments; runtime ones are scattered as segments stream in.")]
        [SerializeField]
        private PropSet propSet;

        [Tooltip("Segments of this world. Same layouts as every other world, different scenery.")]
        [SerializeField]
        private TrackSegmentLibrary segmentLibrary;

        [Tooltip("Obstacle visuals in this world. Kinds not listed use the default obstacle prefab.")]
        [SerializeField]
        private List<ObstacleSkin> obstacleSkins = new List<ObstacleSkin>();

        [Tooltip("Collectible visuals in this world. Kinds not listed use the default prefab.")]
        [SerializeField]
        private List<CollectibleSkin> collectibleSkins = new List<CollectibleSkin>();

        [Tooltip("Distant scenery (hills, cliffs, waterfalls), placed in the race scene and raised or sunk by the WorldBlender.")]
        [SerializeField]
        private GameObject backdropPrefab;

        [Tooltip("Camera-attached weather (particle systems with a WorldWeather component).")]
        [SerializeField]
        private GameObject weatherPrefab;

        [Header("Signature moment")]
        [Tooltip("Optional set piece spawned once per leg on one segment (e.g. the waterfall curtain). Visual only.")]
        [SerializeField]
        private GameObject signaturePrefab;

        [Tooltip("Where in the leg the set piece appears, 0 = first segment, 1 = last.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float signatureLegPosition = 0.5f;

        [Header("Transitions")]
        [Tooltip("Gateway segments that lead INTO this world. One with a matching 'from' world wins; otherwise one with no 'from'.")]
        [SerializeField]
        private List<GatewayDefinition> entryGateways = new List<GatewayDefinition>();

        [Header("Audio (P13)")]
        [Tooltip("Music stem id cross-faded in for this world.")]
        [SerializeField]
        private string musicStemId = string.Empty;

        [Tooltip("Ambient loop id (birds, water...).")]
        [SerializeField]
        private string ambientSfxId = string.Empty;

        public string WorldId => worldId;
        public string NameKey => nameKey;
        public string DisplayName => displayName;
        public Sprite Icon => icon;
        public WorldPalette Palette => palette;
        public PropSet PropSet => propSet;
        public TrackSegmentLibrary SegmentLibrary => segmentLibrary;
        public IReadOnlyList<ObstacleSkin> ObstacleSkins => obstacleSkins;
        public IReadOnlyList<CollectibleSkin> CollectibleSkins => collectibleSkins;
        public GameObject BackdropPrefab => backdropPrefab;
        public GameObject WeatherPrefab => weatherPrefab;
        public GameObject SignaturePrefab => signaturePrefab;
        public float SignatureLegPosition => signatureLegPosition;
        public IReadOnlyList<GatewayDefinition> EntryGateways => entryGateways;
        public string MusicStemId => musicStemId;
        public string AmbientSfxId => ambientSfxId;

        /// <summary>This world's prefab for an obstacle kind, or <paramref name="fallback"/>.</summary>
        public GameObject GetObstaclePrefab(ObstacleKind kind, GameObject fallback)
        {
            for (int i = 0; i < obstacleSkins.Count; i++)
            {
                if (obstacleSkins[i].kind == kind && obstacleSkins[i].prefab != null)
                {
                    return obstacleSkins[i].prefab;
                }
            }

            return fallback;
        }

        /// <summary>This world's prefab for a collectible kind, or <paramref name="fallback"/>.</summary>
        public GameObject GetCollectiblePrefab(CollectibleKind kind, GameObject fallback)
        {
            for (int i = 0; i < collectibleSkins.Count; i++)
            {
                if (collectibleSkins[i].kind == kind && collectibleSkins[i].prefab != null)
                {
                    return collectibleSkins[i].prefab;
                }
            }

            return fallback;
        }

        /// <summary>The gateway leading from <paramref name="from"/> into this world, or null.</summary>
        public GatewayDefinition FindEntryGateway(WorldTheme from)
        {
            GatewayDefinition generic = null;
            for (int i = 0; i < entryGateways.Count; i++)
            {
                GatewayDefinition gateway = entryGateways[i];
                if (gateway == null || gateway.SegmentPrefab == null)
                {
                    continue;
                }

                if (gateway.FromWorld == from && from != null)
                {
                    return gateway;
                }

                if (gateway.FromWorld == null && generic == null)
                {
                    generic = gateway;
                }
            }

            return generic;
        }

#if UNITY_EDITOR
        public void EditorSetup(string id, string name, WorldPalette worldPalette, PropSet props, TrackSegmentLibrary library,
            List<ObstacleSkin> obstacles, GameObject backdrop, GameObject weather, GameObject signature,
            List<GatewayDefinition> gateways, string music, string ambient)
        {
            worldId = id;
            nameKey = "world." + id + ".name";
            displayName = name;
            palette = worldPalette;
            propSet = props;
            segmentLibrary = library;
            obstacleSkins = obstacles ?? new List<ObstacleSkin>();
            backdropPrefab = backdrop;
            weatherPrefab = weather;
            signaturePrefab = signature;
            entryGateways = gateways ?? new List<GatewayDefinition>();
            musicStemId = music;
            ambientSfxId = ambient;
        }
#endif
    }
}
