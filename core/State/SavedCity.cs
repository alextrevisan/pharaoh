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
        private const int Images = 7, Edges = 8, TerrainChunk = 10, BridgePieces = 14, Random = 15, CityData = 28;
        private const int ViewColumn = 43, ViewRow = 44;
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
            Ratings.Kingdom = FirstKingdom[Difficulty];
        }

        internal static int MoneyOn(int difficulty, int usual) => usual * MoneyPercents[Math.Clamp(difficulty, 0, MoneyPercents.Length - 1)] / 100;
        private const int UsualDifficulty = 2;
        // The message that opens each of these missions was shown.
        private const int FirstMessage = 14, SecondMessage = 16, ThirdMessage = 17, FourthMessage = 18;
        private const int BookmarkChunk = 130;
        private const int StorageOrdersChunk = 113, EmpireCities = 142, Milestones = 81, HelpChunk = 106;
        // Days until the original shows the whole map again and puts the shoals of fish back on it.
        private const int MapRefresh = 131;
        /// <summary>The files before this version have other numbers for some images.</summary>
        private const int CurrentImages = 160;
        // In the scenario: which monuments have their images loaded (the ones asked for), and two later additions.
        private const int MonumentImagesAt = 996, AskedMonuments = 1, NewerFactsAt = 1122, NewerFactsSize = 110;
        private const int Traders = 94, NextTrader = 95, LastTrades = 139, TraderSize = 88, TraderCount = 100;

        // In the city data. The treasury appears twice.
        private const int FundsAt = 18916, IsLostAt = 37100;
        private const int RobberiesAt = 37176, StolenAt = 37180, RecentRobberiesAt = 36452, AllRobberiesAt = 36336;
        private const int GoldMinedAt = 36024, SphinxAt = 36114;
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

        public CityClock Clock { get; }
        public PeopleRecord People { get; }
        public WorkforceRecord Workforce { get; }
        public RatingsRecord Ratings { get; }
        public LandRecord Land { get; }
        internal GodsRecord Gods { get; }
        internal BuildingStore BuildingStore { get; }
        internal FigureStore FigureStore { get; }
        public Permissions Permissions { get; }
        public Accounts Accounts { get; }
        public Commerce Commerce { get; }
        /// <summary>The messages that came to the player.</summary>
        public MessageLog Messages => new(this);
        /// <summary>The luxuries made here and those of the cities we buy from.</summary>
        public int KindsOfLuxuries => Commerce.KindsOfLuxuries(Buildings().Any(b => b.Type == BuildingCatalog.Jeweler));
        public Family Family { get; }
        public BurialProvisions Provisions { get; }

        private SavedCity(SaveFile file, CityMap map, Scenario scenario)
        {
            (File, Map, Scenario) = (file, map, scenario);
            BuildingStore = new BuildingStore(file, map);
            Commerce      = new Commerce(file);
            FigureStore   = new FigureStore(file, map, BuildingStore, Commerce);
            // Old versions do not have the lessons.
            Permissions = new Permissions(file[ScenarioChunk], file[Lessons] is { Length: > 0 } lessons ? lessons : new byte[LessonCount],
                file.Mission, file[LessonDetails], ResourcesOf(file[EmpireCities]));
            Accounts    = new Accounts(file[CityData]);
            Clock       = new CityClock(file);
            People      = new PeopleRecord(file[CityData], file[Milestones]);
            Workforce   = new WorkforceRecord(file[CityData]);
            Ratings     = new RatingsRecord(file[CityData]);
            Land        = new LandRecord(file, map);
            Gods        = new GodsRecord(file[CityData], file[HelpChunk]);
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

        /// <summary>Of the sphinx, up to <see cref="Sphinx.Finished"/>. Zero if there is none.</summary>
        public int SphinxStage { get => BitConverter.ToInt16(File[CityData], SphinxAt); internal set => BitConverter.TryWriteBytes(File[CityData].AsSpan(SphinxAt), (short)value); }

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

        private const int SeaRoutesAt = 36436, SeaDelayAt = 36440;

        /// <summary>Days until the traders come again, after a storm or the like stopped them.</summary>
        internal int TradeDelay(bool isBySea) => BinaryPrimitives.ReadInt16LittleEndian(File[CityData].AsSpan(isBySea ? SeaDelayAt : SeaDelayAt + 2));
        internal void SetTradeDelay(bool isBySea, int days) =>
            BinaryPrimitives.WriteInt16LittleEndian(File[CityData].AsSpan(isBySea ? SeaDelayAt : SeaDelayAt + 2), (short)days);

        /// <summary>The open routes, which the saved game keeps counted.</summary>
        internal void SetOpenRoutes(bool isBySea, int count) =>
            BinaryPrimitives.WriteInt16LittleEndian(File[CityData].AsSpan(isBySea ? SeaRoutesAt : SeaRoutesAt + 2), (short)count);

        public int Population { get => People.Count; set => People.Count = value; }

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

        private const int KindOfGame = 91, MapOfItsOwn = 2;
        /// <summary>A map outside of the campaign has no mission to review.</summary>
        public bool HasMission => Get(KindOfGame) != MapOfItsOwn;

        /// <summary>From 0 to 11.</summary>
        public int CurrentMonth => Clock.Month;
        /// <summary>Negative is BC; there is no year 0.</summary>
        public int CurrentYear  => Clock.Year;
        public int CurrentDay   => Clock.Day;
        public int CurrentStep  => Clock.Step;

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

        internal EventList Events => new(File[EventsChunk]);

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

        internal Building Building(int id) => BuildingStore[id];

        /// <summary>Those in use.</summary>
        internal IEnumerable<Building> Buildings() => BuildingStore.All();
        internal int BuildingAt(int x, int y) => BuildingStore.At(x, y);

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

        internal Figure Figure(int id) => FigureStore[id];

        /// <summary>Those in use.</summary>
        internal IEnumerable<Figure> Figures() => FigureStore.All();
        internal IEnumerable<Figure> FiguresAt(int x, int y) => FigureStore.At(x, y);

        private const int FerryQueues = 137;
        internal FerryQueue FerryQueue(int id) => new(File[FerryQueues], id);
        internal FerryLoad FerryLoad(int id) => new(File[State.FerryLoad.Chunk], id);
        private const int RepairQueues = 140;
        internal RepairQueue RepairQueue(int id) => new(File[RepairQueues], id);

        private static int FoodSentAt(int type) => type == BuildingCatalog.HuntingLodge ? LodgesAt : WharvesAt;

        internal void CountFoodSent(int type, int amount) => Set(CityData, FoodSentAt(type) + 8, Get(CityData, FoodSentAt(type) + 8) + amount);

        internal (int Places, int Food) SentLastMonth(int type) => (Get(CityData, FoodSentAt(type)), Get(CityData, FoodSentAt(type) + 4));

        internal void TurnMonthOfFood(int type, int places)
        {
            Set(CityData, FoodSentAt(type), places);
            Set(CityData, FoodSentAt(type) + 4, Get(CityData, FoodSentAt(type) + 8));
            Set(CityData, FoodSentAt(type) + 8, 0);
        }

        public void Save(string path) => Write(Prepare(), path);

        /// <summary>The file as it is now, apart from the city, so another thread can write it while the city goes on.</summary>
        public SaveFile Snapshot() => Prepare().Copy();

        private SaveFile Prepare()
        {
            FigureStore.CountPeopleOut();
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
                || !CityClock.IsIn(file) || new[] { ViewColumn, ViewRow }.Any(chunk => file[chunk].Length != 4)
                || Scenario.Parse(file[ScenarioChunk], file[EventsChunk]) is not { } scenario) return null;

            var map = CityMap.Create(scenario.MapSize, scenario.Climate, file[Images], file[Edges], file[TerrainChunk],
                file[Random], Number(file[ViewColumn], 0), Number(file[ViewRow], 0), file[BridgePieces]);
            if (map == null) return null;
            if (file[LandRecord.Quality].Any(level => level != 0)) (map.Groundwater, map.Fertility) = (file[LandRecord.Quality], file[LandRecord.Fertility]);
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
}
