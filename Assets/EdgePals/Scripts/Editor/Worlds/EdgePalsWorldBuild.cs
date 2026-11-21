using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.EditorTools.Visuals;
using EdgePals.Visuals;
using EdgePals.Worlds;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools.Worlds
{
    /// <summary>Shared inputs and helpers for the per-world generators (P07).</summary>
    internal sealed class WorldBuildContext
    {
        public TrackConfig Config;
        public TrackSegmentLibrary MeadowLibrary;
        public CollectibleDefinition Coin;
        public Material Solid;
        public Material Foliage;
        public Material Hills;

        public static WorldBuildContext Create(TrackConfig config, TrackSegmentLibrary meadowLibrary, CollectibleDefinition coin)
        {
            return new WorldBuildContext
            {
                Config = config,
                MeadowLibrary = meadowLibrary,
                Coin = coin,
                Solid = EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.VertexColorMaterial),
                Foliage = EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.FoliageMaterial),
                Hills = EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.HillsMaterial)
            };
        }

        /// <summary>A world palette, generated once; hand tuning in the inspector survives rebuilds.</summary>
        public static WorldPalette Palette(string path, System.Action<WorldPalette> setup)
        {
            var palette = AssetDatabase.LoadAssetAtPath<WorldPalette>(path);
            if (palette != null)
            {
                return palette;
            }

            palette = ScriptableObject.CreateInstance<WorldPalette>();
            setup(palette);
            AssetDatabase.CreateAsset(palette, path);
            return palette;
        }

        public static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }

            return asset;
        }

        /// <summary>A baked prop entry: which side, how far from the fence line, how much room it needs.</summary>
        public static PropEntry Baked(GameObject prefab, PropSide side, float weight, float min, float max, float clearance,
            bool foliage = false, bool randomYaw = true)
        {
            return new PropEntry
            {
                prefab = prefab, weight = weight, placement = PropPlacementMode.BakedIntoSegment, side = side,
                minDistance = min, maxDistance = max, clearance = clearance, scaleRange = new Vector2(0.85f, 1.2f),
                randomYaw = randomYaw, isFoliage = foliage
            };
        }

        /// <summary>A runtime hero prop (one per segment at most, each costs a draw).</summary>
        public static PropEntry Hero(GameObject prefab, PropSide side, float min, float max, float clearance)
        {
            return new PropEntry
            {
                prefab = prefab, weight = 1f, placement = PropPlacementMode.RuntimePooled, side = side,
                minDistance = min, maxDistance = max, clearance = clearance, scaleRange = Vector2.one, randomYaw = false
            };
        }

        /// <summary>The library asset for a world's segments.</summary>
        public static TrackSegmentLibrary Library(string path, List<SegmentEntry> entries)
        {
            var library = GetOrCreate<TrackSegmentLibrary>(path);
            library.SetSegments(entries);
            EditorUtility.SetDirty(library);
            return library;
        }

        /// <summary>Saves a dressing part only when it has geometry, so empty meshes cost no draw.</summary>
        public static void AddDressingPart(GameObject dressing, string partName, EdgePalsMeshBuilder builder, string world,
            string segmentName, Material material, bool shadows)
        {
            if (builder.VertexCount == 0)
            {
                return;
            }

            Mesh mesh = EdgePalsWorldPrefabs.Save(builder.ToMesh(segmentName + "_" + partName, EdgePalsWorldMeshes.Pad),
                world + "/" + segmentName + "_" + partName);
            EdgePalsWorldPrefabs.AddPart(dressing, partName, mesh, material, shadows);
        }
    }
}
