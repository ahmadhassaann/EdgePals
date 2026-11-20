using System;
using System.Collections.Generic;
using System.IO;
using EdgePals.Race;

namespace EdgePals.Edge.Experiments
{
    /// <summary>
    /// A race's real event stream, saved compactly (P14 EXPERIMENT DATA) so every strategy can
    /// be run against the identical stream. 31 bytes an event: type, racer, race time,
    /// distance, lane, speed and the three generic values of <see cref="RaceEventData"/>.
    /// </summary>
    public static class RaceEventRecording
    {
        private const int Magic = 0x45504556; // "EPEV"
        private const int Version = 1;

        public static void Write(Stream stream, string label, IReadOnlyList<RaceEventData> events, int count = -1)
        {
            int n = count < 0 ? events.Count : Math.Min(count, events.Count);
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
            {
                writer.Write(Magic);
                writer.Write(Version);
                writer.Write(label ?? string.Empty);
                writer.Write(n);
                for (int i = 0; i < n; i++)
                {
                    RaceEventData e = events[i];
                    writer.Write((byte)e.Type);
                    writer.Write((sbyte)Math.Max(-128, Math.Min(127, e.RacerId)));
                    writer.Write(e.RaceTime);
                    writer.Write(e.Distance);
                    writer.Write((byte)Math.Max(0, Math.Min(255, e.Lane)));
                    writer.Write(e.Speed);
                    writer.Write(e.ValueA);
                    writer.Write(e.ValueB);
                    writer.Write(e.ValueF);
                }
            }
        }

        public static void Save(string path, string label, IReadOnlyList<RaceEventData> events, int count = -1)
        {
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            using (FileStream file = File.Create(path))
            {
                Write(file, label, events, count);
            }
        }

        /// <summary>Reads a recording; throws <see cref="InvalidDataException"/> if it is not one.</summary>
        public static List<RaceEventData> Read(byte[] bytes, out string label)
        {
            using (var reader = new BinaryReader(new MemoryStream(bytes)))
            {
                if (reader.ReadInt32() != Magic || reader.ReadInt32() != Version)
                {
                    throw new InvalidDataException("Not an EdgePals race event recording.");
                }

                label = reader.ReadString();
                int n = reader.ReadInt32();
                var events = new List<RaceEventData>(n);
                for (int i = 0; i < n; i++)
                {
                    var type = (RaceEventType)reader.ReadByte();
                    int racer = reader.ReadSByte();
                    float time = reader.ReadSingle();
                    float distance = reader.ReadSingle();
                    int lane = reader.ReadByte();
                    float speed = reader.ReadSingle();
                    int a = reader.ReadInt32();
                    int b = reader.ReadInt32();
                    float f = reader.ReadSingle();
                    events.Add(new RaceEventData(type, racer, time, distance, lane, speed, a, b, f));
                }

                return events;
            }
        }
    }
}
