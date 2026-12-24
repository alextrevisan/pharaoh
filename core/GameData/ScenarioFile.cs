using System;
using System.IO;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// Finds scenarios in the original files. Both formats store a table of chunks,
    /// which come in sequence; those of the scenario are not compressed.
    /// </summary>
    public static class ScenarioFile
    {
        private const int ChunkCount   = 300;
        private const int EntrySize    = 20;
        private const int TableSize    = ChunkCount * EntrySize;
        private const int HeaderSize   = 12;
        private const int MissionSlots = 60;

        /// <summary>Scenario of a standalone map (.map), or null if the file cannot be read.</summary>
        public static Scenario? LoadMap(string path)
        {
            using var stream = Open(path);
            if (stream == null) return null;
            // In a .map, the header and the table itself are the first chunks.
            return Load(stream, tableAt: HeaderSize, firstChunk: 0, firstChunkAt: 0, scenario: 14, events: 16);
        }

        /// <summary>Scenarios of the missions (mission1.pak), by mission number. Empty if there is no file.</summary>
        public static Scenario?[] LoadCampaign(string path)
        {
            using var stream = Open(path);
            if (stream == null || Read(stream, 0, MissionSlots * 4) is not { } offsets) return [];

            return Enumerable.Range(0, MissionSlots).Select(mission =>
            {
                long tableAt = (long)BitConverter.ToUInt32(offsets, mission * 4) + HeaderSize;
                return tableAt == HeaderSize ? null
                    : Load(stream, tableAt, firstChunk: 7, tableAt + TableSize, scenario: 75, events: 136);
            }).ToArray();
        }

        private static FileStream? Open(string path)
        {
            try { return File.OpenRead(path); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
        }

        private static Scenario? Load(Stream stream, long tableAt, int firstChunk, long firstChunkAt, int scenario, int events)
        {
            if (Read(stream, tableAt, TableSize) is not { } table) return null;
            var scenarioBytes = ReadChunk(stream, table, firstChunk, firstChunkAt, scenario);
            var eventBytes    = ReadChunk(stream, table, firstChunk, firstChunkAt, events);
            return scenarioBytes == null || eventBytes == null ? null : Scenario.Parse(scenarioBytes, eventBytes);
        }

        private static byte[]? ReadChunk(Stream stream, byte[] table, int first, long at, int wanted)
        {
            for (int i = first; i < wanted; i++)
            {
                if (!IsCompressed(table, i))
                {
                    at += SizeOf(table, i);
                    continue;
                }
                if (Read(stream, at, 4) is not { } length) return null;
                at += 4 + BitConverter.ToUInt32(length);
            }
            return IsCompressed(table, wanted) ? null : Read(stream, at, SizeOf(table, wanted));
        }

        private static bool IsCompressed(byte[] table, int index) => BitConverter.ToInt32(table, index * EntrySize) != 0;
        private static long SizeOf(byte[] table, int index) =>
            (long)BitConverter.ToUInt32(table, index * EntrySize + 8) * BitConverter.ToUInt32(table, index * EntrySize + 12);

        private static byte[]? Read(Stream stream, long at, long size)
        {
            if (at < 0 || size > stream.Length - at) return null;
            var data = new byte[size];
            stream.Position = at;
            stream.ReadExactly(data);
            return data;
        }
    }
}
