using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

public class BridgesTests
{
    private const int Size = 40, Border = (CityMap.GridSize - Size) / 2, Sand = 321, Water = 100, Cost = 40, Traveler = 1;

    private static readonly BuildingModels Models = BuildingModels.Parse("82,Low Bridge,{,40,0,0,0,0,0,0,0,0,0,}\n");
    private static readonly BuildTool Tool = BuildTool.For(BuildingCatalog.Find(BuildingCatalog.LowBridge)!);

    private readonly SavedCity _city;
    private readonly Construction _construction;

    public BridgesTests() : this(NewCity()) { }

    private BridgesTests(SavedCity city)
    {
        _city = city;
        _construction = new Construction(_city.Map, Models, _city) { Rules = new TestRules { IsOccupied = (x, y) => _city.FiguresAt(x, y).Any() } };
        _city.Funds = 1000;
    }

    private static int Cell(int x, int y) => (y + Border) * CityMap.GridSize + x + Border;

    /// <summary>A river 5 cells wide from north to south that gets one wider below, with a stream 3 wide out of it to the west, above.</summary>
    private static SavedCity NewCity()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                bool isWater = x is >= 20 and <= 24 || x == 25 && y >= 30 || x < 20 && y is >= 5 and <= 7;
                BitConverter.TryWriteBytes(file[7].AsSpan(Cell(x, y) * 4), 14253 + (isWater ? Water : Sand));
                file[8][Cell(x, y)] = CityMap.SingleCell;
                BitConverter.TryWriteBytes(file[10].AsSpan(Cell(x, y) * 4), (int)(isWater ? Terrain.Water : 0));
            }
        return SavedCity.From(file)!;
    }

    private BuildResult Build(int x, int y) => Use(Tool, x, y);
    private BuildResult Use(BuildTool tool, int x, int y)
    {
        _construction.Preview(tool, (x, y), (x, y));
        return _construction.Commit();
    }

    private int[] Pieces(params (int X, int Y)[] cells) => cells.Select(at => (int)_city.Map.BridgeAt(at.X, at.Y)).ToArray();
    private static (int X, int Y)[] Across(int y) => Enumerable.Range(20, 5).Select(x => (x, y)).ToArray();

    [Theory]
    [InlineData(20)] // from either bank
    [InlineData(24)]
    public void BridgesCrossTheRiverAndCostByTheCell(int start)
    {
        Assert.Equal(BuildResult.Done, Build(start, 15));

        Assert.Equal([1, 2, 2, 2, 3], Pieces(Across(15)));
        Assert.Equal(1000 - 5 * Cost, _city.Funds);
        Assert.All(Across(15), at => Assert.Equal(Terrain.Water | Terrain.Road, _city.Map.TerrainAt(at.X, at.Y)));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(7)]
    public void TheOtherWayTheyHaveOtherPieces(int start)
    {
        Assert.Equal(BuildResult.Done, Build(10, start));

        Assert.Equal([6, 5, 4], Pieces((10, 5), (10, 6), (10, 7)));
    }

    [Theory]
    [InlineData(20, 35)] // too wide
    [InlineData(22, 15)] // the middle of the river
    [InlineData(10, 15)] // land
    [InlineData(20, 7)]  // where the stream joins the river
    public void ElsewhereThereIsNoBridge(int x, int y)
    {
        Assert.Equal(BuildResult.WrongSite, Build(x, y));
        Assert.Equal(1000, _city.Funds);
    }

    [Fact]
    public void TreesOnTheOtherBankAreInTheWay()
    {
        _city.Map.SetCell(25, 15, _city.Map.CellAt(25, 15) with { Terrain = Terrain.Tree });

        Assert.Equal(BuildResult.WrongSite, Build(20, 15));
    }

    [Fact]
    public void PeopleCrossThemAndShipsDoNot()
    {
        Assert.Null(Paths.Find(_city.Map, (15, 15), (30, 15)));
        Assert.True(_city.Map.CanSail(22, 15));

        Build(20, 15);

        Assert.Equal(15, Paths.Find(_city.Map, (15, 15), (30, 15))!.Length);
        Assert.False(_city.Map.CanSail(22, 15));
        Assert.Null(Paths.Find(_city.Map, (22, 10), (22, 20), _city.Map.CanSail));
    }

    [Fact]
    public void WhoeverCrossesGoesUpAndDownAgain()
    {
        Build(20, 15);
        var walking = new Walking(new CityScene(_city, Models, new Random(1)));
        var figure  = walking.Appear(Traveler, (15, 15), FigureAction.Roaming)!.Value;
        Assert.True(walking.Head(figure, (35, 15)));

        var heights = new List<int>();
        while (walking.Walk(figure))
        {
            Assert.False(figure.IsHidden);
            heights.Add(figure.Height);
        }

        Assert.Equal(0, heights[0]);
        Assert.Equal(27, heights.Max());
        Assert.Equal(0, heights[^1]);
        Assert.All(heights.Zip(heights.Skip(1)), pair => Assert.InRange(pair.Second - pair.First, -1, 1));
    }

    [Fact]
    public void ClearingAnyCellTakesTheWholeBridge()
    {
        Build(20, 15);
        int before = _city.Funds;

        _construction.Preview(BuildTool.Clear, (22, 15), (22, 15));
        Assert.Equal(Doubt.Bridge, _construction.Doubt);
        _construction.Preview(BuildTool.Clear, (22, 15), (22, 15), Doubt.None);
        Assert.Equal(BuildResult.Blocked, _construction.Commit());
        Assert.Equal([1, 2, 2, 2, 3], Pieces(Across(15)));
        Assert.Equal(BuildResult.Done, Use(BuildTool.Clear, 22, 15));

        Assert.Equal([0, 0, 0, 0, 0], Pieces(Across(15)));
        Assert.All(Across(15), at => Assert.Equal(Terrain.Water, _city.Map.TerrainAt(at.X, at.Y)));
        Assert.Equal(before - Models.ClearCost, _city.Funds);
    }

    [Fact]
    public void NobodyClearsABridgeWithPeopleOnIt()
    {
        Build(20, 15);
        new Walking(new CityScene(_city, Models, new Random(1))).Appear(Traveler, (23, 15), FigureAction.Roaming);

        Assert.Equal(BuildResult.BusyBridge, Use(BuildTool.Clear, 21, 15));

        Assert.Equal([1, 2, 2, 2, 3], Pieces(Across(15)));
    }

    [Fact]
    public void UndoingGivesTheWaterBack()
    {
        Build(20, 15);
        _construction.Undo();

        Assert.Equal([0, 0, 0, 0, 0], Pieces(Across(15)));
        Assert.Equal(1000, _city.Funds);
    }

    [Fact]
    public void SavedGamesKeepThem()
    {
        Build(20, 15);
        string path = Path.GetTempFileName();
        _city.Save(path);
        var again = SavedCity.Load(path)!;
        File.Delete(path);

        Assert.Equal(1, again.Map.BridgeAt(20, 15));
        Assert.Equal(3, again.Map.BridgeAt(24, 15));
    }
}
