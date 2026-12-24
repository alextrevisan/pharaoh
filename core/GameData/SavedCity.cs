using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// A city being played, new or loaded. The state is the chunks of the saved game itself, so what this game
    /// does not know yet is still there when it is saved.
    /// </summary>
    public class SavedCity : ITreasury
    {
        public const int StepsPerDay = 51, DaysPerMonth = 16, MonthsPerYear = 12;

        private const int Images = 7, Edges = 8, TerrainChunk = 10, Random = 15, Figures = 21, CityData = 28, Buildings = 32;
        private const int Step = 34, Day = 35, Month = 36, Year = 37, ViewColumn = 43, ViewRow = 44;
        private const int ScenarioChunk = 75, Events = 136;

        // In the city data. The treasury appears twice.
        private const int FundsAt = 18916, FundsCopyAt = 30356, PopulationAt = 18940;

        // Which saved game chunk receives each chunk of a standalone map.
        private static readonly (int Map, int Save)[] MapChunks =
        [
            (4, Images), (5, Edges), (6, TerrainChunk), (7, 13), (8, Random), (12, ViewColumn), (13, ViewRow),
            (14, ScenarioChunk), (15, 135), (16, Events), (17, 141), (19, 143), (20, 144), (22, 53), (23, 170),
        ];

        // Chunks that old versions lack: lists of 24-byte items that start with their number and -1.
        private static readonly (int Chunk, int FirstNumber)[] NumberedLists = [(177, 80), (178, 107), (179, 197), (180, 122)];

        public SaveFile File { get; }
        public CityMap Map { get; }
        public Scenario Scenario { get; }

        private SavedCity(SaveFile file, CityMap map, Scenario scenario) => (File, Map, Scenario) = (file, map, scenario);

        public int Funds
        {
            get => Get(CityData, FundsAt);
            set
            {
                Set(CityData, FundsAt, value);
                Set(CityData, FundsCopyAt, value);
            }
        }

        public int Population
        {
            get => Get(CityData, PopulationAt);
            set => Set(CityData, PopulationAt, value);
        }

        /// <summary>From 0 to 11.</summary>
        public int CurrentMonth => Get(Month);
        /// <summary>Negative is BC; there is no year 0.</summary>
        public int CurrentYear  => Get(Year);
        public int CurrentDay   => Get(Day);
        public int CurrentStep  => Get(Step);

        /// <summary>Advances one step of the clock. Returns what turned: nothing, the day, the month or the year.</summary>
        public TimePassed AdvanceClock()
        {
            if (Next(Step, StepsPerDay)) return TimePassed.Step;
            if (Next(Day, DaysPerMonth)) return TimePassed.Day;
            if (Next(Month, MonthsPerYear)) return TimePassed.Month;
            Set(Year, 0, CurrentYear == -1 ? 1 : CurrentYear + 1);
            return TimePassed.Year;

            bool Next(int chunk, int length)
            {
                int value = Get(chunk) + 1;
                Set(chunk, 0, value < length ? value : 0);
                return value < length;
            }
        }

        /// <summary>Null if the file does not exist or is not a complete saved game.</summary>
        public static SavedCity? Load(string path) => Read(path, 0) is { } file ? From(file) : null;

        /// <summary>Start of a mission from mission1.pak, or null if it cannot be read.</summary>
        public static SavedCity? StartMission(string campaignPath, int mission)
        {
            if (ReadMission(campaignPath, mission) is not { } file) return null;
            file.Mission = mission;
            return From(file);
        }

        /// <summary>
        /// Start of a standalone map, or null if it cannot be read. What the map lacks, such as prices, comes from
        /// the first campaign mission.
        /// </summary>
        public static SavedCity? StartMap(string mapPath, string campaignPath)
        {
            var file = ReadMission(campaignPath, 0) ?? SaveFile.Create();
            Array.Clear(file[Figures]);
            Array.Clear(file[Buildings]);
            foreach (var (from, to) in MapChunks)
            {
                if (ScenarioFile.ReadMapChunk(mapPath, from) is not { } data || data.Length != file[to].Length) return null;
                data.CopyTo(file[to], 0);
            }
            if (From(file) is not { } city) return null;

            city.Funds      = city.Scenario.Funds;
            city.Population = 0;
            foreach (int part in new[] { Step, Day, Month }) city.Set(part, 0, 0);
            city.Set(Year, 0, city.Scenario.StartYear);
            return city;
        }

        public void Save(string path)
        {
            Map.CopyTo(File[Images], File[Edges], File[TerrainChunk]);
            using var stream = new MemoryStream();
            File.Write(stream);
            // Only once complete, so a failure does not ruin the previous file.
            System.IO.File.WriteAllBytes(path, stream.ToArray());
        }

        public static SavedCity? From(SaveFile file)
        {
            if (file[CityData].Length < FundsCopyAt + 4
                || new[] { Step, Day, Month, Year, ViewColumn, ViewRow }.Any(chunk => file[chunk].Length != 4)
                || Scenario.Parse(file[ScenarioChunk], file[Events]) is not { } scenario) return null;

            var map = CityMap.Create(scenario.MapSize, scenario.Climate, file[Images], file[Edges], file[TerrainChunk],
                file[Random], Number(file[ViewColumn], 0), Number(file[ViewRow], 0));
            return map == null ? null : new SavedCity(file, map, scenario);
        }

        // A mission is a saved game, almost always from an earlier version.
        private static SaveFile? ReadMission(string path, int mission)
        {
            if (mission is < 0 or >= ScenarioFile.MissionSlots) return null;
            byte[] offset = new byte[4];
            try
            {
                using var stream = System.IO.File.OpenRead(path);
                stream.Position = mission * 4;
                stream.ReadExactly(offset);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return null; }

            uint at = BitConverter.ToUInt32(offset);
            if (at == 0 || Read(path, at) is not { } old) return null;

            var file = SaveFile.Create();
            for (int i = 0; i < NumberedLists[0].Chunk; i++) file.CopyChunk(old, i);
            foreach (var (chunk, first) in NumberedLists)
                if (old[chunk].Length > 0) file.CopyChunk(old, chunk);
                else
                    for (int i = 0; i < file[chunk].Length / 24; i++) WriteItem(chunk, i, first + i);
            if (old[176].Length == 0)
                for (int i = 0; i < file[176].Length / 24; i++) WriteItem(176, i, 56 + Math.Max(0, i - 3));
            if (old[175].Length == 0) new byte[] { 0, 0, 0, 0, 255, 0, 0, 0, 255, 255, 255, 255 }.CopyTo(file[175], 0);
            return file;

            void WriteItem(int chunk, int item, int number)
            {
                BitConverter.TryWriteBytes(file[chunk].AsSpan(item * 24), number);
                BitConverter.TryWriteBytes(file[chunk].AsSpan(item * 24 + 4), -1);
            }
        }

        private static SaveFile? Read(string path, long at)
        {
            try
            {
                using var stream = System.IO.File.OpenRead(path);
                return SaveFile.Read(stream, at);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
        }

        private int Get(int chunk, int at = 0) => Number(File[chunk], at);
        private void Set(int chunk, int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(File[chunk].AsSpan(at), value);

        private static int Number(byte[] data, int at) => BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(at));
    }

    public enum TimePassed { Step, Day, Month, Year }
}
