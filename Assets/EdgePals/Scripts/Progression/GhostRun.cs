using System;
using System.IO;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Progression
{
    /// <summary>
    /// The Endless personal-best run as compact samples (P12): distance and lane four times a
    /// second, up to 10 minutes (about 12 KB). Kept in its own file, never in the main save,
    /// so a large or broken ghost can never harm progress.
    /// </summary>
    public sealed class GhostRun
    {
        public const float Interval = 0.25f;
        public const int MaxSamples = 2400;
        private const int Magic = 0x45504748; // "EPGH"
        private const int Version = 1;

        private readonly float[] _distances = new float[MaxSamples];
        private readonly byte[] _lanes = new byte[MaxSamples];

        public int Count { get; private set; }

        public float Duration => Count * Interval;

        public static string FilePath => Path.Combine(Application.persistentDataPath, "edgepals_endless_ghost.dat");

        public void Clear()
        {
            Count = 0;
        }

        /// <summary>Adds the next sample (one every <see cref="Interval"/> seconds). No allocation.</summary>
        public void Add(float distance, int lane)
        {
            if (Count >= MaxSamples)
            {
                return;
            }

            _distances[Count] = distance;
            _lanes[Count] = (byte)Mathf.Clamp(lane, 0, 255);
            Count++;
        }

        /// <summary>Where the ghost was at race time <paramref name="seconds"/> (holds the last sample at the end).</summary>
        public void Sample(float seconds, out float distance, out int lane)
        {
            if (Count == 0)
            {
                distance = 0f;
                lane = 1;
                return;
            }

            float position = Mathf.Max(0f, seconds / Interval);
            int index = Mathf.Min(Count - 1, (int)position);
            int next = Mathf.Min(Count - 1, index + 1);
            float t = Mathf.Clamp01(position - index);
            distance = Mathf.Lerp(_distances[index], _distances[next], t);
            lane = t < 0.5f ? _lanes[index] : _lanes[next];
        }

        public bool Save(string path)
        {
            try
            {
                string temp = path + ".tmp";
                using (var writer = new BinaryWriter(File.Open(temp, FileMode.Create)))
                {
                    writer.Write(Magic);
                    writer.Write(Version);
                    writer.Write(Count);
                    for (int i = 0; i < Count; i++)
                    {
                        writer.Write(_distances[i]);
                        writer.Write(_lanes[i]);
                    }
                }

                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                File.Move(temp, path);
                return true;
            }
            catch (Exception exception)
            {
                GameLog.Warning("Could not save the Endless ghost: " + exception.Message);
                return false;
            }
        }

        /// <summary>Loads a ghost; false (and empty) when missing or unreadable - the race just has no ghost.</summary>
        public bool Load(string path)
        {
            Count = 0;
            if (!File.Exists(path))
            {
                return false;
            }

            try
            {
                using (var reader = new BinaryReader(File.OpenRead(path)))
                {
                    if (reader.ReadInt32() != Magic || reader.ReadInt32() != Version)
                    {
                        return false;
                    }

                    int count = Mathf.Clamp(reader.ReadInt32(), 0, MaxSamples);
                    for (int i = 0; i < count; i++)
                    {
                        _distances[i] = reader.ReadSingle();
                        _lanes[i] = reader.ReadByte();
                    }

                    Count = count;
                    return true;
                }
            }
            catch (Exception exception)
            {
                GameLog.Warning("Endless ghost unreadable, ignored: " + exception.Message);
                Count = 0;
                return false;
            }
        }
    }
}
