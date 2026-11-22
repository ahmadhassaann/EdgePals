namespace EdgePals.Utilities
{
    /// <summary>
    /// Deterministic seed mixing for race randomness.
    ///
    /// All randomness in a race must come from seeded generators derived from the track's
    /// seed, so a race replays identically - for children learning a track, for the network
    /// layer (every phone builds the same race from one number), and for the Edge Computing
    /// experiments (identical workloads). Never use UnityEngine.Random in gameplay.
    ///
    /// Combine is a fixed integer hash (a variant of the 32-bit murmur finaliser), so the
    /// result is the same on every platform and every run, unlike string.GetHashCode.
    /// </summary>
    public static class SeedUtility
    {
        /// <summary>Mixes two values into a well-spread seed.</summary>
        public static int Combine(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 0x9E3779B1u;
                h ^= (uint)b + 0x7F4A7C15u + (h << 6) + (h >> 2);
                return (int)Mix(h);
            }
        }

        /// <summary>Mixes three values, e.g. track seed, system seed and racer slot.</summary>
        public static int Combine(int a, int b, int c)
        {
            return Combine(Combine(a, b), c);
        }

        /// <summary>
        /// FNV-1a hash of a string: the same on every machine and every run, unlike
        /// string.GetHashCode. Allocation-free. Used to seed per-segment scenery by prefab name.
        /// </summary>
        public static int StableHash(string text)
        {
            unchecked
            {
                uint hash = 2166136261;
                if (text != null)
                {
                    for (int i = 0; i < text.Length; i++)
                    {
                        hash = (hash ^ text[i]) * 16777619;
                    }
                }

                return (int)hash;
            }
        }

        private static uint Mix(uint h)
        {
            unchecked
            {
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return h;
            }
        }
    }
}
