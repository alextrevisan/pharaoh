using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.State
{
    /// <summary>
    /// A city being played, new or loaded. The state is the chunks of the saved game itself, so what this game
    /// does not know yet is still there when it is saved.
    /// </summary>
    public class SavedCity : ITreasury
    {
        public const int StepsPerDay = 51, DaysPerMonth = 16, MonthsPerYear = 12;

        private const int Images = 7, Edges = 8, TerrainChunk = 10, BridgePieces = 14, Random = 15, FigureChunk = 21, CityData = 28, BuildingChunk = 32;
        private const int BuildingCount = 4000, FigureCount = 2000, RouteCount = 1000;
        private const int Step = 34, Day = 35, Month = 36, Year = 37, ViewColumn = 43, ViewRow = 44;
        private const int TotalDays = 38, TotalMonths = 39;
        private const int BuildingGrid = 9, FigureGrid = 12, RouteOwners = 22, Routes = 23, RouteSize = 500;
        private const int FigureSequence = 86, LastBuilding = 93, BuildingSequence = 117;
        // The companies, and how many there are: the last one, those of the city, and the last of the city.
        private const int Companies = 24, CompanyCount = 50;
        private static readonly int[] CompanyTotals = [25, 26, 27];
        private const int ScenarioChunk = 75, EventsChunk = 136, Lessons = 166, LessonDetails = 167, LessonCount = 26;
        // What the original has at the start of the second mission.
        private static readonly int[] LessonsOfFirstMission = [0, 1, 2, 3, 15];
        private static readonly int[] LessonsOfSecondMission = [0, 1, 2, 3, 4, 5, 15, 16];
        private static readonly int[] LessonsOfThirdMission  = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 15, 16, 17];
        private static readonly int[] DetailsOfThirdMission  = [4, 8];
        private static readonly int[] LessonsOfFourthMission = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 15, 16, 17, 18, 19];
        private static readonly int[] DetailsOfFourthMission = [4, 5, 8, 12, 13];
        private const int FourthMission = 3, FifthMission = 4;
        // The standing in the kingdom at the start, by the difficulty.
        private static readonly int[] FirstKingdom = [70, 60, 50, 50, 40];

        // Of the funds and of the help of Pharaoh, on each difficulty.
        private static readonly int[] MoneyPercents = [200, 100, 100, 100, 75];

        private const int DifficultyChunk = 174, LeastDifficultyAt = 37248, HighestDifficulty = 4;

        /// <summary>From the easiest level, 0, to the hardest, 4. It goes with the saved game.</summary>
        public int Difficulty
        {
            get => Math.Clamp(Get(DifficultyChunk, 0), 0, HighestDifficulty);
            private set => Set(DifficultyChunk, 0, Math.Clamp(value, 0, HighestDifficulty));
        }

        /// <summary>The easiest level that the mission had at any time, which is the one that counts in the end.</summary>
        public int LeastDifficulty { get => Get(CityData, LeastDifficultyAt); private set => Set(CityData, LeastDifficultyAt, value); }

        public void ChangeDifficulty(int level)
        {
            Difficulty      = level;
            LeastDifficulty = Math.Min(LeastDifficulty, Difficulty);
        }

        private void StartWith(int difficulty)
        {
            Difficulty      = difficulty;
            LeastDifficulty = Difficulty;
            Kingdom         = FirstKingdom[Difficulty];
        }

        internal static int MoneyOn(int difficulty, int usual) => usual * MoneyPercents[Math.Clamp(difficulty, 0, MoneyPercents.Length - 1)] / 100;
        private const int UsualDifficulty = 2;
        // The message that opens each of these missions was shown.
        private const int FirstMessage = 14, SecondMessage = 16, ThirdMessage = 17, FourthMessage = 18;
        private const int BookmarkChunk = 130;
        private const int StorageOrdersChunk = 113, EmpireCities = 142, Milestones = 81, HelpChunk = 106;
        private const int Fertility = 135, Growth = 144, Ruins = 168, Land = 170, RiverChunk = 147;
        // Days until the original shows the whole map again and puts the shoals of fish back on it.
        private const int MapRefresh = 131;
        /// <summary>The files before this version have other numbers for some images.</summary>
        private const int CurrentImages = 160;
        // In the scenario: which monuments have their images loaded (the ones asked for), and two later additions.
        private const int MonumentImagesAt = 996, AskedMonuments = 1, NewerFactsAt = 1122, NewerFactsSize = 110;
        private const int Traders = 94, NextTrader = 95, LastTrades = 139, TraderSize = 88, TraderCount = 100;

        // In the city data. The treasury appears twice.
        private const int FundsAt = 18916, CultureAt = 36004, ProsperityAt = 36008, MonumentAt = 36012, KingdomAt = 36016, PopulationAt = 18940;
        private const int HealthAt = 18928, MalariasAt = 37160, PlaguesAt = 37720, SlumsAt = 36963;
        private const int MostPeopleAt = 36980, IsLostAt = 37100;
        private const int RobberiesAt = 37176, StolenAt = 37180, RecentRobberiesAt = 36452, AllRobberiesAt = 36336;
        private const int ArrivalsAt = 28948, CapacityAt = 18956, RoomAt = 18960, GoldMinedAt = 36024, SphinxAt = 36114;
        // Each sector: workers needed and employed, houses found, buildings and priority.
        public const int Sectors = 9;
        private const int HighestWages = 100;
        private const int SectorsAt = 29956, SectorSize = 20, WorkforceAt = 29948, EmployedAt = 30156;
        // How many people there are of each age.
        public const int Ages = 100;
        private const int AgesAt = 28572, OldestArrival = 50;
        // The population at the end of each month. When the list is full it starts again.
        private const int HistoryAt = 18964, NextMonthAt = 28564, MonthsRecordedAt = 28568, MonthsOfHistory = 2400;
        // Of the lodges and of the wharves: how many worked last month, the food that they sent then and what they sent in this one.
        private const int LodgesAt = 37188, WharvesAt = 37200;

        // Which saved game chunk receives each chunk of a standalone map.
        private static readonly (int Map, int Save)[] MapChunks =
        [
            (4, Images), (5, Edges), (6, TerrainChunk), (7, 13), (8, Random), (12, ViewColumn), (13, ViewRow),
            (14, ScenarioChunk), (15, 135), (16, EventsChunk), (17, 141), (19, 143), (20, 144), (22, 53), (23, 170),
        ];

        // Chunks that old versions lack: lists of 24-byte items that start with their number and -1.
        private static readonly (int Chunk, int FirstNumber)[] NumberedLists = [(177, 80), (178, 107), (179, 197), (180, 122)];

        public SaveFile File { get; }
        public CityMap Map { get; }
        public Scenario Scenario { get; }
        /// <summary>The numbers of the monuments that may be seen: those that the scenario asks for, and those from missions before.</summary>
        public IEnumerable<int> MonumentsInView => Scenario.Monuments.Concat(Buildings().Where(b => b.InUse && b.Level == 0 && b.IsInherited).Select(b => RoyalTomb.OfType(b.Type)?.Number ?? 0).Where(number => number > 0));

        public Permissions Permissions { get; }
        public Accounts Accounts { get; }
        public Commerce Commerce { get; }
        /// <summary>The messages that came to the player.</summary>
        public MessageLog Messages => new(this);
        /// <summary>For how many steps more a god helps to build the monuments.</summary>
        internal int StepsOfHelp
        {
            get => BitConverter.ToInt32(File[HelpChunk]);
            set => BitConverter.TryWriteBytes(File[HelpChunk], value);
        }
        /// <summary>The luxuries made here and those of the cities we buy from.</summary>
        public int KindsOfLuxuries => Commerce.KindsOfLuxuries(Buildings().Any(b => b.Type == BuildingCatalog.Jeweler));
        public Family Family { get; }
        public BurialProvisions Provisions { get; }

        // No number above these is in use, so that a loop does not go through all the free places. They do not go down when the last
        // one is deleted, and are not saved. Only NewBuildings and NewFigure put a free place in use. They belong to this city and not to
        // its file: two cities from one SaveFile would not see the new records of each other.
        private int _highestBuilding = BuildingCount - 1, _highestFigure = FigureCount - 1;

        private SavedCity(SaveFile file, CityMap map, Scenario scenario)
        {
            (File, Map, Scenario) = (file, map, scenario);
            while (_highestBuilding > 0 && !Building(_highestBuilding).InUse) _highestBuilding--;
            while (_highestFigure > 0 && !Figure(_highestFigure).InUse) _highestFigure--;
            // Old versions do not have the lessons.
            Permissions = new Permissions(file[ScenarioChunk], file[Lessons] is { Length: > 0 } lessons ? lessons : new byte[LessonCount],
                file.Mission, file[LessonDetails], ResourcesOf(file[EmpireCities]));
            Accounts    = new Accounts(file[CityData]);
            Commerce    = new Commerce(file);
            Family      = new Family(this);
            Provisions  = new BurialProvisions(file[ScenarioChunk]);
        }

        /// <summary>A city on the same map with nothing and nobody of this one. Whoever walks there leaves no trace here.</summary>
        internal SavedCity Deserted() => new(SaveFile.Create(), Map, Scenario);

        /// <summary>What the player's city makes and what the others sell, or null if it is not in the list of cities.</summary>
        private CityResources? ResourcesOf(byte[] cities)
        {
            const int count = 200, kindAt = 24, end = 68, ours = 0, used = 1;
            int size = cities.Length / count; // the files of the missions have smaller items
            for (int at = 0; size >= end && at + size <= cities.Length; at += size)
                if (cities[at] == used && cities[at + kindAt] == ours)
                    return new CityResources(cities[(at + Commerce.MadeAt)..(at + Commerce.MadeAt + Commerce.MostMade)].Where(resource => resource != 0)
                        .Select(resource => (int)resource).ToHashSet(), resource => Commerce.CanBuy(resource));
            return null;
        }

        public int Funds
        {
            get => Get(CityData, FundsAt);
            set => Set(CityData, FundsAt, value);
        }

        public void Pay(int cost)
        {
            Funds -= cost;
            Accounts.Add(Entry.Construction, cost);
        }

        /// <summary>The ratings go from 0 to 100.</summary>
        public int Culture    { get => Get(CityData, CultureAt);    internal set => Set(CityData, CultureAt, value); }
        public int Prosperity { get => Get(CityData, ProsperityAt); internal set => Set(CityData, ProsperityAt, value); }
        public int Monument   { get => Get(CityData, MonumentAt);   internal set => Set(CityData, MonumentAt, value); }
        /// <summary>Of the sphinx, up to <see cref="Sphinx.Finished"/>. Zero if there is none.</summary>
        public int SphinxStage { get => BitConverter.ToInt16(File[CityData], SphinxAt); internal set => BitConverter.TryWriteBytes(File[CityData].AsSpan(SphinxAt), (short)value); }

        // What the original keeps about the temple complex: whether there is one, how finished it is, its first hall, and ten if it is of Bast.
        private const int HasComplexAt = 0x8E50, ComplexStageAt = 0x8E62, ComplexAt = 0x9104, ComplexOfBastAt = 0x9368;
        private const int FinishedComplex = 2, OfBast = 10;

        /// <summary>The houses do not forget the services today: Bast has them last twice as long.</summary>
        internal bool KeepsServices { get => Get(CityData, ComplexOfBastAt) != 0; set => Set(CityData, ComplexOfBastAt, value ? OfBast : 0); }

        internal void NoteComplex(Building? first)
        {
            BitConverter.TryWriteBytes(File[CityData].AsSpan(HasComplexAt), (short)(first == null ? 0 : 1));
            BitConverter.TryWriteBytes(File[CityData].AsSpan(ComplexStageAt), (short)(first == null ? 0 : FinishedComplex));
            Set(CityData, ComplexAt, first?.Id ?? 0);
            Set(CityData, ComplexOfBastAt, first?.Type == BuildingCatalog.LastComplex ? OfBast : 0);
        }
        public int Kingdom    { get => Get(CityData, KingdomAt);    internal set => Set(CityData, KingdomAt, value); }

        /// <summary>How healthy the city is, from 0 to 100, and where that is going. The latter may go beyond 100.</summary>
        public int Health           { get => Get(CityData, HealthAt);     internal set => Set(CityData, HealthAt, value); }
        internal int HealthDeserved { get => Get(CityData, HealthAt - 4); set => Set(CityData, HealthAt - 4, value); }
        /// <summary>Houses that got malaria this month, and times that the plague broke out.</summary>
        internal int Malarias       { get => Get(CityData, MalariasAt);   set => Set(CityData, MalariasAt, value); }
        internal int Plagues        { get => Get(CityData, PlaguesAt);    set => Set(CityData, PlaguesAt, value); }

        /// <summary>This month, and the debens that were taken.</summary>
        internal int Robberies => Get(CityData, RobberiesAt);
        internal int Stolen    => Get(CityData, StolenAt);
        internal void ForgetRobberies()
        {
            Set(CityData, RobberiesAt, 0);
            Set(CityData, StolenAt, 0);
        }

        internal int RecentRobberies => BinaryPrimitives.ReadInt16LittleEndian(File[CityData].AsSpan(RecentRobberiesAt));

        /// <summary>The robberies of the year go to the place of the last one.</summary>
        internal void TurnYearOfRobberies()
        {
            var recent = File[CityData].AsSpan(RecentRobberiesAt);
            recent[..2].CopyTo(recent[2..]);
            recent[..2].Clear();
        }

        /// <summary>Counts a robbery and what was taken.</summary>
        internal void CountRobbery(int amount)
        {
            foreach (int at in new[] { RobberiesAt, AllRobberiesAt }) Set(CityData, at, Get(CityData, at) + 1);
            Set(CityData, StolenAt, Get(CityData, StolenAt) + amount);
            var recent = File[CityData].AsSpan(RecentRobberiesAt);
            BinaryPrimitives.WriteInt16LittleEndian(recent, (short)(BinaryPrimitives.ReadInt16LittleEndian(recent) + 1));
        }

        internal int this[FamilyFact fact] { get => Get(CityData, (int)fact); set => Set(CityData, (int)fact, value); }

        /// <summary>One of the numbers about what people feel and do.</summary>
        internal int this[PeopleFact fact] { get => Get(CityData, (int)fact); set => Set(CityData, (int)fact, value); }

        /// <summary>How people feel, from 0 to 100.</summary>
        public int Mood => this[PeopleFact.Mood];

        private const int SeaRoutesAt = 36436, SeaDelayAt = 36440;

        /// <summary>Days until the traders come again, after a storm or the like stopped them.</summary>
        internal int TradeDelay(bool isBySea) => BinaryPrimitives.ReadInt16LittleEndian(File[CityData].AsSpan(isBySea ? SeaDelayAt : SeaDelayAt + 2));
        internal void SetTradeDelay(bool isBySea, int days) =>
            BinaryPrimitives.WriteInt16LittleEndian(File[CityData].AsSpan(isBySea ? SeaDelayAt : SeaDelayAt + 2), (short)days);

        /// <summary>The open routes, which the saved game keeps counted.</summary>
        internal void SetOpenRoutes(bool isBySea, int count) =>
            BinaryPrimitives.WriteInt16LittleEndian(File[CityData].AsSpan(isBySea ? SeaRoutesAt : SeaRoutesAt + 2), (short)count);

        /// <summary>Those who live in huts only change their mood every other time.</summary>
        internal bool IsTimeForSlums { get => File[CityData][SlumsAt] != 0; set => File[CityData][SlumsAt] = value ? (byte)1 : (byte)0; }

        /// <summary>Marks a milestone of the population, from 0. False if it was marked before.</summary>
        internal bool Reach(int milestone)
        {
            ref byte mark = ref File[Milestones][milestone + 1];
            if (mark != 0) return false;
            mark = 1;
            return true;
        }

        public int Population
        {
            get => Get(CityData, PopulationAt);
            set
            {
                Set(CityData, PopulationAt, value);
                if (value > MostPeople) Set(CityData, MostPeopleAt, value);
            }
        }

        /// <summary>The most people who ever lived here.</summary>
        public int MostPeople => Get(CityData, MostPeopleAt);

        /// <summary>The player was told that the city is lost.</summary>
        public bool IsLost
        {
            get => Get(CityData, IsLostAt) != 0;
            internal set => Set(CityData, IsLostAt, value ? 1 : 0);
        }

        /// <summary>All the gold taken to the palace so far.</summary>
        public int GoldMined
        {
            get => Get(CityData, GoldMinedAt);
            internal set => Set(CityData, GoldMinedAt, value);
        }

        public int ArrivalsThisMonth
        {
            get => Get(CityData, ArrivalsAt);
            set => Set(CityData, ArrivalsAt, value);
        }

        private const int KindOfGame = 91, MapOfItsOwn = 2;
        /// <summary>A map outside of the campaign has no mission to review.</summary>
        public bool HasMission => Get(KindOfGame) != MapOfItsOwn;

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
            Set(TotalDays, 0, Get(TotalDays) + 1);
            if (Next(Day, DaysPerMonth)) return TimePassed.Day;
            Set(TotalMonths, 0, Get(TotalMonths) + 1);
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
        public static SavedCity? StartMission(string campaignPath, int mission, int difficulty = UsualDifficulty, int savings = 0)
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
        internal static SavedCity? StartMap(string mapPath, string campaignPath, int difficulty = UsualDifficulty)
        {
            var file = ReadMission(campaignPath, 0) ?? SaveFile.Create();
            file.Mission = SaveFile.NoMission;
            BitConverter.TryWriteBytes(file[KindOfGame], MapOfItsOwn);
            Array.Clear(file[FigureChunk]);
            Array.Clear(file[BuildingChunk]);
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
            foreach (int part in new[] { Step, Day, Month }) city.Set(part, 0, 0);
            city.Set(Year, 0, city.Scenario.StartYear);
            return city;
        }

        internal EventList Events => new(File[EventsChunk]);

        // What the gods feel, five numbers for each fact, and the months since the last festival of each god.
        private const int DivineAt = 36200, FestivalsAt = 36280;

        internal int DivineOf(Divine fact, int god) => (sbyte)File[CityData][DivineAt + (int)fact + god];
        internal void SetDivine(Divine fact, int god, int value) => File[CityData][DivineAt + (int)fact + god] = (byte)Math.Clamp(value, 0, 100);

        internal int MonthsSinceFestival(int god) => Get(CityData, FestivalsAt + god * 4);
        internal void SetMonthsSinceFestival(int god, int months) => Set(CityData, FestivalsAt + god * 4, months);

        /// <summary>Everybody at home gets happier, or sadder if it is negative.</summary>
        internal void ChangeSpirits(int change)
        {
            const int most = 100;
            foreach (var each in Buildings().Where(b => b.IsHouse))
            {
                var house = each;
                house.Spirits = Math.Clamp(house.Spirits + change, 0, most);
            }
        }

        /// <summary>One of the numbers about festivals.</summary>
        internal int FestivalOf(FestivalFact fact) => Get(CityData, (int)fact);
        internal void SetFestival(FestivalFact fact, int value) => Set(CityData, (int)fact, value);

        private const int HasSquareAt = 37356, SquareAt = 37240;

        /// <summary>The north corner of the festival square, or null if there is none.</summary>
        internal (int X, int Y)? Square
        {
            get => BinaryPrimitives.ReadInt16LittleEndian(File[CityData].AsSpan(HasSquareAt)) != 0 ? (Get(CityData, SquareAt), Get(CityData, SquareAt + 4)) : null;
            set
            {
                BinaryPrimitives.WriteInt16LittleEndian(File[CityData].AsSpan(HasSquareAt), (short)(value != null ? 1 : 0));
                Set(CityData, SquareAt, value?.X ?? -1);
                Set(CityData, SquareAt + 4, value?.Y ?? -1);
            }
        }

        // Where each effect of the gods is, and whether it takes two bytes instead of four.
        private static (int At, bool IsShort) PlaceOf(DivineEffect effect) => effect switch
        {
            DivineEffect.DearExports      => (36772, false),
            DivineEffect.StrikesEnemies   => (36776, false),
            DivineEffect.NoTrade          => (37260, false),
            DivineEffect.MoreTrade        => (37724, true),
            DivineEffect.MuchLessTrade    => (37726, true),
            DivineEffect.LessTrade        => (37728, true),
            DivineEffect.ProtectsSoldiers => (37732, false),
            DivineEffect.DoubleHarvest    => (37740, false),
            _                             => (37744, false),
        };

        /// <summary>For how many months the effect lasts. Those about a harvest or a flood last until it comes.</summary>
        internal int MonthsOf(DivineEffect effect) => PlaceOf(effect) is var (at, isShort) && isShort
            ? BinaryPrimitives.ReadInt16LittleEndian(File[CityData].AsSpan(at)) : Get(CityData, PlaceOf(effect).At);

        internal void SetMonthsOf(DivineEffect effect, int months)
        {
            var (at, isShort) = PlaceOf(effect);
            if (isShort) BinaryPrimitives.WriteInt16LittleEndian(File[CityData].AsSpan(at), (short)months);
            else Set(CityData, at, months);
        }

        /// <summary>How many places of the map the player may mark, to go back to them.</summary>
        public const int Bookmarks = 4;
        private const int BookmarkSize = 8;

        /// <summary>A marked place, or null if there is none with this number.</summary>
        public (int X, int Y)? BookmarkAt(int number) =>
            File[BookmarkChunk].Length < (number + 1) * BookmarkSize || Get(BookmarkChunk, number * BookmarkSize) is not (> 0 and < CityMap.GridCells and var cell) ? null : Map.PlaceOf(cell);

        public void SetBookmark(int number, int x, int y)
        {
            if (!Map.Contains(x, y) || File[BookmarkChunk].Length < (number + 1) * BookmarkSize) return;
            Set(BookmarkChunk, number * BookmarkSize, Map.GridCell(x, y));
            Set(BookmarkChunk, number * BookmarkSize + 4, -1);
        }

        internal Building Building(int id) => new(File[BuildingChunk], id);

        /// <summary>The buildings in use. Number 0 belongs to none.</summary>
        internal IEnumerable<Building> Buildings()
        {
            for (int id = 1; id <= _highestBuilding; id++) // it may grow meanwhile
                if (Building(id) is { InUse: true } building) yield return building;
        }

        /// <summary>
        /// Free records with numbers in a row, or null if there is no room for them. The original finds the first part of
        /// a monument from the number of any other.
        /// </summary>
        internal Building[]? NewBuildings(int count)
        {
            int free = 0;
            for (int id = 1; id < BuildingCount; id++)
            {
                free = Building(id).InUse ? 0 : free + 1;
                if (free == count) return Enumerable.Range(id - count + 1, count).Select(Start).ToArray();
            }
            return null;

            Building Start(int id)
            {
                var building = Building(id);
                building.Create();
                _highestBuilding = Math.Max(_highestBuilding, id);
                building.Sequence = Next(BuildingSequence);
                Set(LastBuilding, 0, Math.Max(Get(LastBuilding), id));
                return building;
            }
        }

        /// <summary>A free record already initialized, or null if there is no room for another.</summary>
        internal Building? NewBuilding() => NewBuildings(1)?[0];

        internal int BuildingAt(int x, int y) =>
            BinaryPrimitives.ReadUInt16LittleEndian(File[BuildingGrid].AsSpan(Map.GridCell(x, y) * 2));

        internal void SetBuildingAt(int x, int y, int id) =>
            BinaryPrimitives.WriteUInt16LittleEndian(File[BuildingGrid].AsSpan(Map.GridCell(x, y) * 2), (ushort)id);

        internal int River(River fact) => Get(RiverChunk, (int)fact * 4);
        internal void SetRiver(River fact, int value) => Set(RiverChunk, (int)fact * 4, value);

        /// <summary>The next of the hundred traders the saved game remembers, with nothing traded yet.</summary>
        internal int NewTrader()
        {
            int number = Get(NextTrader) % TraderCount;
            Set(NextTrader, 0, (number + 1) % TraderCount);
            TraderAt(number).Clear();
            return number;
        }

        /// <summary>Loads that the trader took from the city, and that it brought.</summary>
        internal (int Bought, int Sold) TraderLoads(int number)
        {
            var trader = TraderAt(number);
            return (BinaryPrimitives.ReadUInt16LittleEndian(trader), BinaryPrimitives.ReadUInt16LittleEndian(trader[4..]));
        }

        internal void CountTraderLoad(int number, int resource, bool isBought, int price)
        {
            var trader = TraderAt(number);
            var (total, each, value) = isBought ? (0, 8, 80) : (4, 44, 84);
            BinaryPrimitives.WriteUInt16LittleEndian(trader[total..], (ushort)(BinaryPrimitives.ReadUInt16LittleEndian(trader[total..]) + 1));
            trader[each + resource]++;
            BinaryPrimitives.WriteInt32LittleEndian(trader[value..], BinaryPrimitives.ReadInt32LittleEndian(trader[value..]) + price);
        }

        private Span<byte> TraderAt(int number) => File[Traders].AsSpan(number * TraderSize, TraderSize);

        /// <summary>The resource that the last caravan to sell something brought.</summary>
        internal int LastImport { get => Get(LastTrades); set => Set(LastTrades, 0, value); }
        private const int LastDockImportAt = 36456, LastDockExportAt = 36460;
        /// <summary>The same for the dockers, and what they last took to a ship.</summary>
        internal int LastDockImport { get => Get(CityData, LastDockImportAt); set => Set(CityData, LastDockImportAt, value); }
        internal int LastDockExport { get => Get(CityData, LastDockExportAt); set => Set(CityData, LastDockExportAt, value); }

        /// <summary>From 0 to 100.</summary>
        public int FertilityAt(int x, int y) => File[Fertility][Map.GridCell(x, y)];
        internal void SetFertility(int x, int y, int value) => File[Fertility][Map.GridCell(x, y)] = (byte)value;

        /// <summary>How much the reeds or the tree of a cell have grown, up to 255.</summary>
        internal byte GrowthAt(int x, int y) => File[Growth][Map.GridCell(x, y)];
        internal void SetGrowth(int x, int y, byte value) => File[Growth][Map.GridCell(x, y)] = value;
        /// <summary>The type of the building whose rubble is in a cell.</summary>
        internal int RuinAt(int x, int y) => File[Ruins][Map.GridCell(x, y)];
        internal void SetRuin(int x, int y, int type) => File[Ruins][Map.GridCell(x, y)] = (byte)type;
        /// <summary>How good the ground is for the trees and the grass, which is not the fertility of the floodplain.</summary>
        internal byte LandAt(int x, int y) => File[Land][Map.GridCell(x, y)];

        /// <summary>The special orders of a building, or null if it has none.</summary>
        internal StorageOrders? OrdersOf(Building building) =>
            building.Orders == 0 ? null : new StorageOrders(File[StorageOrdersChunk], building.Orders);

        /// <summary>Gives a building its storage orders: it takes only these resources.</summary>
        internal void AddOrders(Building building, IReadOnlyCollection<int>? accepted)
        {
            var all = File[StorageOrdersChunk];
            for (int number = 1; number < StorageOrders.Count && (number + 1) * StorageOrders.Size <= all.Length; number++)
            {
                var orders = new StorageOrders(all, number);
                if (orders.InUse) continue;
                orders.Create(building.Id, accepted);
                building.Orders = (byte)number;
                return;
            }
        }

        internal void RemoveOrders(Building building) => OrdersOf(building)?.Clear();

        /// <summary>The orders of the building let the resource in. Without orders, everything does.</summary>
        internal bool Accepts(Building building, int resource) =>
            OrdersOf(building) is not { } orders || orders[resource] is StorageOrder.Accept or StorageOrder.Get;

        internal Company Company(int id) => new(File[Companies], id);

        /// <summary>Those of the forts of the city.</summary>
        internal IEnumerable<Company> OwnCompanies() => AllCompanies().Where(company => company.IsOurs);

        internal IEnumerable<Company> AllCompanies() => File[Companies].Length < CompanyCount * State.Company.RecordSize ? []
            : Enumerable.Range(1, CompanyCount - 1).Select(Company).Where(company => company.InUse);

        /// <summary>A free record, or null if there is no room for another.</summary>
        internal IEnumerable<Company> Herds => File[Companies].Length < CompanyCount * State.Company.RecordSize ? []
            : Enumerable.Range(State.Company.FirstEnemy, CompanyCount - State.Company.FirstEnemy).Select(Company).Where(company => company.IsHerd);

        internal Company? NewCompany(int first = 1) => File[Companies].Length < CompanyCount * State.Company.RecordSize ? null
            : Enumerable.Range(first, CompanyCount - first).Select(Company).Where(company => !company.InUse).FirstOrNull();

        private const int VeteransChunk = 175;
        /// <summary>The best soldiers of the mission before who still have no fort here.</summary>
        internal WaitingVeterans Veterans => new(File[VeteransChunk]);
        /// <summary>All that came from the mission before. If their company is disbanded, they wait for another fort. It is not saved.</summary>
        internal Veterans[] Reservists { get; private set; } = [];
        /// <summary>Nobody told the player about them yet.</summary>
        internal bool HasNewVeterans { get; set; }

        internal void Await(Veterans[] companies)
        {
            Veterans.Clear();
            foreach (var company in companies) Veterans.Add(company);
            (Reservists, HasNewVeterans) = (companies, companies.Length > 0);
        }

        internal void CountCompanies()
        {
            var companies = OwnCompanies().ToArray();
            int last      = companies.Select(company => company.Id).DefaultIfEmpty().Max();
            foreach (int total in CompanyTotals) Set(total, 0, total == CompanyTotals[1] ? companies.Length : last);
        }

        internal Figure Figure(int id) => new(File[FigureChunk], id);

        internal IEnumerable<Figure> Figures()
        {
            for (int id = 1; id <= _highestFigure; id++)
                if (Figure(id) is { InUse: true } figure) yield return figure;
        }

        internal Figure? NewFigure()
        {
            for (int id = 1; id < FigureCount; id++)
            {
                var figure = Figure(id);
                if (figure.InUse) continue;
                figure.Create();
                _highestFigure = Math.Max(_highestFigure, id);
                figure.Sequence = Next(FigureSequence);
                return figure;
            }
            return null;
        }

        /// <summary>
        /// Takes the figure to another cell. The map stores the first one of each cell, and each figure the next; the
        /// original hangs if this list is wrong.
        /// </summary>
        internal void MoveFigure(Figure figure, (int X, int Y) to)
        {
            Lift(figure);
            figure.At   = to;
            figure.Cell = Map.GridCell(to.X, to.Y);
            var others = FiguresAt(to.X, to.Y).ToArray();
            figure.PlaceInCell = others.Length;
            if (others.Length == 0) SetFirstFigure(to, figure.Id);
            else
            {
                var last = others[^1];
                last.Next = figure.Id;
            }
        }

        internal IEnumerable<Figure> FiguresAt(int x, int y)
        {
            var seen = new HashSet<int>();
            int id   = BinaryPrimitives.ReadUInt16LittleEndian(File[FigureGrid].AsSpan(Map.GridCell(x, y) * 2));
            while (id is > 0 and < FigureCount && seen.Add(id))
            {
                var figure = Figure(id);
                yield return figure;
                id = figure.Next;
            }
        }

        /// <summary>Takes the figure off the map, to be put back with <see cref="MoveFigure"/>.</summary>
        internal void Lift(Figure figure)
        {
            var at = figure.At;
            if (!Map.IsOnGrid(at.X, at.Y)) return; // an arrow may be out of the map
            var here = FiguresAt(at.X, at.Y).ToArray();
            int place = Array.FindIndex(here, other => other.Id == figure.Id);
            if (place == 0) SetFirstFigure(at, figure.Next);
            else if (place > 0) here[place - 1].Next = figure.Next;
            figure.Next = 0;
        }

        private void SetFirstFigure((int X, int Y) at, int id) =>
            BinaryPrimitives.WriteUInt16LittleEndian(File[FigureGrid].AsSpan(Map.GridCell(at.X, at.Y) * 2), (ushort)id);

        /// <summary>
        /// Makes the lists of who is in each cell again if they are wrong, and tells whether they were. Older versions left in them
        /// whoever went out of the map, such as an arrow, and the number was then given to someone else.
        /// </summary>
        internal bool MendCells()
        {
            var grid   = File[FigureGrid].AsSpan();
            var listed = new HashSet<int>();
            bool isRight = true;
            for (int cell = 0; cell < CityMap.GridCells && isRight; cell++)
                for (int id = BinaryPrimitives.ReadUInt16LittleEndian(grid[(cell * 2)..]); id != 0 && isRight; id = Figure(id).Next)
                    isRight = id < FigureCount && listed.Add(id) && Figure(id) is { InUse: true } figure && figure.Cell == cell;
            if (isRight) return false;

            grid.Clear();
            foreach (var each in Figures().ToArray())
            {
                var figure = each;
                figure.Next = 0;
                if (!IsAboard(figure) && Map.IsOnGrid(figure.At.X, figure.At.Y)) MoveFigure(figure, figure.At);
            }
            return true;
        }

        // On a boat, or behind someone who is. Nobody of these is on the map.
        private bool IsAboard(Figure figure)
        {
            var loads = Enumerable.Range(1, State.FerryLoad.Count - 1).Select(FerryLoad).Where(load => load.InUse).ToArray();
            for (int i = 0; i < LongestParty; i++)
            {
                if (figure.IsAboard || loads.Any(load => load.Has(figure.Id))) return true;
                if (figure.Follows is not (> 0 and < FigureCount) || !Figure(figure.Follows).InUse) return false;
                figure = Figure(figure.Follows);
            }
            return false;
        }
        private const int LongestParty = 10;

        internal void DeleteFigure(Figure figure)
        {
            if (figure.TradeCity != 0)
                foreach (var city in Commerce.Cities.Where(city => city.Number == figure.TradeCity)) city.Forget(figure.Id); // and it may send another
            if (HasTeam(figure.Type) && figure.Building > 0)
            {
                var house = Building(figure.Building);
                house.Team = Math.Max(0, house.Team - 1); // whatever happened to them, another may leave
            }
            Lift(figure);
            ClearRoute(figure);
            figure.Delete();
        }

        /// <summary>Those that a building sends out several at a time: hunters, and those who cut trees or reeds.</summary>
        private static bool HasTeam(int figure) => figure is FigureType.Hunter or FigureType.TreeCutter or FigureType.ReedCutter;

        /// <summary>The cities forget the traders that are no more. Older versions did not when they were killed.</summary>
        internal void ForgetLostTraders()
        {
            foreach (var city in Commerce.Cities)
                for (int slot = 0; slot < TradeCity.Slots; slot++)
                    if (city.Trader(slot) is > 0 and < FigureCount and var trader && (!Figure(trader).InUse || Figure(trader).TradeCity != city.Number)) city.SetTrader(slot, 0);
        }

        /// <summary>Counts who is out for each building. Older versions did not take away those who died.</summary>
        internal void CountTeams()
        {
            var teams = Figures().Where(figure => HasTeam(figure.Type)).GroupBy(figure => figure.Building).ToDictionary(team => team.Key, team => team.Count());
            foreach (var each in Buildings().Where(b => b.Type is BuildingCatalog.HuntingLodge or BuildingCatalog.WoodCutter or BuildingCatalog.ReedGatherer))
            {
                var house = each;
                house.Team = teams.GetValueOrDefault(house.Id);
            }
        }

        /// <summary>Stores the person's path. False if it is too long or there is no room.</summary>
        internal bool SetRoute(Figure figure, byte[] directions)
        {
            ClearRoute(figure);
            if (directions.Length > RouteSize) return false;
            for (int route = 1; route < RouteCount; route++)
            {
                if (RouteOwner(route) != 0) continue;
                SetRouteOwner(route, figure.Id);
                var steps = File[Routes].AsSpan(route * RouteSize, RouteSize);
                steps.Clear();
                directions.CopyTo(steps);
                (figure.Route, figure.RouteStep, figure.RouteLength) = (route, 0, directions.Length);
                return true;
            }
            return false;
        }

        internal void ClearRoute(Figure figure)
        {
            if (figure.Route is > 0 and < RouteCount && RouteOwner(figure.Route) == figure.Id) SetRouteOwner(figure.Route, 0);
            figure.Route = 0;
        }

        /// <summary>Direction of the next step of the path.</summary>
        internal byte RouteDirection(Figure figure) => RouteDirection(figure, figure.RouteStep);
        internal byte RouteDirection(Figure figure, int step) => File[Routes][figure.Route * RouteSize + step];

        private const int FerryQueues = 137, FerryLoads = 138;
        internal FerryQueue FerryQueue(int id) => new(File[FerryQueues], id);
        internal FerryLoad FerryLoad(int id) => new(File[FerryLoads], id);
        private const int RepairQueues = 140;
        internal RepairQueue RepairQueue(int id) => new(File[RepairQueues], id);

        /// <summary>Places for more people in all the houses that can be reached.</summary>
        public int Room => Get(CityData, RoomAt);

        internal void SetHousing(int capacity, int room)
        {
            Set(CityData, CapacityAt, capacity);
            Set(CityData, RoomAt, room);
        }

        /// <summary>Adds residents, with random ages.</summary>
        internal void AddPeople(int count, Random random)
        {
            Population += count;
            for (int i = 0; i < count; i++) ChangeAge(random.Next(OldestArrival), 1);
        }

        internal void RemovePeople(int count, Random random)
        {
            Population = Math.Max(0, Population - count);
            for (int i = 0; i < count; i++)
            {
                var present = Enumerable.Range(0, Ages).Where(age => PeopleAged(age) > 0).ToArray();
                if (present.Length == 0) return;
                ChangeAge(present[random.Next(present.Length)], -1);
            }
        }

        internal int PeopleAged(int youngest, int oldest) =>
            Enumerable.Range(youngest, oldest - youngest + 1).Sum(PeopleAged);

        /// <summary>From 1, served first, to 9; 0 if the player did not choose.</summary>
        public int PriorityOf(Sector sector) => Get(CityData, SectorsAt + (int)sector * SectorSize + 16);

        /// <summary>Puts a sector at that place, or at none if it is zero. The others make room and leave no gaps.</summary>
        internal void SetPriority(Sector sector, int priority)
        {
            int before = PriorityOf(sector);
            if (priority == before) return;
            // It goes after the one that has the place now if it comes from an earlier one.
            int side  = before == 0 || priority < before ? -1 : 1;
            var order = Enumerable.Range(0, Sectors).Select(each => (Sector)each)
                .Select(each => (Sector: each, Priority: each == sector ? priority : PriorityOf(each)))
                .Where(each => each.Priority > 0)
                .OrderBy(each => each.Priority).ThenBy(each => each.Sector == sector ? side : 0).Select(each => each.Sector).ToList();
            for (int i = 0; i < Sectors; i++) Set(CityData, SectorsAt + i * SectorSize + 16, order.IndexOf((Sector)i) + 1);
        }

        public int NeededIn(Sector sector)   => Get(CityData, SectorsAt + (int)sector * SectorSize);
        public int EmployedIn(Sector sector) => Get(CityData, SectorsAt + (int)sector * SectorSize + 4);

        /// <summary>What ten workers get in a year.</summary>
        public int Wages { get => this[PeopleFact.Wages]; set => this[PeopleFact.Wages] = Math.Clamp(value, 0, HighestWages); }
        /// <summary>What they get in the rest of the kingdom.</summary>
        public int UsualWages => this[PeopleFact.UsualWages];

        internal void SetSector(Sector sector, int needed, int employed, int houses, int buildings)
        {
            int at = SectorsAt + (int)sector * SectorSize;
            foreach (int value in new[] { needed, employed, houses, buildings })
            {
                Set(CityData, at, value);
                at += 4;
            }
        }

        internal void SetWorkforce(int able, int serving, int workforce, int employed, int needed)
        {
            int unemployed = workforce - employed, share = workforce > 0 ? unemployed * 100 / workforce : 0;
            Set(CityData, WorkforceAt - 4, serving);
            Set(CityData, WorkforceAt, able);
            Set(CityData, WorkforceAt + 4, workforce);
            Set(CityData, EmployedAt, employed);
            Set(CityData, EmployedAt + 4, unemployed);
            Set(CityData, EmployedAt + 8, share);
            Set(CityData, EmployedAt + 12, share);
            Set(CityData, EmployedAt + 16, needed - employed);
        }

        public int Workforce => Get(CityData, WorkforceAt + 4);
        public int Employed  => Get(CityData, EmployedAt);
        /// <summary>Workers that the open buildings still lack.</summary>
        public int MissingWorkers => Get(CityData, EmployedAt + 16);
        public int Unemployed => Get(CityData, EmployedAt + 4);
        /// <summary>Percentage of the workforce.</summary>
        public int Unemployment  => Get(CityData, EmployedAt + 8);
        public int WorkersNeeded => Get(CityData, EmployedAt + 16);

        internal void RecordPopulation()
        {
            int month = Get(CityData, NextMonthAt);
            Set(CityData, HistoryAt + month * 4, Population);
            Set(CityData, NextMonthAt, (month + 1) % MonthsOfHistory);
            Set(CityData, MonthsRecordedAt, MonthsRecorded + 1);
        }

        public int MonthsRecorded => Get(CityData, MonthsRecordedAt);

        /// <summary>The population in the last months, from the oldest one. Those that have not come yet are zero, at the end.</summary>
        public int[] PopulationOf(int months)
        {
            int first = MonthsRecorded > months ? Get(CityData, NextMonthAt) - months + MonthsOfHistory : 0;
            return Enumerable.Range(first, months).Select(month => Get(CityData, HistoryAt + month % MonthsOfHistory * 4)).ToArray();
        }

        private static int FoodSentAt(int type) => type == BuildingCatalog.HuntingLodge ? LodgesAt : WharvesAt;

        internal void CountFoodSent(int type, int amount) => Set(CityData, FoodSentAt(type) + 8, Get(CityData, FoodSentAt(type) + 8) + amount);

        internal (int Places, int Food) SentLastMonth(int type) => (Get(CityData, FoodSentAt(type)), Get(CityData, FoodSentAt(type) + 4));

        internal void TurnMonthOfFood(int type, int places)
        {
            Set(CityData, FoodSentAt(type), places);
            Set(CityData, FoodSentAt(type) + 4, Get(CityData, FoodSentAt(type) + 8));
            Set(CityData, FoodSentAt(type) + 8, 0);
        }

        public int PeopleAged(int age) => BinaryPrimitives.ReadUInt16LittleEndian(File[CityData].AsSpan(AgesAt + age * 2));

        private void ChangeAge(int age, int change) => BinaryPrimitives.WriteUInt16LittleEndian(
            File[CityData].AsSpan(AgesAt + age * 2), (ushort)(PeopleAged(age) + change));

        private int RouteOwner(int route) => BinaryPrimitives.ReadUInt16LittleEndian(File[RouteOwners].AsSpan(route * 2));
        private void SetRouteOwner(int route, int figure) =>
            BinaryPrimitives.WriteUInt16LittleEndian(File[RouteOwners].AsSpan(route * 2), (ushort)figure);

        private int Next(int sequence)
        {
            int value = Get(sequence);
            Set(sequence, 0, value + 1);
            return value;
        }

        /// <summary>The original counts those who leave and come back, and this game looks at who is in the streets.</summary>
        private void CountPeopleOut()
        {
            var people = Figures().Where(f => f.Type is FigureType.Peasant or FigureType.Carpenter or FigureType.Bricklayer or FigureType.Stonemason or FigureType.Artisan)
                .GroupBy(f => f.Building).ToDictionary(group => group.Key, group => group.Count());
            foreach (var each in Buildings().Where(b => b.Type is BuildingCatalog.WorkCamp or BuildingCatalog.CarpentersGuild or BuildingCatalog.BricklayersGuild or BuildingCatalog.StonemasonsGuild or BuildingCatalog.ArtisansGuild))
            {
                var building = each;
                building.PeopleOut = (byte)people.GetValueOrDefault(building.Id);
            }
        }

        public void Save(string path) => Write(Prepare(), path);

        /// <summary>The file as it is now, apart from the city, so another thread can write it while the city goes on.</summary>
        public SaveFile Snapshot() => Prepare().Copy();

        private SaveFile Prepare()
        {
            CountPeopleOut();
            Map.CopyTo(File[Images], File[Edges], File[TerrainChunk], File[BridgePieces]);
            return File;
        }

        public static void Write(SaveFile file, string path)
        {
            using var stream = new MemoryStream();
            file.Write(stream);
            // Only once complete, so a failure does not ruin the previous file.
            System.IO.File.WriteAllBytes(path, stream.ToArray());
        }

        public static SavedCity? From(SaveFile file)
        {
            if (file[CityData].Length < Accounts.End
                || new[] { Step, Day, Month, Year, ViewColumn, ViewRow }.Any(chunk => file[chunk].Length != 4)
                || Scenario.Parse(file[ScenarioChunk], file[EventsChunk]) is not { } scenario) return null;

            var map = CityMap.Create(scenario.MapSize, scenario.Climate, file[Images], file[Edges], file[TerrainChunk],
                file[Random], Number(file[ViewColumn], 0), Number(file[ViewRow], 0), file[BridgePieces]);
            if (map == null) return null;
            if (file[Land].Any(level => level != 0)) (map.Groundwater, map.Fertility) = (file[Land], file[Fertility]);
            var city = new SavedCity(file, map, scenario);
            map.Monument = GameImage.MonumentsOf(scenario.Monuments);
            map.Site     = GameImage.SiteOf(scenario.Monuments);
            foreach (var building in city.Buildings().Where(b => b.IsMirrored)) map.Mirror(building.Cells());
            foreach (var building in city.Buildings())
                if (Obelisk.OfType(building.Type) is { } obelisk) map.ShowSite(building.Level, obelisk.FileAt(building.Stage));
                else if (building is { Type: SunTemple.Type, Level: 0 }) map.ShowSite(building.MonumentSize, SunTemple.FileAt(building.PartStage));
                else if (building.Type == Sphinx.Type) map.ShowSite(Sphinx.PieceOf(building.Level), Sphinx.FileAt(Sphinx.PieceOf(building.Level), city.SphinxStage));
                else if (building.Level == 0 && AlexandrianMonument.OfType(building.Type) is { } alexandrian) map.ShowStage(alexandrian, building.PartStage);
                else if (building is { Type: BuildingCatalog.Mausoleum, Level: < Mausoleum.Pieces, IsInherited: false } && Mausoleum.Of(scenario.Monuments, building.MonumentSize) is { } mausoleum)
                    map.ShowSite(building.Level, mausoleum.FileAt(building.Level, Mausoleum.StageOf(building.Stones, (city.Building(building.Id - building.Level).MausoleumWorks & Mausoleum.ScaffoldOf(building.Level)) != 0)));
            if (city.Buildings().Select(b => b.Type - BuildingCatalog.FirstComplex).Where(god => god >= 0 && god < GameImage.Complexes.Length).FirstOrNull() is { } god) map.Complex = GameImage.Complexes[god];
            return city;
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

    /// <summary>What the city knows about the river, by its place in the saved game. The season is in 392nds of a year.</summary>
    internal enum River { Season = 0, Duration = 1, Usual = 2, Next = 5, NextCopy = 7, Current = 8 }

    /// <summary>What the city keeps about each god, by its place in the saved game.</summary>
    internal enum Divine { Deserved = 0, Mood = 10, Anger = 20, Kindness = 1158 }

    /// <summary>
    /// Where the city keeps what it knows about festivals. The joy and the glow are how many months the last festivals
    /// still make the next one worth less.
    /// </summary>
    internal enum FestivalFact
    {
        MonthsSince = 36196, ChosenGod = 36552, ChosenSize = 36556, Size = 36560, MonthsLeft = 36564, God = 36568,
        Cost = 36572, Beer = 36584, LacksBeer = 36588, Joy = 36608, Glow = 36612,
    }

    /// <summary>
    /// Where the city keeps what people feel and how that makes them come or leave. The flow is a percentage of the
    /// most that may come in a day, or leave if it is negative.
    /// </summary>
    internal enum PeopleFact
    {
        Mood = 18920, LastMood = 36624, Complaint = 36632, Wages = 30176, UsualWages = 30180,
        WagesThisYear = 36532, WagesLastYear = 36736,
        FewLeaving = 28872, FewComing = 28876, Refused = 28928, Flow = 28932, DaysToLeave = 28940, DaysToCome = 28944,
    }

    /// <summary>What the gods did that lasts. The first ones are counted in months.</summary>
    internal enum DivineEffect { DearExports, NoTrade, MoreTrade, MuchLessTrade, LessTrade, StrikesEnemies, ProtectsSoldiers, DoubleHarvest, DeadlyFlood }

    public enum TimePassed { Step, Day, Month, Year }
}
