using System;
using System.IO;
using System.Linq;
using Pharaoh.Core.Formats.Util;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// Reads scenarios and terrains from the original files. Both formats store a table of chunks,
    /// which come in sequence, some of them compressed.
    /// </summary>
    public static class ScenarioFile
    {
        private const int ChunkCount   = 300;
        private const int EntrySize    = 20;
        private const int TableSize    = ChunkCount * EntrySize;
        private const int HeaderSize   = 12;
        internal const int MissionSlots = 60;

        /// <summary>Where the table is, where its first chunk starts and which chunk is which.</summary>
        private record Layout(long TableAt, int FirstChunk, long FirstChunkAt, int Scenario, int Events, int Images, int Edges, int Terrain,
            int Random, int ViewColumn, int ViewRow);

        // In a .map, the header and the table itself are the first chunks.
        private static readonly Layout MapLayout =
            new(HeaderSize, 0, 0, Scenario: 14, Events: 16, Images: 4, Edges: 5, Terrain: 6,
                Random: 8, ViewColumn: 12, ViewRow: 13);

        private static Layout MissionLayout(long tableAt) =>
            new(tableAt, 7, tableAt + TableSize, Scenario: 75, Events: 136, Images: 7, Edges: 8, Terrain: 10,
                Random: 15, ViewColumn: 43, ViewRow: 44);

        /// <summary>Scenario of a standalone map (.map), or null if the file cannot be read.</summary>
        public static Scenario? LoadMap(string path)
        {
            using var stream = Open(path);
            return stream == null ? null : Load(stream, MapLayout);
        }

        /// <summary>Terrain of a standalone map (.map), or null if the file cannot be read.</summary>
        public static CityMap? LoadMapTerrain(string path)
        {
            using var stream = Open(path);
            return stream == null ? null : LoadTerrain(stream, MapLayout);
        }

        /// <summary>A chunk of a standalone map, already decompressed, or null if the file cannot be read.</summary>
        /// <summary>Version of a standalone map, which its header has after four letters. Zero if it cannot be read.</summary>
        internal static int VersionOf(string path)
        {
            using var stream = Open(path);
            return stream != null && Read(stream, 4, 4) is { } version ? BitConverter.ToInt32(version) : 0;
        }

        internal static byte[]? ReadMapChunk(string path, int chunk)
        {
            using var stream = Open(path);
            return stream == null ? null : ReadChunk(stream, MapLayout, chunk);
        }

        /// <summary>Scenarios of the missions (mission1.pak), by mission number. Empty if there is no file.</summary>
        public static Scenario?[] LoadCampaign(string path)
        {
            using var stream = Open(path);
            if (stream == null || Read(stream, 0, MissionSlots * 4) == null) return [];

            return Enumerable.Range(0, MissionSlots)
                .Select(mission => FindMission(stream, mission) is { } layout ? Load(stream, layout) : null).ToArray();
        }

        /// <summary>Terrain of a mission from mission1.pak, or null if it cannot be read.</summary>
        public static CityMap? LoadMissionTerrain(string path, int mission)
        {
            using var stream = Open(path);
            return stream != null && FindMission(stream, mission) is { } layout ? LoadTerrain(stream, layout) : null;
        }

        private static Layout? FindMission(Stream stream, int mission)
        {
            if (mission is < 0 or >= MissionSlots || Read(stream, mission * 4, 4) is not { } offset) return null;
            long at = BitConverter.ToUInt32(offset);
            return at == 0 ? null : MissionLayout(at + HeaderSize);
        }

        private static FileStream? Open(string path)
        {
            try { return File.OpenRead(path); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
        }

        private static Scenario? Load(Stream stream, Layout layout)
        {
            var scenario = ReadChunk(stream, layout, layout.Scenario);
            var events   = ReadChunk(stream, layout, layout.Events);
            return scenario == null || events == null ? null : Scenario.Parse(scenario, events);
        }

        private static CityMap? LoadTerrain(Stream stream, Layout layout)
        {
            if (Load(stream, layout) is not { } scenario
                || ReadChunk(stream, layout, layout.Images) is not { } images
                || ReadChunk(stream, layout, layout.Edges) is not { } edges
                || ReadChunk(stream, layout, layout.Terrain) is not { } terrain
                || ReadChunk(stream, layout, layout.Random) is not { } random
                || ReadChunk(stream, layout, layout.ViewColumn) is not { Length: 4 } viewColumn
                || ReadChunk(stream, layout, layout.ViewRow) is not { Length: 4 } viewRow) return null;
            return CityMap.Create(scenario.MapSize, scenario.Climate, images, edges, terrain, random,
                BitConverter.ToInt32(viewColumn), BitConverter.ToInt32(viewRow));
        }

        private static byte[]? ReadChunk(Stream stream, Layout layout, int wanted)
        {
            if (Read(stream, layout.TableAt, TableSize) is not { } table) return null;

            long at = layout.FirstChunkAt;
            for (int i = layout.FirstChunk; ; i++)
            {
                long size = SizeOf(table, i);
                if (IsCompressed(table, i))
                {
                    if (Read(stream, at, 4) is not { } length) return null;
                    at += 4;
                    size = BitConverter.ToUInt32(length);
                }
                if (i == wanted)
                {
                    var data = Read(stream, at, size);
                    return data == null || !IsCompressed(table, i) ? data : Implode.Decompress(data, (int)SizeOf(table, i));
                }
                at += size;
            }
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
