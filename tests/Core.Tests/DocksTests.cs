using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

public class DocksTests
{
    private const int Size = 40, Border = (CityMap.GridSize - Size) / 2, North = 20, South = 27, Sand = 321, Water = 100, Coast = 101;
    private const int Papyrus = 23, Bricks = 12, Workers = 12, Abroad = 1;

    private static readonly BuildingModels Models = BuildingModels.Parse("72,Storage Yard,{,50,-5,2,2,3,6,0,0,0,0,}\n75,Dock,{,100,-12,2,2,6,12,0,0,0,0,}\n");

    private readonly SavedCity _city = NewCity();
    private readonly CityLife _life;
    private readonly Construction _construction;
    private readonly Storage _storage;
    private readonly Building _yard;

    public DocksTests()
    {
        _life = new CityLife(_city, Models, seed: 1);
        _construction = new Construction(_city.Map, Models, _city) { RiverEntry = _city.Scenario.RiverEntry, Rules = new TestRules { HasAllDocks = () => _life.Site.HasAllDocks } };
        _construction.Settled += _life.Site.OnBuilt;
        _city.Funds = 5000;
        _storage = new Storage(new CityScene(_city, Models, new Random(1)));
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.StorageYard, 20, 11));
        _yard = _city.Buildings().Single(b => b.Type == BuildingCatalog.StorageYard);
    }

    private static int Cell(int x, int y) => (y + Border) * CityMap.GridSize + x + Border;

    /// <summary>
    /// A river from side to side, a pond, a road along the north of the city that goes down to the river, and a city that
    /// buys papyrus and sells bricks by sea.
    /// </summary>
    private static SavedCity NewCity()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        foreach (var (at, value) in new[] { (908, 0), (910, 10), (912, Size - 1), (914, 10), (948, 0), (950, 24), (952, Size - 1), (954, 24) })
            BitConverter.TryWriteBytes(file[75].AsSpan(at), (short)value);
        BitConverter.TryWriteBytes(file[37], -100);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                bool isWater = y is >= North and <= South || x is >= 5 and <= 12 && y is >= 30 and <= 37;
                bool isRoad  = y == 10 || x == 19 && y is > 10 and < North;
                BitConverter.TryWriteBytes(file[7].AsSpan(Cell(x, y) * 4), 14253 + (isRoad ? 1022 : !isWater ? Sand : y == North ? Coast : Water));
                file[8][Cell(x, y)] = CityMap.SingleCell;
                BitConverter.TryWriteBytes(file[10].AsSpan(Cell(x, y) * 4), (int)(isRoad ? Terrain.Road : isWater ? Terrain.Water : 0));
            }
        var record = file[50].AsSpan(Abroad * TradeCity.Size, TradeCity.Size);
        (record[0], record[2], record[3], record[4], record[88]) = (1, (byte)CityKind.EgyptianTrading, 31, Abroad, 1);
        record[6 + Papyrus] = record[42 + Bricks] = 1;
        foreach (int resource in new[] { Papyrus, Bricks })
        {
            BitConverter.TryWriteBytes(file[114].AsSpan((Abroad * Commerce.Resources + resource) * 4), (ushort)15);
            BitConverter.TryWriteBytes(file[53].AsSpan(resource * 8), 100);
            BitConverter.TryWriteBytes(file[53].AsSpan(resource * 8 + 4), 80);
        }
        return SavedCity.From(file)!;
    }

    private BuildResult Build(int type, int x, int y)
    {
        _construction.Preview(BuildTool.For(BuildingCatalog.Find(type)!), (x, y), (x, y));
        return _construction.Commit();
    }

    private Building Dock => _city.Buildings().Single(b => b.Type == BuildingCatalog.Dock);

    /// <summary>A dock with everyone at work, whatever the people of the city.</summary>
    private void Pass(int days)
    {
        for (int step = 0; step < days * 51; step++)
        {
            foreach (var each in _city.Buildings().Where(b => b.Type is BuildingCatalog.Dock or BuildingCatalog.StorageYard))
            {
                var building = each;
                building.Workers = building.Type == BuildingCatalog.Dock ? Workers : 6;
            }
            _life.Advance();
        }
    }

    private void OpenRoute()
    {
        var city = _city.Commerce.Cities.Single();
        Assert.True(_city.Commerce.Open(city, _city));
    }

    private Figure[] FiguresOf(int type) => _city.Figures().Where(f => f.Type == type).ToArray();

    [Theory]
    [InlineData(20, North - 2, 2)] // land to the north
    [InlineData(20, South, 0)]
    [InlineData(20, North - 3, null)]
    [InlineData(20, North, null)]
    public void DocksGoOnAStraightShore(int x, int y, int? side)
    {
        Assert.Equal(side == null ? BuildResult.WrongSite : BuildResult.Done, side == 2 ? Build(BuildingCatalog.Dock, x, y) : Relaxed(x, y));
        if (side == null) return;
        Assert.Equal(side, Dock.Side);
        Assert.Equal(Shore.ImageOf(BuildingCatalog.Dock, side.Value), _city.Map.ImageAt(x, y));
        Assert.Equal(3, Enumerable.Range(0, 9).Count(i => _city.Map.TerrainAt(x + i % 3, y + i / 3) == (Terrain.Building | Terrain.Water)));

        BuildResult Relaxed(int atX, int atY) => Build(BuildingCatalog.Dock, atX, atY) is var result && result == BuildResult.NoRoad ? BuildResult.Done : result;
    }

    [Fact]
    public void DocksMustBeWithinReachOfTheRiver() => Assert.Equal(BuildResult.NoRiver, Build(BuildingCatalog.Dock, 7, 28));

    [Fact]
    public void TheWaterComesBackWhenADockIsCleared()
    {
        var before = _city.Map.Copy();
        Build(BuildingCatalog.Dock, 20, North - 2);
        // Another construction does not know what was there.
        var later = new Construction(_city.Map, Models, _city);
        later.Settled += _life.Site.OnBuilt;
        later.Preview(BuildTool.Clear, (21, North - 1), (21, North - 1));
        later.Commit();

        Assert.DoesNotContain(_city.Buildings(), b => b.Type == BuildingCatalog.Dock);
        for (int x = 20; x < 23; x++) Assert.Equal(before.CellAt(x, North), _city.Map.CellAt(x, North));
        Assert.Equal((Terrain)0, _city.Map.TerrainAt(21, North - 1));
    }

    [Fact]
    public void ThereAreAsManyDockersAsTheWorkersAllow()
    {
        Build(BuildingCatalog.Dock, 20, North - 2);
        Pass(5);
        Assert.Equal(Docks.Most, FiguresOf(Docks.Docker).Length);
        Assert.True(Dock.HasRiver);
        Assert.Empty(FiguresOf(Ships.Ship)); // the route is closed
    }

    [Fact]
    public void ShipsBringAndTakeGoodsAndThenLeave()
    {
        Build(BuildingCatalog.Dock, 20, North - 2);
        OpenRoute();
        _storage.Add(_yard, Papyrus, 1000);
        _city.Commerce.SetOrder(Papyrus, TradeOrder.Export);
        _city.Commerce.SetLevel(Papyrus, 2);
        _city.Commerce.SetOrder(Bricks, TradeOrder.Import);
        _city.Commerce.SetLevel(Bricks, 6);
        int funds = _city.Funds;

        Pass(2);
        var ship = Assert.Single(FiguresOf(Ships.Ship));
        Assert.Equal(ship.Id, _city.Commerce.Cities.Single().Trader(0));
        bool wasMoored = false;
        for (int day = 0; day < 60 && ship.InUse; day++)
        {
            Pass(1);
            wasMoored |= Ships.IsAt(ship) && Dock.Ship == ship.Id && ship.At == (22, North + 1);
        }

        Assert.True(wasMoored);
        Assert.False(ship.InUse && ship.Action != Ships.Leaving);
        Assert.Equal(200, _storage.StockOf(Papyrus));
        Assert.Equal(600, _storage.StockOf(Bricks)); // although the three dockers were on the way at once
        Assert.Equal(funds + 8 * 80 - _storage.StockOf(Bricks), _city.Funds);
        Assert.Equal(8, _city.Commerce.TradedWith(_city.Commerce.Cities.Single(), Papyrus));
    }

    [Theory]
    [InlineData(StoreUsers.Ships, 1000, 0)]
    [InlineData(StoreUsers.Caravans, 200, 600)]
    public void ShipsOnlyTradeWithTheYardsThatLetThemIn(StoreUsers barred, int papyrus, int bricks)
    {
        Build(BuildingCatalog.Dock, 20, North - 2);
        OpenRoute();
        _life.StoresChooseUsers = true;
        _city.OrdersOf(_yard)!.Barred = barred;
        _storage.Add(_yard, Papyrus, 1000);
        _city.Commerce.SetOrder(Papyrus, TradeOrder.Export);
        _city.Commerce.SetLevel(Papyrus, 2);
        _city.Commerce.SetOrder(Bricks, TradeOrder.Import);
        _city.Commerce.SetLevel(Bricks, 6);
        Pass(60);
        Assert.Equal((papyrus, bricks), (_storage.StockOf(Papyrus), _storage.StockOf(Bricks)));
    }

    [Fact]
    public void AShipLeavesWhenAWholeLoadFitsNowhere()
    {
        Build(BuildingCatalog.Dock, 20, North - 2);
        OpenRoute();
        _storage.Add(_yard, Bricks, 8 * Storage.Capacity - 80);
        _city.Commerce.SetOrder(Bricks, TradeOrder.Import);
        _city.Commerce.SetLevel(Bricks, 60);
        Pass(2);
        var ship = Assert.Single(FiguresOf(Ships.Ship));
        for (int day = 0; day < 60 && ship.InUse && ship.Action != Ships.Leaving; day++) Pass(1);

        Assert.False(ship.InUse && ship.Action != Ships.Leaving);
        Assert.Equal(8 * Storage.Capacity - 80, _storage.StockOf(Bricks));
    }

    [Fact]
    public void ADockWithoutWorkersGetsNoShips()
    {
        Build(BuildingCatalog.Dock, 20, North - 2);
        OpenRoute();
        for (int step = 0; step < 51 * 40; step++) _life.Advance();
        Assert.Empty(FiguresOf(Ships.Ship));
    }

    [Fact]
    public void AShipWhoseDockIsGoneLeaves()
    {
        Build(BuildingCatalog.Dock, 20, North - 2);
        OpenRoute();
        _storage.Add(_yard, Papyrus, 2000);
        _city.Commerce.SetOrder(Papyrus, TradeOrder.Export);
        for (int day = 0; day < 40 && !FiguresOf(Ships.Ship).Any(Ships.IsAt); day++) Pass(1);
        Assert.Contains(FiguresOf(Ships.Ship), Ships.IsAt);

        _construction.Preview(BuildTool.Clear, (21, North - 1), (21, North - 1));
        _construction.Commit();
        Pass(1);
        Assert.DoesNotContain(FiguresOf(Ships.Ship), Ships.IsAt);
        Assert.Empty(FiguresOf(Docks.Docker));
        Pass(20);
        Assert.Empty(FiguresOf(Ships.Ship));
    }

    [Fact]
    public void TheDockAndTheShipTellWhatTheyDo()
    {
        Build(BuildingCatalog.Dock, 20, North - 2);
        OpenRoute();
        Pass(1);
        Assert.Equal(new GameTextLine(101, 9), Assert.IsType<GameTextLine>(_life.Records.ReportOn(21, North - 1).Text.Single().Parts[0]));
        _storage.Add(_yard, Papyrus, 2000);
        _city.Commerce.SetOrder(Papyrus, TradeOrder.Export);
        for (int day = 0; day < 40 && !FiguresOf(Ships.Ship).Any(Ships.IsAt); day++) Pass(1);
        Assert.Equal(new GameTextLine(101, 5), Assert.IsType<GameTextLine>(_life.Records.ReportOn(21, North - 1).Text.Single().Parts[0]));
        var at = FiguresOf(Ships.Ship).Single(Ships.IsAt).At;
        Assert.Contains(new GameTextLine(129, 7), _life.Records.ReportOn(at.X, at.Y).People[0].Lines.SelectMany(line => line.Parts).OfType<GameTextLine>());
    }
}
