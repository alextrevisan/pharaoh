using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

public class CommerceTests
{
    private const int Size = 40, Border = (CityMap.GridSize - Size) / 2, Papyrus = 23, Bricks = 12, YardRow = 11;
    private const int Ours = 0, Partner = 1, Distant = 2, SeaPartner = 3;

    private static readonly BuildingModels Models = BuildingModels.Parse("72,Storage Yard,{,50,-5,2,2,3,6,0,0,0,0,}\n");

    private readonly SavedCity _city = NewCity();
    private readonly CityLife _life;
    private readonly Storage _storage;
    private readonly Building _yard;

    public CommerceTests()
    {
        _life = new CityLife(_city, Models, seed: 1);
        _city.Funds = 5000;
        _storage = new Storage(new CityScene(_city, Models, new Random(1)));
        _yard = _city.BuildingStore.New()!.Value;
        _yard.Create(BuildingCatalog.StorageYard, 20, YardRow, 1, _city.Map);
        _city.BuildingStore.SetAt(20, YardRow, _yard.Id);
        for (int i = 0; i < 9; i++) BitConverter.TryWriteBytes(_city.File[10].AsSpan(Cell(20 + i % 3, YardRow + i / 3) * 4), (int)Terrain.Building);
        _storage.Build(_yard);
    }

    private static int Cell(int x, int y) => (y + Border) * CityMap.GridSize + x + Border;

    /// <summary>A road on row 10 from side to side, where caravans come in and leave, and four cities.</summary>
    private static SavedCity NewCity()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        foreach (var (at, value) in new[] { (908, 0), (910, 10), (912, Size - 1), (914, 10) }) BitConverter.TryWriteBytes(file[75].AsSpan(at), (short)value);
        BitConverter.TryWriteBytes(file[37], -100);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                BitConverter.TryWriteBytes(file[7].AsSpan(Cell(x, y) * 4), 14253 + (y == 10 ? 1022 : 321));
                file[8][Cell(x, y)] = CityMap.SingleCell;
                if (y == 10) BitConverter.TryWriteBytes(file[10].AsSpan(Cell(x, y) * 4), (int)Terrain.Road);
            }
        AddCity(file, Ours, CityKind.Ours);
        AddCity(file, Partner, CityKind.EgyptianTrading, buys: Papyrus, sells: Bricks, quota: 25);
        AddCity(file, Distant, CityKind.Egyptian, buys: Papyrus, quota: 25);
        AddCity(file, SeaPartner, CityKind.ForeignTrading, buys: Papyrus, quota: 40);
        file[50][SeaPartner * TradeCity.Size + 88] = 1;
        SetPrice(Papyrus, 200, 165);
        SetPrice(Bricks, 105, 80);
        return SavedCity.From(file)!;

        void SetPrice(int resource, int buyer, int seller)
        {
            BitConverter.TryWriteBytes(file[53].AsSpan(resource * 8), buyer);
            BitConverter.TryWriteBytes(file[53].AsSpan(resource * 8 + 4), seller);
        }
    }

    private static void AddCity(SaveFile file, int number, CityKind kind, int buys = 0, int sells = 0, int quota = 0)
    {
        var record = file[50].AsSpan(number * TradeCity.Size, TradeCity.Size);
        (record[0], record[2], record[3], record[4]) = (1, (byte)kind, (byte)(30 + number), (byte)number);
        if (buys != 0) record[6 + buys] = 1;
        if (sells != 0) record[42 + sells] = 1;
        BitConverter.TryWriteBytes(record[78..], (short)550);
        BitConverter.TryWriteBytes(record[86..], (short)(number + 10));
        foreach (int resource in new[] { buys, sells })
            if (resource != 0) BitConverter.TryWriteBytes(file[114].AsSpan((number * Commerce.Resources + resource) * 4), (ushort)quota);
    }

    private TradeCity City(int number) => _city.Commerce.Cities.Single(city => city.Number == number);
    private void Open(int number) => Assert.True(_city.Commerce.Open(City(number), _city));

    private void Pass(int days)
    {
        for (int i = 0; i < days * CityClock.StepsPerDay; i++) _life.Advance();
    }

    [Fact]
    public void OnlyTradingCitiesArePartners()
    {
        Assert.Equal([Partner, SeaPartner], _city.Commerce.Partners.Select(city => city.Number));
        Assert.True(_city.Commerce.CanSell(Papyrus));
        Assert.True(_city.Commerce.CanBuy(Bricks));
        Assert.False(_city.Commerce.CanBuy(Papyrus));
        Assert.False(_city.Commerce.Open(City(Distant), _city));
    }

    [Fact]
    public void OpeningARouteIsPaidOnce()
    {
        Open(Partner);
        Assert.False(_city.Commerce.Open(City(Partner), _city));
        Assert.Equal(5000 - 550, _city.Funds);
        Assert.Equal(550, _city.Accounts.ThisYear(Entry.Construction));
        Assert.True(City(Partner).IsOpen);
        Assert.Equal(1, _city.File[142][(Partner + 10) * 98 + 27]);
    }

    [Fact]
    public void NobodyComesWhileTheRouteIsClosed()
    {
        Pass(10);
        Assert.Empty(_city.Figures());
    }

    [Fact]
    public void CaravansBuyWhatIsOverTheLevel()
    {
        _storage.Add(_yard, Papyrus, 1200);
        _city.Commerce.SetOrder(Papyrus, TradeOrder.Export);
        _city.Commerce.SetLevel(Papyrus, 3);
        Open(Partner);
        Pass(60);
        Assert.Equal(300, _storage.StockOf(Papyrus));
        Assert.Equal(9 * 165, _city.Accounts.ThisYear(Entry.Exports));
        Assert.Equal(9, _city.Commerce.TradedWith(City(Partner), Papyrus));
        Assert.Equal(9 * 165, _city.Commerce.ProfitWith(City(Partner)));
        Assert.Equal(9 / 25.0, _city.Commerce.ShareTraded(City(Partner), isExport: true));
        Assert.Equal(0, _city.Commerce.ShareTraded(City(Partner), isExport: false));
    }

    [Theory]
    [InlineData(StoreUsers.Caravans, 1200, 0)]
    [InlineData(StoreUsers.Ships, 300, 1000)]
    public void CaravansOnlyTradeWithTheYardsThatLetThemIn(StoreUsers barred, int papyrus, int bricks)
    {
        _life.StoresChooseUsers = true;
        _city.AddOrders(_yard, Enumerable.Range(0, StorageOrders.Resources).ToArray());
        _city.OrdersOf(_yard)!.Barred = barred;
        _storage.Add(_yard, Papyrus, 1200);
        _city.Commerce.SetOrder(Papyrus, TradeOrder.Export);
        _city.Commerce.SetLevel(Papyrus, 3);
        _city.Commerce.SetOrder(Bricks, TradeOrder.Import);
        _city.Commerce.SetLevel(Bricks, 10);
        Open(Partner);
        Pass(90);
        Assert.Equal((papyrus, bricks), (_storage.StockOf(Papyrus), _storage.StockOf(Bricks)));
    }

    [Fact]
    public void CaravansSellUpToTheLevel()
    {
        _city.Commerce.SetOrder(Bricks, TradeOrder.Import);
        _city.Commerce.SetLevel(Bricks, 10);
        Open(Partner);
        Pass(60);
        Assert.Equal(1000, _storage.StockOf(Bricks));
        Assert.Equal(10 * 105, _city.Accounts.ThisYear(Entry.Imports));
        Assert.Equal(-10 * 105, _city.Commerce.ProfitWith(City(Partner)));
        Assert.Equal(10 / 25.0, _city.Commerce.ShareTraded(City(Partner), isExport: false));
    }

    [Theory]
    [InlineData(TradeOrder.None, false)]
    [InlineData(TradeOrder.Import, false)]
    [InlineData(TradeOrder.Export, true)]
    public void WhatIsNotForExportStays(TradeOrder order, bool isStockpiled)
    {
        _storage.Add(_yard, Papyrus, 800);
        _city.Commerce.SetOrder(Papyrus, order);
        _city.Commerce.SetStockpiled(Papyrus, isStockpiled);
        Open(Partner);
        Pass(60);
        Assert.Equal(800, _storage.StockOf(Papyrus));
    }

    [Fact]
    public void TheQuotaLastsUntilTheYearEnds()
    {
        var city = City(Partner);
        BitConverter.TryWriteBytes(_city.File[114].AsSpan((Partner * Commerce.Resources + Papyrus) * 4), (ushort)2);
        _storage.Add(_yard, Papyrus, 800);
        _city.Commerce.SetOrder(Papyrus, TradeOrder.Export);
        Open(Partner);
        Pass(60);
        Assert.Equal(600, _storage.StockOf(Papyrus));
        Pass(CityClock.DaysPerMonth * CityClock.MonthsPerYear - 60);
        Assert.Equal(0, _city.Commerce.TradedWith(city, Papyrus));
        Pass(60);
        Assert.Equal(400, _storage.StockOf(Papyrus));
    }

    [Fact]
    public void ACityHasAFewCaravansAtATimeAndTheyLeave()
    {
        Open(Partner);
        Open(SeaPartner);
        Pass(12);
        var leaders = _city.Figures().Where(figure => figure.Type == Caravans.Leader).ToArray();
        Assert.Equal(2, leaders.Length); // by the average of the quotas, and none for the sea route
        Assert.Equal(4, _city.Figures().Count(figure => figure.Type == Caravans.Donkey));
        Assert.All(leaders, leader => Assert.Equal(Partner, leader.TradeCity));

        _city.File[50][Partner * TradeCity.Size + 5] = 0; // closed by an event
        Pass(60);
        Assert.Empty(_city.Figures());
        Assert.All(Enumerable.Range(0, TradeCity.Slots), slot => Assert.Equal(0, City(Partner).Trader(slot)));
    }

    [Fact]
    public void ACityThatLosesItsCaravansSendsOthers()
    {
        Open(Partner);
        Pass(12);
        foreach (var figure in _city.Figures().ToArray()) _city.FigureStore.Delete(figure); // killed by the enemy
        Assert.All(Enumerable.Range(0, TradeCity.Slots), slot => Assert.Equal(0, City(Partner).Trader(slot)));

        Pass(12);

        Assert.Equal(2, _city.Figures().Count(figure => figure.Type == Caravans.Leader));
    }

    [Fact]
    public void TheCaravansThatWereLostAreForgottenWhenACityIsLoaded()
    {
        Open(Partner);
        Pass(12);
        var before = City(Partner).Trader(0);
        City(Partner).SetTrader(2, 900); // an older version forgot to take away the dead

        _ = new CityLife(_city, BuildingModels.Parse(""), seed: 1);

        Assert.Equal(before, City(Partner).Trader(0));
        Assert.Equal(0, City(Partner).Trader(2));
    }

    [Fact]
    public void WhatCanBeTradedNowDependsOnTheOpenRoutes()
    {
        Assert.False(_city.Commerce.CanBuy(Bricks, isOpen: true));
        Open(Partner);
        Assert.True(_city.Commerce.CanBuy(Bricks, isOpen: true));
        Assert.True(_city.Commerce.CanSell(Papyrus, isOpen: true));
        Assert.Contains(Bricks, _life.Records.Goods);
        Assert.Contains(Papyrus, _life.Records.Goods);
    }

    [Theory]
    [InlineData(13787)]
    [InlineData(14326)] // some files number the same image further
    public void TheMapShowsCitiesAndRegions(int image)
    {
        var map = _city.File[142];
        Mark(Partner + 10, 1, 489, image);
        Mark(30, 2, 520, 0);
        map[30 * 98 + 25] = 7;
        Mark(31, 1, 600, image); // of no city

        var marks = _city.Commerce.Marks.ToArray();
        Assert.Equal(2, marks.Length);
        Assert.Equal((489, 350, Partner), (marks[0].X, marks[0].Y, marks[0].City!.Value.Number));
        Assert.Equal(new GameImage("Pharaoh_General", 2080), marks[0].Image);
        Assert.Null(marks[1].City);
        Assert.Equal(7, marks[1].Name);

        void Mark(int number, byte type, short x, int picture)
        {
            int at = number * 98;
            (map[at], map[at + 1]) = (type, 1);
            BitConverter.TryWriteBytes(map.AsSpan(at + 4), x);
            BitConverter.TryWriteBytes(map.AsSpan(at + 6), (short)350);
            BitConverter.TryWriteBytes(map.AsSpan(at + 12), (short)picture);
        }
    }

    [Fact]
    public void ARouteHasTheWayOnTheMap()
    {
        var path = _city.File[143].AsSpan(Partner * 324, 324);
        BitConverter.TryWriteBytes(path[8..], (ushort)508);
        BitConverter.TryWriteBytes(path[10..], (ushort)382);
        BitConverter.TryWriteBytes(path[14..], (ushort)520);
        BitConverter.TryWriteBytes(path[16..], (ushort)399);
        path[321] = 2;
        Assert.Equal([(508, 382), (520, 399)], _city.Commerce.PathOf(City(Partner)));
        Assert.Empty(_city.Commerce.PathOf(City(SeaPartner)));
    }

    [Fact]
    public void NoCaravanComesDuringAStorm()
    {
        Open(Partner);
        _city.SetTradeDelay(isBySea: false, 12);
        Pass(11);
        Assert.Empty(_city.Figures());
        Pass(12);
        Assert.NotEmpty(_city.Figures());
    }
}
