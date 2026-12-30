using System;
using System.IO;
using Pharaoh.Core.GameData;
using static Pharaoh.Core.State.SavedCity;

namespace Pharaoh.Core.State
{
    /// <summary>New cities: those of the missions of the campaign, and those on a map of their own.</summary>
    public static class CityStart
    {
        private const int UsualDifficulty = 2;

        private const int FourthMission = 3, FifthMission = 4;
        // The message that opens each of these missions was shown.
        private const int FirstMessage = 14, SecondMessage = 16, ThirdMessage = 17, FourthMessage = 18;
        // What the original has at the start of the second mission.
        private static readonly int[] LessonsOfFirstMission  = [0, 1, 2, 3, 15];
        private static readonly int[] LessonsOfSecondMission = [0, 1, 2, 3, 4, 5, 15, 16];
        private static readonly int[] LessonsOfThirdMission  = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 15, 16, 17];
        private static readonly int[] DetailsOfThirdMission  = [4, 8];
        private static readonly int[] LessonsOfFourthMission = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 15, 16, 17, 18, 19];
        private static readonly int[] DetailsOfFourthMission = [4, 5, 8, 12, 13];

        // Days until the original shows the whole map again and puts the shoals of fish back on it.
        private const int MapRefresh = 131;
        /// <summary>The files before this version have other numbers for some images.</summary>
        private const int CurrentImages = 160;
        // In the scenario: which monuments have their images loaded (the ones asked for), and two later additions.
        private const int MonumentImagesAt = 996, AskedMonuments = 1, NewerFactsAt = 1122, NewerFactsSize = 110;

        // Which saved game chunk receives each chunk of a standalone map.
        private static readonly (int Map, int Save)[] MapChunks =
        [
            (4, Images), (5, Edges), (6, TerrainChunk), (7, 13), (8, RandomChunk), (12, ViewColumn), (13, ViewRow),
            (14, ScenarioChunk), (15, LandRecord.Fertility), (16, EventsChunk), (17, 141), (19, 143), (20, 144), (22, 53), (23, LandRecord.Quality),
        ];

        // Chunks that old versions lack: lists of 24-byte items that start with their number and -1.
        private static readonly (int Chunk, int FirstNumber)[] NumberedLists = [(177, 80), (178, 107), (179, 197), (180, 122)];

        /// <summary>Start of a mission from mission1.pak, or null if it cannot be read.</summary>
        public static SavedCity? OfMission(string campaignPath, int mission, int difficulty = UsualDifficulty, int savings = 0)
        {
            if (ReadMission(campaignPath, mission) is not { } file) return null;
            file.Mission = mission;
            BitConverter.TryWriteBytes(file[KindOfGame], 0); // some of the missions still tell what they were drawn as
            if (From(file) is not { } city) return null;

            city.Family.Start(savings);
            city.StartWith(difficulty);
            city.Funds = MoneyOn(difficulty, city.Funds);
            if (city.Permissions.IsFirstMission) // the file comes with every lesson already given
            {
                Array.Clear(file[Lessons]);
                Array.Clear(file[LessonDetails]);
                file[Lessons][FirstMessage] = 1;
            }
            else if (city.Permissions.IsSecondMission)
            {
                Teach(LessonsOfFirstMission);
                file[Lessons][SecondMessage] = 1;
            }
            else if (city.Permissions.IsThirdMission)
            {
                Teach(LessonsOfSecondMission);
                file[Lessons][ThirdMessage] = 1;
            }
            else if (mission == FourthMission)
            {
                Teach(LessonsOfThirdMission);
                file[Lessons][FourthMessage] = 1;
                foreach (int detail in DetailsOfThirdMission) file[LessonDetails][detail] = 1;
            }
            else if (mission == FifthMission)
            {
                Teach(LessonsOfFourthMission);
                foreach (int detail in DetailsOfFourthMission) file[LessonDetails][detail] = 1;
            }
            return city;

            void Teach(int[] lessons)
            {
                Array.Clear(file[Lessons]);
                Array.Clear(file[LessonDetails]);
                foreach (int given in lessons)
                    if (Enum.IsDefined((Lesson)given)) city.Permissions.Give((Lesson)given);
                    else file[Lessons][given] = 1;
            }
        }

        /// <summary>
        /// Start of a standalone map, or null if it cannot be read. What the map lacks, such as prices, comes from
        /// the first campaign mission. It has no animals yet: whoever plays it has to give it its herds.
        /// </summary>
        internal static SavedCity? OfMap(string mapPath, string campaignPath, int difficulty = UsualDifficulty)
        {
            var file = ReadMission(campaignPath, 0) ?? SaveFile.Create();
            file.Mission = SaveFile.NoMission;
            BitConverter.TryWriteBytes(file[KindOfGame], MapOfItsOwn);
            Array.Clear(file[FigureStore.Records]);
            Array.Clear(file[BuildingStore.Records]);
            foreach (var (from, to) in MapChunks)
            {
                if (ScenarioFile.ReadMapChunk(mapPath, from) is not { } data || data.Length != file[to].Length) return null;
                data.CopyTo(file[to], 0);
            }
            EventItems.Renumber(file[EventsChunk], ScenarioFile.VersionOf(mapPath));
            if (ScenarioFile.VersionOf(mapPath) < CurrentImages) CityMap.Renumber(file[Images]);
            if (From(file) is not { } city) return null;

            city.Family.Start(savings: 0);
            city.StartWith(difficulty);
            city.Funds      = MoneyOn(difficulty, city.Scenario.Funds);
            city.Accounts.SetBalance(city.Funds);
            city.Population = 0;
            Array.Fill(file[Lessons], (byte)1); // the lessons are for the campaign
            city.Clock.Start(city.Scenario.StartYear);
            return city;
        }

        // A mission is a saved game, almost always from an earlier version.
        private static SaveFile? ReadMission(string path, int mission)
        {
            if (mission is < 0 or >= ScenarioFile.MissionSlots) return null;
            byte[] offset = new byte[4];
            try
            {
                using var stream = File.OpenRead(path);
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
            EventItems.Renumber(file[EventsChunk], old.Version);
            // The later missions still have the old numbers of the expansion, unlike the maps of the same version.
            CityMap.Renumber(file[Images], isOnlyExpansion: old.Version >= CurrentImages);
            if (old[175].Length == 0) new byte[] { 0, 0, 0, 0, 255, 0, 0, 0, 255, 255, 255, 255 }.CopyTo(file[175], 0);
            // The missions were packed with it running: with the shoals already there, the original would never finish.
            Array.Clear(file[MapRefresh]);
            // As the original does with files this old. Without it, it does not load the images of the monuments. The later ones say which they need.
            if (old.Version >= CurrentImages) return file;
            file[ScenarioChunk][MonumentImagesAt]     = AskedMonuments;
            file[ScenarioChunk][MonumentImagesAt + 1] = 0;
            Array.Clear(file[ScenarioChunk], NewerFactsAt, NewerFactsSize);
            return file;

            void WriteItem(int chunk, int item, int number)
            {
                BitConverter.TryWriteBytes(file[chunk].AsSpan(item * 24), number);
                BitConverter.TryWriteBytes(file[chunk].AsSpan(item * 24 + 4), -1);
            }
        }
    }
}
