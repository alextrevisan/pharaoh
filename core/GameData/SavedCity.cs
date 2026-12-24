using System;
using System.Buffers.Binary;
using System.IO;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// The city of a saved game. Reads and changes the chunks of the file itself, so what this game does not
    /// know yet is still there when it is saved.
    /// </summary>
    public class SavedCity
    {
        private const int CityData = 28, Month = 36, Year = 37;
        private const int ScenarioChunk = 75, Events = 136;
        private const int Images = 7, Edges = 8, TerrainChunk = 10, Random = 15, ViewColumn = 43, ViewRow = 44;

        // In the city data.
        private const int FundsAt = 18916, PopulationAt = 18940;

        public SaveFile File { get; }
        public CityMap Map { get; }
        public Scenario Scenario { get; }

        private SavedCity(SaveFile file, CityMap map, Scenario scenario) => (File, Map, Scenario) = (file, map, scenario);

        public int Funds        => Number(CityData, FundsAt);
        public int Population   => Number(CityData, PopulationAt);
        /// <summary>From 0 to 11.</summary>
        public int CurrentMonth => Number(Month, 0);
        public int CurrentYear  => Number(Year, 0);

        /// <summary>Null if the file does not exist or is not a complete saved game.</summary>
        public static SavedCity? Load(string path)
        {
            try
            {
                using var stream = System.IO.File.OpenRead(path);
                return SaveFile.Read(stream) is { } file ? From(file) : null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
        }

        public static SavedCity? From(SaveFile file)
        {
            if (file[CityData].Length < PopulationAt + 4 || file[Month].Length != 4 || file[Year].Length != 4
                || file[ViewColumn].Length != 4 || file[ViewRow].Length != 4
                || Scenario.Parse(file[ScenarioChunk], file[Events]) is not { } scenario) return null;

            var map = CityMap.Create(scenario.MapSize, scenario.Climate, file[Images], file[Edges], file[TerrainChunk],
                file[Random], BinaryPrimitives.ReadInt32LittleEndian(file[ViewColumn]), BinaryPrimitives.ReadInt32LittleEndian(file[ViewRow]));
            return map == null ? null : new SavedCity(file, map, scenario);
        }

        private int Number(int chunk, int at) => BinaryPrimitives.ReadInt32LittleEndian(File[chunk].AsSpan(at));
    }
}
