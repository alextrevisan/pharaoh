using System;
using System.Linq;
using Pharaoh.Core.GameData;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Pharaoh.Core.State
{
    /// <summary>Why nobody lives in a house for some months.</summary>
    internal enum Misfortune : byte { None = 0, Sickness = 1, Frogs = 2 }

    /// <summary>What a water lift does: it has no water, it has some to raise, or raises it.</summary>
    internal enum LiftState : byte { Dry = 0, Working = 1, Ready = 2 }

    /// <summary>A city building, read and written directly in its saved game record.</summary>
    internal readonly struct Building(byte[] records, int id)
    {
        public const int RecordSize = 264;
        /// <summary>Type of the first house level, which is also that of the empty plot.</summary>
        public const int FirstHouse = 10, LastHouse = 29;

        /// <summary>What fits in a granary.</summary>
        public const int GranaryCapacity = 3200;
        private const int FirstService = 108, LastService = 125, FirstGod = 121;
        /// <summary>The resource of the gold mines.</summary>
        public const int Gold = 21;
        // What the original writes for those that need material: it is how it knows which one.
        private const int PotterLevel = 5, BreweryLevel = 9, PapyrusLevel = 11, SchoolLevel = 12, SenetLevel = 19, MortuaryLevel = 16, WeaponsmithLevel = 17, WeaverLevel = 1, JewelerLevel = 10, ShipwrightLevel = 4, RecruiterLevel = 8, RecruiterOther = 14, StrawLevel = 13, PaintLevel = 20, LampLevel = 23, LampOther = 24, ArtisansLevel = 25, ZooLevel = 22;
        private const int PalaceLevel = 15; // without it nobody brings gold to the palace
        // Where the stock of each resource would start, for resource zero.
        private const int FoodsAt = 82, BazaarAt = 84, GranaryAt = 86;
        /// <summary>The first resources are the foods, from 1.</summary>
        public const int FoodKinds = 8, StockKinds = FoodKinds + 4;
        public const int Pottery = 13, Beer = 15, Linen = 17, Luxuries = 19;
        // The goods come after the foods in every stock.
        private static readonly int[] GoodsOrder = [Beer, Pottery, Linen, Luxuries];

        public int Id => id;
        private Span<byte> Record => records.AsSpan(id * RecordSize, RecordSize);

        public bool InUse          => Record[0] != 0;
        public byte Size           { get => Record[3]; set => Record[3] = value; }
        public bool IsMerged       { get => Record[4] != 0; set => Record[4] = value ? (byte)1 : (byte)0; }
        public byte HouseSize      { set => Record[5] = value; }
        /// <summary>Of a house that would be better if there was ground for it to grow.</summary>
        public bool HasNoSpace     { get => Record[126] != 0; set => Record[126] = value ? (byte)1 : (byte)0; }
        public int X               { get => Get(6); set => Set(6, value); }
        public int Y               { get => Get(8); set => Set(8, value); }
        public int Type            { get => Get(16); set => Set(16, value); }
        /// <summary>Of a house, from 0. Goes along with the type.</summary>
        public int Level           { get => Get(18); set => Set(18, value); }
        public int Sequence        { get => Get(22); set => Set(22, value); }
        /// <summary>Of a part of a monument: it comes from a mission before, and does not count for this one.</summary>
        public bool IsInherited    => Sequence == -1;
        /// <summary>Inhabited houses that whoever left it walked past lately, up to 300. Each cell of a house counts.</summary>
        public int HousesFound     { get => Get(24); set => Set(24, value); }
        private const int MostHouses = 300;
        public void Find(int houses) => HousesFound = Math.Min(MostHouses, HousesFound + houses);
        /// <summary>Its part of all the houses found by its sector, out of 10000.</summary>
        public int ShareOfHouses   { get => Get(26); set => Set(26, value); }
        public int Population      { get => Get(28); set => Set(28, value); }
        public int Room            { get => Get(30); set => Set(30, value); }
        /// <summary>Of a space of a storage yard: the resource it has, or zero.</summary>
        public int Stored          { get => Get(18); set => Set(18, value); }
        /// <summary>Of a storage yard: the space before this one, or the tower, and the one after it.</summary>
        public int Previous        { get => Get(56); set => Set(56, value); }
        public int Next            { get => Get(58); set => Set(58, value); }
        /// <summary>Number of its storage orders, or zero.</summary>
        public byte Orders         { get => Record[193]; set => Record[193] = value; }
        /// <summary>How many more, or less, are bringing one of the things it needs.</summary>
        public void Expect(int resource, int change)
        {
            int place = resource == BuildingCatalog.OtherSupplyOf(Type) ? 262 : 260;
            Set(place, Math.Max(0, Get(place) + change));
        }
        /// <summary>Of a farm: a peasant works there, and for how many days more.</summary>
        /// <summary>Of a farm: there is an irrigation ditch close by.</summary>
        public bool IsIrrigated    { get => Record[53] != 0; internal set => Record[53] = value ? (byte)1 : (byte)0; }
        /// <summary>Of a water lift, in the place of the above.</summary>
        public LiftState Lift      { get => (LiftState)Record[53]; set => Record[53] = (byte)value; }
        public bool IsWorked       { set => Record[166] = value ? (byte)1 : (byte)0; }
        public byte DaysOfWork     { get => Record[167]; set => Record[167] = value; }
        /// <summary>Of a work camp or a guild: how many of its people are out. The original sends nobody else if it is wrong.</summary>
        public byte PeopleOut      { get => Record[166]; set => Record[166] = value; }
        /// <summary>Distance from the city entrance to the building's road. Zero if it has no road.</summary>
        public int EntryDistance   { get => Get(32); set => Set(32, value); }
        public int HighestPopulation { get => Get(34); set => Set(34, value); }
        public int DaysWithoutRoad { get => Get(36); set => Set(36, value); }
        /// <summary>The cell of the road beside it. Not for houses.</summary>
        public (int X, int Y) Road { get => (Get(38), Get(40)); set { Set(38, value.X); Set(40, value.Y); } }
        public bool HasRoad => EntryDistance > 0;
        /// <summary>Who is out working, or zero.</summary>
        public int Walker          { get => (ushort)Get(42); set => Set(42, value); }
        /// <summary>The same for those of a kind. Each kind of performer of a large venue has a place of its own.</summary>
        public int WalkerOf(int figure) => (ushort)Get(PlaceOf(figure));
        public void SetWalkerOf(int figure, int id) => Set(PlaceOf(figure), id);
        private int PlaceOf(int figure) => Type is BuildingCatalog.Bandstand or BuildingCatalog.Pavilion && figure is >= FigureType.Juggler and <= FigureType.Dancer ? 158 + (figure - FigureType.Juggler) * 2 : 42;
        /// <summary>Who died far from here leaves the place to another. Numbers of figures are used again, so it has to be one of its own.</summary>
        internal void ForgetGone(SavedCity city)
        {
            if (IsGone(city, Walker)) Walker = 0;
            if (IsGone(city, Recruiter)) Recruiter = 0;
            if (Type == BuildingCatalog.Bazaar && IsGone(city, OtherBuyer)) OtherBuyer = 0;
            if (Type == BuildingCatalog.Bazaar && IsGone(city, OtherTrader)) OtherTrader = 0;
            if (BuildingCatalog.IsFarm(Type) && IsGone(city, StrawMan)) StrawMan = 0;
            if (Type is BuildingCatalog.Bandstand or BuildingCatalog.Pavilion)
                for (int performer = FigureType.Juggler; performer <= FigureType.Dancer; performer++)
                    if (IsGone(city, WalkerOf(performer))) SetWalkerOf(performer, 0);
        }
        private bool IsGone(SavedCity city, int figure) => figure != 0 && (!city.Figure(figure).InUse || city.Figure(figure).Building != Id);

        /// <summary>Who is out looking for workers, or zero.</summary>
        public int Recruiter       { get => (ushort)Get(44); set => Set(44, value); }
        /// <summary>Who is on the way to the house, or zero.</summary>
        public int Immigrant       { get => Get(46); set => Set(46, value); }
        /// <summary>Who is coming to put out the fire of a ruin, or zero.</summary>
        public int Marshal         { get => (ushort)Get(48); set => Set(48, value); }
        /// <summary>Side the next walker starts toward: 0, 2, 4 or 6.</summary>
        public int RoamDirection   { get => Record[52]; set => Record[52] = (byte)value; }
        /// <summary>Days since the last walker left.</summary>
        public int DaysSinceWalker { get => Get(54); set => Set(54, value); }
        /// <summary>What the building made and nobody took away yet, or the material of a workshop.</summary>
        public int Goods           { get => Get(60); set => Set(60, value); }
        /// <summary>The resource it makes, or zero.</summary>
        public int Output          { get => Record[67]; set => Record[67] = (byte)value; }
        /// <summary>What a workplace has done of the next load, or how much a farm has grown.</summary>
        public int Progress        { get => Get(84); set => Set(84, value); }
        /// <summary>Of a stage: how many shows there are, and for how many days more there are jugglers, musicians and dancers.</summary>
        public byte Shows          { set => Record[166] = value; }
        public byte DaysOfJugglers { get => Record[167]; set => Record[167] = value; }
        public byte DaysOfMusic    { get => Record[168]; set => Record[168] = value; }
        public byte DaysOfDance    { get => Record[169]; set => Record[169] = value; }
        /// <summary>The altars built in a temple complex: 0 for none, 1 for the first, 2 for the second and 3 for both.</summary>
        public byte Altars         { get => Record[169]; set => Record[169] = value; }
        /// <summary>Of the stages of a large venue: number of its north cell, and which one has the shows.</summary>
        public int VenueCell       { get => ReadUInt16LittleEndian(Record[208..]); set => WriteUInt16LittleEndian(Record[208..], (ushort)value); }
        public bool IsMainStage    { get => Record[216] != 0; set => Record[216] = value ? (byte)1 : (byte)0; }
        /// <summary>The first stage of a venue has the workers and the shows of all of it.</summary>
        public bool IsFirstStage   => Venues.Has(Type) && Previous == 0;
        /// <summary>Of what is on the shore: the side of the water, from 0 for the north. Of a dock: whether ships can get there, and the one that is there.</summary>
        public int Side            { get => Record[170]; set => Record[170] = (byte)value; }
        /// <summary>The player turned it to its other side. The original keeps nothing there for these buildings, and does not look.</summary>
        public bool IsMirrored => BuildingCatalog.CanMirror(Type) && (Side & MirrorFlag) != 0;
        private const int MirrorFlag = 0x80;
        public bool HasRiver       { get => Record[53] != 0; set => Record[53] = value ? (byte)1 : (byte)0; }
        public int Ship            { get => (ushort)Get(180); set => Set(180, value); }
        /// <summary>Of a grain farm: who takes the straw away, or zero.</summary>
        public int StrawMan        { get => (ushort)Get(182); set => Set(182, value); }
        /// <summary>Of a bazaar: the second trader, or zero.</summary>
        public int OtherTrader     { get => (ushort)Get(180); set => Set(180, value); }
        /// <summary>Of a bazaar: the second buyer, or zero.</summary>
        public int OtherBuyer      { get => (ushort)Get(182); set => Set(182, value); }
        /// <summary>Of a wharf: the boat that a shipwright made for it, which should be the one there, and what a fishing one brought.</summary>
        public int OrderedBoat     { get => (ushort)Get(182); set => Set(182, value); }
        public bool HasCatch       { get => Record[50] != 0; set => Record[50] = value ? (byte)1 : (byte)0; }
        public int Catches         { get => Get(100); set => Set(100, value); }
        /// <summary>Of a shipwright: what it is building or repairing, or zero, and the number of the queue of ships to repair, from 1.</summary>
        public int Order           { get => (ushort)Get(180); set => Set(180, value); }
        public byte RepairQueue    { get => Record[203]; set => Record[203] = value; }
        /// <summary>Of a dock: its three dockers, and the one whose turn it is to load or unload the ship.</summary>
        public int Docker(int place) => (ushort)Get(174 + 2 * place);
        public void SetDocker(int place, int figure) => Set(174 + 2 * place, figure);
        public int DockerInTurn    { get => (ushort)Get(84); set => Set(84, value); }
        /// <summary>How many hunters or gatherers of the building there are.</summary>
        public int Team            { get => Get(166); set => Set(166, value); }
        /// <summary>Of a recruiter: days since the last soldier left.</summary>
        public byte DaysOfTraining { get => Record[50]; set => Record[50] = value; }
        /// <summary>Of a ferry landing: the one on the other bank, 0 while there is none yet and -1 if it was lost, the number of its queue, and days since it last could make a boat.</summary>
        public int Other           { get => GetInt(196); set => SetInt(196, value); }
        public byte FerryQueue     { get => Record[202]; set => Record[202] = value; }
        public byte DaysToBoat     { get => Record[50]; set => Record[50] = value; }
        /// <summary>Of a fort: the type of its soldiers, and the number of the company.</summary>
        public int Soldiers        { get => Get(18); set => Set(18, value); }
        /// <summary>What is there of the second thing it needs: straw for bricks, or the chariots of a recruiter, whose weapons count as goods.</summary>
        public int OtherGoods      { get => Get(204); set => Set(204, value); }
        /// <summary>What a workplace has of one of the things it needs.</summary>
        public int StockOf(int resource) => resource == BuildingCatalog.OtherSupplyOf(Type) ? OtherGoods : Goods;
        public void Store(int resource, int amount)
        {
            if (resource == BuildingCatalog.OtherSupplyOf(Type)) OtherGoods += amount;
            else Goods += amount;
        }
        public int Company         { get => Get(80); set => Set(80, value); }
        /// <summary>The player closed it, and nobody works there. The original keeps nothing in this place, and does not look: there it opens again.</summary>
        public bool IsClosed       { get => Record[136] != 0; set => Record[136] = value ? (byte)1 : (byte)0; }
        public int Workers         { get => Get(64); set => Set(64, value); }
        public Sector Sector       { get => (Sector)(sbyte)Record[66]; set => Record[66] = (byte)value; }
        /// <summary>Grows until the building falls down, unless an architect passes by.</summary>
        public int DamageRisk      { get => Get(70); set => Set(70, value); }
        /// <summary>Grows until the building catches fire, unless a marshal passes by.</summary>
        public int FireRisk        { get => Get(72); set => Set(72, value); }
        /// <summary>Of a ruin, which burns out after a while.</summary>
        public byte DaysBurning    { get => Record[74]; set => Record[74] = value; }
        public bool IsFireproof    { get => Record[76] != 0; set => Record[76] = value ? (byte)1 : (byte)0; }
        /// <summary>Number of the building, from 0 to 127, which spreads out in time what happens to it.</summary>
        public byte Delay          { get => Record[77]; set => Record[77] = value; }

        // Only houses have what follows. The services go down one a day since the last visit.
        public bool HasWell        { get => Record[63] != 0; set => Record[63] = value ? (byte)1 : (byte)0; }
        /// <summary>Days it still remembers the last tax collector.</summary>
        public byte TaxCoverage    { get => Record[78]; set => Record[78] = value; }
        public byte Dentist        { get => Record[117]; set => Record[117] = value; }
        public byte Water          { get => Record[119]; set => Record[119] = value; }
        public byte Jugglers       { get => Record[108]; set => Record[108] = value; }
        public byte Musicians      { get => Record[109]; set => Record[109] = value; }
        public byte Dancers        { get => Record[111]; set => Record[111] = value; }
        public byte Players        { get => Record[113]; set => Record[113] = value; }
        public byte Entertainment  { get => Record[128]; set => Record[128] = value; }
        public byte School         { get => Record[114]; set => Record[114] = value; }
        public byte Library        { get => Record[115]; set => Record[115] = value; }
        public byte Education      { get => Record[129]; private set => Record[129] = value; }
        public byte Health         { get => Record[130]; private set => Record[130] = value; }
        public byte Physician      { get => Record[110]; set => Record[110] = value; }
        public byte Apothecary     { get => Record[118]; set => Record[118] = value; }
        public byte Mortuary       { get => Record[120]; set => Record[120] = value; }
        /// <summary>How many gods the house can worship.</summary>
        public byte Gods           { get => Record[131]; private set => Record[131] = value; }

        /// <summary>A priest of the god, from 0, passed by.</summary>
        public void Worship(int god, byte service) => Record[FirstGod + god] = service;
        public byte DaysDevolving  { get => Record[132]; set => Record[132] = value; }
        /// <summary>How people in the house feel, from 0 to 100.</summary>
        public int Spirits         { get => (sbyte)Record[194]; set => Record[194] = (byte)value; }
        /// <summary>For how many times it had nothing to eat when the mood changed.</summary>
        public byte Hunger         { get => Record[188]; set => Record[188] = value; }
        /// <summary>Months until people come back after a disease or the frogs drove them out.</summary>
        public int MonthsShut      { get => GetInt(240); set => SetInt(240, value); }
        /// <summary>The people died of a disease, and nobody lives there yet.</summary>
        public bool IsSick         { get => Misfortune == Misfortune.Sickness; set => Misfortune = value ? Misfortune.Sickness : Misfortune.None; }
        /// <summary>What drove the people out of the house.</summary>
        public Misfortune Misfortune { get => (Misfortune)Record[135]; set => Record[135] = (byte)value; }
        /// <summary>The risks grow every month, and at the worst one the people die.</summary>
        public const int WorstRisk = 1000;
        public int MalariaRisk     { get => GetInt(232); set => SetInt(232, Math.Clamp(value, 0, WorstRisk)); }
        public int DiseaseRisk     { get => GetInt(252); set => SetInt(252, Math.Clamp(value, 0, WorstRisk)); }
        /// <summary>At the worst one, a thief leaves the house.</summary>
        public int CrimeRisk       { get => GetInt(228); set => SetInt(228, Math.Clamp(value, 0, WorstRisk)); }
        public byte Magistrate     { get => Record[112]; set => Record[112] = value; }
        /// <summary>The part of the treasury that thieves find in the place.</summary>
        public int Money           { get => GetInt(184); set => SetInt(184, value); }
        /// <summary>What the house paid in taxes this year, in ten thousandths.</summary>
        public int PaidThisYear    { get => GetInt(140); set => SetInt(140, value); }
        public int TaxesPaid       => (PaidThisYear + 5000) / 10000;
        public byte Zookeeper      { get => Record[134]; set => Record[134] = value; }
        /// <summary>Months until the malaria of a house nearby gets there, or zero.</summary>
        public int MonthsToMalaria { get => GetInt(236); set => SetInt(236, value); }
        public int WaterDistance   { get => GetInt(244); set => SetInt(244, value); }
        public int MarshDistance   { get => GetInt(248); set => SetInt(248, value); }
        /// <summary>How many kinds of food there are in the house.</summary>
        public int Foods
        {
            get
            {
                int kinds = 0;
                for (int food = 1; food <= FoodKinds; food++)
                    if (FoodStock(food) > 0) kinds++;
                return kinds;
            }
        }
        public int FoodStock(int food) => Get(FoodsAt + 2 * food);
        public void AddFood(int food, int amount) => Set(FoodsAt + 2 * food, FoodStock(food) + amount);
        public byte FoodsEaten     { get => Record[127]; set => Record[127] = value; }

        /// <summary>Place of a resource in the stocks, as buyers remember it.</summary>
        public static int SlotOf(int resource) => Array.IndexOf(GoodsOrder, resource) is >= 0 and var good ? FoodKinds + good : resource - 1;
        public static int ResourceIn(int slot) => slot >= FoodKinds && slot - FoodKinds < GoodsOrder.Length ? GoodsOrder[slot - FoodKinds] : slot + 1;

        /// <summary>What a house has of one of the goods.</summary>
        public int GoodStock(int resource) => Get(FoodsAt + 2 + 2 * SlotOf(resource));
        public void SetGoodStock(int resource, int amount) => Set(FoodsAt + 2 + 2 * SlotOf(resource), amount);
        /// <summary>The same stocks by place: the foods and then the goods.</summary>
        public int Stock(int slot)                 => Get(FoodsAt + 2 + 2 * slot);
        public void SetStock(int slot, int amount) => Set(FoodsAt + 2 + 2 * slot, amount);

        public int BazaarStock(int resource) => Get(BazaarAt + 2 + 2 * SlotOf(resource));
        /// <summary>Of the goods: for how many buyers more someone wants it.</summary>
        public int Demand(int good)                => Get(DemandAt(good));
        public void SetDemand(int good, int times) => Set(DemandAt(good), times);
        private static int DemandAt(int good)      => good switch { Pottery => 158, Luxuries => 160, Linen => 162, _ => 164 };
        public void AddToBazaar(int resource, int amount) => Set(BazaarAt + 2 + 2 * SlotOf(resource), BazaarStock(resource) + amount);

        public int GranaryStock(int food) => Get(GranaryAt + 2 * food);
        public void AddToGranary(int food, int amount) => Set(GranaryAt + 2 * food, GranaryStock(food) + amount);
        public int GranarySpace    { get => Get(GranaryAt); set => Set(GranaryAt, value); }

        /// <summary>How pleasant the place is, from -100 to 100.</summary>
        public int Desirability    { get => (sbyte)Record[190]; set => Record[190] = (byte)value; }

        public void ForgetServices(bool areKept = false)
        {
            if (TaxCoverage > 0) TaxCoverage--;
            if (!areKept)
                foreach (ref byte service in Record[FirstService..(LastService + 1)])
                    if (service > 0) service--;
            if (!areKept && Zookeeper > 0) Zookeeper--;
            byte gods = 0;
            foreach (byte god in Record.Slice(FirstGod, BuildingCatalog.Gods))
                if (god > 0) gods++;
            Gods = gods;
            Education = (byte)((School > 0 ? 1 : 0) + (Library > 0 ? 1 : 0));
            Health = (byte)((Physician > 0 ? 1 : 0) + (Mortuary > 0 ? 1 : 0));
        }

        // Only the parts of a monument have what follows.
        /// <summary>How high it is: the layers of the step it is at, and six for each one below.</summary>
        public int Height
        {
            get => Record[87] * MonumentPlan.Layers + Record[86];
            set => (Record[87], Record[86]) = value == 0 ? ((byte)0, (byte)0) : ((byte)((value - 1) / MonumentPlan.Layers), (byte)((value - 1) % MonumentPlan.Layers + 1));
        }
        /// <summary>The step it is at, from zero, and the layers of that one.</summary>
        public int Step            => Record[87];
        public byte Layer          { get => Record[86]; set => Record[86] = value; }
        /// <summary>The height of the ramp against the part, or zero.</summary>
        public byte Ramp           { get => Record[89]; set => Record[89] = value; }
        /// <summary>While the ground is prepared, how far that has gone. Afterwards, one if the part is finished.</summary>
        public byte Stage          { get => Record[85]; set => Record[85] = value; }
        /// <summary>Of the first piece of a sphinx: the tasks of its stage that are done, each one a bit.</summary>
        public byte TasksDone      { get => Record[85]; set => Record[85] = value; }
        /// <summary>One bit for each cell whose ground is ready.</summary>
        public byte ReadyCells     { get => Record[91]; set => Record[91] = value; }
        /// <summary>Of the first part: the blocks that the whole monument still needs.</summary>
        public int BlocksLeft      { get => Get(200); set => Set(200, value); }

        /// <summary>Puts a ramp against the part, or takes it away if the height is zero, with what the original keeps to draw it.</summary>
        public void SetRamp(Pyramid plan, int height)
        {
            var seen = height == 0 ? null : plan.RampAt(Level, height);
            Ramp = (byte)height;
            Set(92, seen?.X ?? 0);
            Set(94, seen?.Y ?? 0);
            WriteInt32LittleEndian(Record[104..], seen?.First.ToNumber() ?? 0);
        }

        /// <summary>Of the first part: the end of the works was told.</summary>
        public bool IsAnnounced    { get => Record[128] != 0; set => Record[128] = value ? (byte)1 : (byte)0; }
        /// <summary>Of the way into a monument: its first part.</summary>
        public int Site            { get => Get(18); set => Set(18, value); }

        /// <summary>The size of the monument it is a part of, or the place of the whole among those of the scenario.</summary>
        public byte MonumentSize   { get => Record[84]; set => Record[84] = value; }

        /// <summary>Of a piece of a mausoleum: its stones that are laid, each one a bit.</summary>
        public uint Stones         { get => ReadUInt32LittleEndian(Record[88..]); set => WriteUInt32LittleEndian(Record[88..], value); }
        /// <summary>Of the first piece of a mausoleum: what is ready of all of it.</summary>
        internal MausoleumWorks MausoleumWorks { get => (MausoleumWorks)Record[100]; set => Record[100] = (byte)value; }
        /// <summary>Of a part of a mausoleum: it goes from north to south, as the map was turned when it was built.</summary>
        public bool IsTurned       => Record[112] % 4 == 2;
        internal (int X, int Y) Origin => (ReadInt32LittleEndian(Record[104..]), ReadInt32LittleEndian(Record[108..]));
        /// <summary>Of a part of a mausoleum: where the north corner of the whole is.</summary>
        public void SetOrigin(int x, int y)
        {
            WriteInt32LittleEndian(Record[104..], x);
            WriteInt32LittleEndian(Record[108..], y);
        }

        /// <summary>Of a part of a sun temple, or of the yard of a mausoleum: how far it is, up to <see cref="SunTemple.LastStage"/>.</summary>
        public byte PartStage      { get => Record[88]; set => Record[88] = value; }
        /// <summary>Of the first part of a sun temple: what is ready of all of it.</summary>
        public TempleWorks TempleWorks { get => (TempleWorks)Record[100]; set => Record[100] = (byte)value; }

        /// <summary>Makes it a part of a sun temple or a mausoleum that was just put on the map.</summary>
        /// <param name="place">The one of the whole among the monuments of the scenario.</param>
        public void StartInSite(int part, int place)
        {
            Level        = part;
            MonumentSize = (byte)place;
            Record[96]   = part == 0 ? (byte)1 : (byte)0;
            Sector       = Sector.None;
            IsFireproof  = true;
        }

        // ---- Of a part of a royal tomb.

        /// <summary>Of the first part: the tomb is ready and the cliff hides it.</summary>
        public bool IsTombFinished { get => Record[88] != 0; set => Record[88] = value ? (byte)1 : (byte)0; }
        /// <summary>Who works in the room, or zero.</summary>
        public int RoomWorker      { get => ReadInt32LittleEndian(Record[92..]); set => WriteInt32LittleEndian(Record[92..], value); }
        /// <summary>How far the room is.</summary>
        internal RoomStage RoomStage
        {
            get => (RoomStage)ReadInt32LittleEndian(Record[96..]);
            set
            {
                WriteInt32LittleEndian(Record[96..], (int)value);
                WriteInt32LittleEndian(Record[100..], value is RoomStage.Closed or RoomStage.Ready ? 0 : 1);
            }
        }
        /// <summary>What is left of the work of the stage that the room is in.</summary>
        internal int RoomWork
        {
            get => ReadInt32LittleEndian(Record[(RoomWorkAt + (int)RoomStage * 4)..]);
            set => WriteInt32LittleEndian(Record[(RoomWorkAt + (int)RoomStage * 4)..], value);
        }
        private const int RoomWorkAt = 128;
        /// <summary>Of the first part: the lamps that the tomb has.</summary>
        public int Lamps           { get => ReadInt32LittleEndian(Record[152..]); set => WriteInt32LittleEndian(Record[152..], value); }

        /// <summary>Makes it a part of a royal tomb that was just put on the map.</summary>
        /// <param name="place">The one of the whole among the monuments of the scenario.</param>
        /// <param name="look">Which of the images of the ground it has.</param>
        internal void StartInTomb(int part, int place, TombPart plan, int look)
        {
            const int neighbors = 6;
            Level        = part;
            MonumentSize = (byte)place;
            Sector       = Sector.None;
            IsFireproof  = true;
            RoomStage    = part == 0 ? RoomStage.Digging : RoomStage.Closed;
            WriteInt32LittleEndian(Record[104..], plan.Kind);
            for (int i = 0; i < neighbors; i++) WriteInt32LittleEndian(Record[(108 + i * 4)..], i < plan.Next.Length ? plan.Next[i] : -1);
            for (int i = 1; i <= RoyalTomb.Works; i++) WriteInt32LittleEndian(Record[(RoomWorkAt + i * 4)..], plan.Steps);
            WriteInt32LittleEndian(Record[144..], plan.Side);
            Record[148] = plan.IsFurnished ? (byte)1 : (byte)0;
            Record[156] = (byte)look;
        }

        // ---- Of a part of Abu Simbel.

        /// <summary>The piece of work that the whole is at, which every part knows.</summary>
        internal int CliffStage   { get => ReadInt32LittleEndian(Record[84..]); set => WriteInt32LittleEndian(Record[84..], value); }
        /// <summary>Of the first part: who works there, or zero.</summary>
        internal int CliffWorker  { get => ReadInt32LittleEndian(Record[92..]); set => WriteInt32LittleEndian(Record[92..], value); }
        /// <summary>Of the first part: a scaffold stands.</summary>
        internal bool HasScaffold(int scaffold) => Record[97 + scaffold] != 0;
        internal void SetScaffold(int scaffold, bool stands) => Record[97 + scaffold] = stands ? (byte)1 : (byte)0;

        /// <summary>Of the first part of a monument of Alexandria: the trades that finished their work in this stage, a bit for each.</summary>
        internal byte TradesDone  { get => Record[105]; set => Record[105] = value; }
        /// <summary>Of its first part too: nobody has to work there any more.</summary>
        internal bool IsMonumentDone { get => (Record[100] & 1) != 0; set => Record[100] = (byte)(Record[100] & ~1 | (value ? 1 : 0)); }

        /// <summary>Of a mausoleum: it goes from north to south, as when the map was turned when it was built.</summary>
        internal bool IsMausoleumTurned => (Record[112] / 2 & 1) != 0;

        /// <summary>Makes a part that was just started one of a finished monument from a mission before, with the values of the original.</summary>
        /// <param name="origin">Of a mausoleum: where the north corner of the whole is.</param>
        internal void Inherit((int X, int Y) origin, bool isTurned)
        {
            const int allLamps = 400, mausoleumStage = 3, pavedYard = 2, turned = 2;
            Sequence = -1;
            if (RoyalTomb.OfType(Type) is { } tomb)
            {
                if (tomb.Parts[Level].Kind != TombPart.Fill) RoomStage = RoomStage.Ready;
                if (Level == 0) (IsTombFinished, Lamps) = (true, allLamps);
                Record[157] = 1;
            }
            else if (AlexandrianMonument.OfType(Type) is { } alexandrian)
            {
                PartStage = (byte)alexandrian.Finished;
                if (Level > 0 && alexandrian == AlexandrianMonument.Pharos) return;
                Record[96]     = alexandrian == AlexandrianMonument.Pharos ? (byte)3 : (byte)1;
                Record[104]    = 1;
                IsMonumentDone = true;
            }
            else
            {
                if (Level < Mausoleum.Pieces) Stones = Mausoleum.AllStones;
                else PartStage = pavedYard;
                (Record[96], Record[100], Record[116]) = (mausoleumStage, byte.MaxValue, 1);
                SetOrigin(origin.X, origin.Y);
                if (isTurned) Record[112] = turned;
            }
        }

        /// <summary>Makes it a part of a monument that has just been marked on the ground.</summary>
        public void StartPart(MonumentPlan plan, int part, GroundStage stage)
        {
            Level       = part;
            MonumentSize = (byte)plan.Size;
            Record[88]  = (byte)plan.LastStepOf(part);
            Set(20, 2); // what the original writes for every part
            Sector      = Sector.None;
            Stage       = (byte)stage;
            ReadyCells  = stage == GroundStage.Marked ? (byte)15 : (byte)0;
            IsFireproof = true;
        }

        public bool IsHouse => InUse && Type is >= FirstHouse and <= LastHouse;

        /// <summary>All its cells, with the spaces of a storage yard and the passage of a gatehouse.</summary>
        public (int X, int Y)[] Cells()
        {
            var (x, y) = (X, Y);
            if (Type == BuildingCatalog.Gatehouse) return Gatehouse.CellsOf(isTurned: Side == 1).Select(cell => (x + cell.X, y + cell.Y)).ToArray();
            return GameData.Cells.Square(x, y, Type == BuildingCatalog.StorageYard ? BuildingCatalog.Find(Type)!.Size : Size);
        }

        /// <summary>Of a temple complex: the first hall answers for this one, which has no workers nor priests.</summary>
        public bool IsAnotherHall => TempleComplex.Has(Type) && Previous != 0;

        /// <summary>Only for <see cref="BuildingStore.New(int)"/>: the loops over the buildings do not reach a record that something else puts in use.</summary>
        public void Create()
        {
            Record.Clear();
            Record[0] = Record[1] = 1; // in use, and owned by the player
        }

        public void MoveTo(int x, int y, CityMap map)
        {
            (X, Y) = (x, y);
            WriteInt32LittleEndian(Record[12..], map.GridCell(x, y));
        }

        public void Create(int type, int x, int y, int size, CityMap map)
        {
            (Type, Size) = (type, (byte)size);
            IsFireproof  = BuildingCatalog.Fireproof.Contains(type);
            MoveTo(x, y, map);
            Delay = (byte)(map.RandomAt(x, y) & 0x7f);
            // Values the original gives everything new.
            if (type is >= FirstHouse and <= LastHouse)
            {
                Sector = Sector.None;
                Set(194, 70);
                Set(228, 25);
                Set(244, 29);
                Set(248, 46);
            }
            else Set(194, 50);
            Output = BuildingCatalog.ResourceOf(type);
            if (type == BuildingCatalog.Potter) Level = PotterLevel;
            if (type == BuildingCatalog.Brewery) Level = BreweryLevel;
            if (type == BuildingCatalog.PapyrusMaker) Level = PapyrusLevel;
            if (type is BuildingCatalog.ScribalSchool or BuildingCatalog.Library) Level = SchoolLevel;
            if (type == BuildingCatalog.SenetHouse) Level = SenetLevel;
            if (type == BuildingCatalog.Mortuary) Level = MortuaryLevel;
            if (type == BuildingCatalog.Weaponsmith) Level = WeaponsmithLevel;
            if (type == BuildingCatalog.Weaver) Level = WeaverLevel;
            if (type == BuildingCatalog.ChariotMaker) Level = ShipwrightLevel;
            if (type == BuildingCatalog.Brickworks)
            {
                Level = PotterLevel;
                Set(206, StrawLevel);
            }
            if (type == BuildingCatalog.Jeweler) Level = JewelerLevel;
            if (type == BuildingCatalog.PaintMaker) Level = PaintLevel;
            if (type == BuildingCatalog.LampMaker)
            {
                Level = LampLevel;
                Set(206, LampOther);
            }
            if (type == BuildingCatalog.ArtisansGuild)
            {
                Level = ArtisansLevel;
                Set(206, PotterLevel);
            }
            if (type == BuildingCatalog.Shipwright) Level = ShipwrightLevel;
            if (type == BuildingCatalog.CattleRanch) Level = StrawLevel;
            if (type == BuildingCatalog.Zoo)
            {
                Level = ZooLevel;
                Set(206, StrawLevel);
            }
            if (type == BuildingCatalog.Recruiter)
            {
                Level = RecruiterLevel;
                Set(206, RecruiterOther);
            }
            if (BuildingCatalog.IsPalace(type)) Level = PalaceLevel;
            if (Shore.Find(map.ImageAt(x, y)) is { } shore && shore.Type == type) Side = shore.Side;
            if (Statues.Find(map.ImageAt(x, y)) is { } statue && statue.Type == type) Side = statue.Look;
            if (type == BuildingCatalog.WaterLift) Side = Lifts.Find(map.ImageAt(x, y)) ?? 0;
            if (BuildingCatalog.CanMirror(type) && map.IsMirrored(x, y)) Side |= MirrorFlag;
            if (type == BuildingCatalog.Granary)
            {
                Record[68]   = 1;
                GranarySpace = GranaryCapacity;
            }
        }

        public void Delete() => Record.Clear();

        private int GetInt(int at) => ReadInt32LittleEndian(Record[at..]);
        private void SetInt(int at, int value) => WriteInt32LittleEndian(Record[at..], value);
        private int Get(int at) => ReadInt16LittleEndian(Record[at..]);
        private void Set(int at, int value) => WriteInt16LittleEndian(Record[at..], (short)value);
    }
}
