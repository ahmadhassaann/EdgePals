using System.Collections.Generic;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Visuals
{
    /// <summary>One placed prop, in segment-local coordinates.</summary>
    public struct PropInstance
    {
        public PropEntry Entry;
        public Vector3 Position;
        public float Yaw;
        public float Scale;
    }

    /// <summary>
    /// Decides where props stand beside one track segment. Shared by the editor (baked props)
    /// and the runtime <see cref="PropScatterer"/>, so both use exactly the same rules:
    /// never on the lanes, never overlapping, always on the verge, always the same for the
    /// same seed. Allocation-free when given a pre-sized results list.
    /// </summary>
    public static class PropPlacer
    {
        /// <summary>
        /// Appends placements for one mode to <paramref name="results"/>, avoiding anything
        /// already in the list (so runtime props never land on baked ones).
        /// </summary>
        /// <param name="trackEdge">Distance from the track centre to the fence line.</param>
        public static void Generate(PropSet set, PropPlacementMode mode, int seed, float trackEdge,
            float segmentLength, List<PropInstance> results)
        {
            if (set == null || !set.HasAny(mode))
            {
                return;
            }

            IReadOnlyList<PropEntry> entries = set.Entries;
            float totalWeight = 0f;
            for (int i = 0; i < entries.Count; i++)
            {
                if (IsUsable(entries[i], mode))
                {
                    totalWeight += entries[i].weight;
                }
            }

            var random = new SeededRandom(seed);
            int count = mode == PropPlacementMode.BakedIntoSegment ? set.BakedPerSide * 2 : set.RuntimePerSegment;

            for (int n = 0; n < count; n++)
            {
                PropEntry entry = Pick(entries, mode, totalWeight, ref random);
                if (entry == null)
                {
                    continue;
                }

                // Baked props alternate sides so both verges fill evenly.
                float preferredSide = n % 2 == 0 ? -1f : 1f;

                for (int attempt = 0; attempt < set.PlacementAttempts; attempt++)
                {
                    float side = ResolveSide(entry.side, preferredSide, ref random);
                    float distance = random.Range(entry.minDistance, Mathf.Max(entry.minDistance, entry.maxDistance));
                    float z = random.Range(0.8f, segmentLength - 0.8f);
                    float x = side * (trackEdge + distance);

                    if (!IsFree(results, x, z, entry.clearance))
                    {
                        continue;
                    }

                    results.Add(new PropInstance
                    {
                        Entry = entry,
                        Position = new Vector3(x, WorldGround.Height(set.GroundProfile, x, z), z),
                        Yaw = entry.randomYaw ? random.Range(0f, 360f) : (side < 0f ? 90f : -90f),
                        Scale = random.Range(entry.scaleRange.x, Mathf.Max(entry.scaleRange.x, entry.scaleRange.y))
                    });
                    break;
                }
            }
        }

        private static bool IsUsable(PropEntry entry, PropPlacementMode mode)
        {
            return entry != null && entry.prefab != null && entry.placement == mode && entry.weight > 0f;
        }

        private static PropEntry Pick(IReadOnlyList<PropEntry> entries, PropPlacementMode mode, float totalWeight,
            ref SeededRandom random)
        {
            float roll = random.NextFloat() * totalWeight;
            PropEntry last = null;
            for (int i = 0; i < entries.Count; i++)
            {
                if (!IsUsable(entries[i], mode))
                {
                    continue;
                }

                last = entries[i];
                roll -= entries[i].weight;
                if (roll <= 0f)
                {
                    return entries[i];
                }
            }

            return last;
        }

        private static float ResolveSide(PropSide allowed, float preferred, ref SeededRandom random)
        {
            switch (allowed)
            {
                case PropSide.Left:
                    return -1f;
                case PropSide.Right:
                    return 1f;
                default:
                    return random.NextFloat() < 0.8f ? preferred : -preferred;
            }
        }

        private static bool IsFree(List<PropInstance> placed, float x, float z, float clearance)
        {
            for (int i = 0; i < placed.Count; i++)
            {
                PropInstance other = placed[i];
                float minimum = clearance + other.Entry.clearance;
                float dx = other.Position.x - x;
                float dz = other.Position.z - z;
                if (dx * dx + dz * dz < minimum * minimum)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
