using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

public class ConstructionTests
{
    private const int Size  = 12;
    private const int Sand  = 14453 + 121; // 321 in Pharaoh_Terrain
    private const int Shift = 14253;       // from the index in Pharaoh_Terrain to the number

    private static readonly BuildingModels Models = new();
    private static readonly (int Clear, int Road, int House) Costs = (2, 4, 10);

    private class Purse : ITreasury
    {
        public int Funds { get; set; }
        public void Pay(int cost) => Funds -= cost;
    }
    private Purse _purse = new();
    private int Funds => _purse.Funds;

    private (CityMap Map, Construction City) City(int funds = 1000, params (int X, int Y, uint Image, byte Edge, uint Terrain)[] cells)
    {
        var images  = new byte[CityMap.GridCells * 4];
        var terrain = new byte[CityMap.GridCells * 4];
        var edges   = new byte[CityMap.GridCells];
        int border  = (CityMap.GridSize - Size) / 2;
        void Set(int x, int y, uint image, byte edge, uint what)
        {
            int cell = (y + border) * CityMap.GridSize + x + border;
            BitConverter.TryWriteBytes(images.AsSpan(cell * 4), image);
            BitConverter.TryWriteBytes(terrain.AsSpan(cell * 4), what);
            edges[cell] = edge;
        }
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++) Set(x, y, Sand, 0x40, 0);
        foreach (var c in cells) Set(c.X, c.Y, c.Image, c.Edge, c.Terrain);
        var map = CityMap.Create(Size, 1, images, edges, terrain, new byte[CityMap.GridCells])!;
        return (map, new Construction(map, Models, _purse = new Purse { Funds = funds }));
    }

    private static int Image(CityMap map, int x, int y) => map.ImageAt(x, y)!.Value.Index;
    private static bool IsRoad(CityMap map, int x, int y) => (map.TerrainAt(x, y) & Terrain.Road) != 0;

    [Theory]
    [InlineData(BuildingCatalog.GoldMine, 563, true)]
    [InlineData(BuildingCatalog.CopperMine, 563, true)]
    [InlineData(BuildingCatalog.CopperMine, 550, false)]
    [InlineData(BuildingCatalog.GemMine, 550, true)]
    [InlineData(BuildingCatalog.GemMine, 563, false)]
    [InlineData(BuildingCatalog.StoneQuarry, 550, true)]
    [InlineData(BuildingCatalog.StoneQuarry, 563, true)]
    [InlineData(BuildingCatalog.LimestoneQuarry, 550, true)]
    [InlineData(BuildingCatalog.LimestoneQuarry, 563, false)]
    [InlineData(BuildingCatalog.SandstoneQuarry, 563, false)]
    public void MetalComesFromOreAndGemsAndStonesFromPlainRock(int mine, int rock, bool isRight)
    {
        var (_, city) = City(1000, (4, 5, (uint)(rock + Shift), 0x40, (uint)Terrain.Rock));

        city.Preview(BuildTool.For(BuildingCatalog.Find(mine)!), (5, 5), (5, 5));

        Assert.Equal(isRight, city.Commit() != BuildResult.WrongSite);
    }

    [Fact]
    public void RoadTurnsWhereTheOriginalDoes()
    {
        var (map, city) = City();
        city.Preview(BuildTool.Road, (2, 6), (4, 4)); // 3 one way and 3 back: a V on screen

        Assert.Equal(5 * Costs.Road, city.Cost);
        Assert.True(IsRoad(map, 3, 6) && IsRoad(map, 4, 6) && IsRoad(map, 4, 5) && !IsRoad(map, 3, 5));
        Assert.Equal([1014, 1006, 1012, 1005, 1015], new[] { (2, 6), (3, 6), (4, 6), (4, 5), (4, 4) }.Select(c => Image(map, c.Item1, c.Item2)));
    }

    [Fact]
    public void RoadsJoinAndExistingOnesAreFree()
    {
        var (map, city) = City();
        city.Preview(BuildTool.Road, (2, 5), (8, 5));
        city.Commit();
        city.Preview(BuildTool.Road, (5, 2), (5, 8));

        Assert.Equal(6 * Costs.Road, city.Cost);
        Assert.Equal(1022, Image(map, 5, 5));
        city.Cancel();
        Assert.Equal((1006, 1000 - 7 * Costs.Road), (Image(map, 5, 5), Funds));
    }

    [Fact]
    public void RoadGoesAroundObstacles()
    {
        var (map, city) = City(1000, (4, 5, 15310, 0x40, 4));
        city.Preview(BuildTool.Road, (3, 5), (5, 5));
        Assert.Equal(5 * Costs.Road, city.Cost);
        Assert.False(IsRoad(map, 4, 5));

        city.Preview(BuildTool.Road, (3, 5), (4, 5));
        Assert.Equal((0, BuildResult.Blocked), (city.Cost, city.Commit()));
    }

    [Fact]
    public void PreviewLeavesNothingBehind()
    {
        var (map, city) = City();
        city.Preview(BuildTool.House, (2, 2), (5, 5));
        Assert.Equal((160, 581, true), (city.Cost, Image(map, 3, 3), city.IsFree(3, 3)));
        city.Preview(BuildTool.House, (2, 2), (2, 2));
        Assert.Equal((10, 321, Terrain.Building), (city.Cost, Image(map, 3, 3), map.TerrainAt(2, 2)));
        city.Cancel();
        Assert.Equal((0, 321, 1000, false), (city.Cost, Image(map, 2, 2), Funds, city.CanUndo));
    }

    [Fact]
    public void LotsNeedARoadNearby()
    {
        var (map, city) = City();
        city.Preview(BuildTool.Road, (2, 2), (6, 2));
        city.Commit();
        city.Preview(BuildTool.House, (2, 3), (6, 4));
        Assert.Equal(BuildResult.Done, city.Commit());
        Assert.Equal(new GameImage("Pharaoh_General", 792), map.ImageAt(3, 4));
        Assert.False(city.IsFree(3, 4));
        city.Preview(BuildTool.House, (3, 5), (3, 5));
        Assert.Equal(BuildResult.PlotsTooFar, city.Commit());
    }

    [Fact]
    public void UndoGivesBackMapAndMoneyOnce()
    {
        var (map, city) = City();
        city.Preview(BuildTool.Road, (2, 2), (6, 2));
        city.Commit();
        Assert.Equal((980, true), (Funds, city.CanUndo));
        city.Undo();
        city.Undo();
        Assert.Equal((1000, false, 321, false), (Funds, city.CanUndo, Image(map, 4, 2), IsRoad(map, 4, 2)));
    }

    [Fact]
    public void GardensJoinIntoLargerOnes()
    {
        var (map, city) = City();
        city.Preview(BuildTool.For(BuildingCatalog.Find(BuildingCatalog.Garden)!), (4, 4), (7, 6));
        Assert.Equal(BuildResult.Done, city.Commit());
        Assert.True(Enumerable.Range(0, 9).All(i => Image(map, 4 + i % 3, 4 + i / 3) == 1093));
        Assert.Equal([1087, 1089, 1087], new[] { 4, 5, 6 }.Select(y => Image(map, 7, y)));
        Assert.Equal(Terrain.Garden, map.TerrainAt(5, 5));

        city.Preview(BuildTool.Clear, (5, 5), (5, 5)); // only this one goes
        city.Commit();
        Assert.Equal((default(Terrain), 1086, CityMap.SingleCell), (map.TerrainAt(5, 5), Image(map, 4, 4), map.CellAt(4, 4).Edge));
    }

    [Fact]
    public void PlazasGoOnPavedRoadsOnly()
    {
        var plaza = BuildTool.For(BuildingCatalog.Find(BuildingCatalog.Plaza)!);
        var (map, city) = City(1000, (3, 3, Shift + 957, 0x40, (uint)Terrain.Road), (5, 3, Shift + 1006, 0x40, (uint)Terrain.Road));
        city.Preview(plaza, (5, 3), (5, 3));
        Assert.Equal(BuildResult.WrongSite, city.Commit());
        city.Preview(plaza, (2, 2), (6, 4));
        Assert.Equal(BuildResult.Done, city.Commit());
        Assert.Equal((2431, 1006), (Image(map, 3, 3), Image(map, 5, 3)));
        Assert.True(IsRoad(map, 3, 3));
    }

    [Fact]
    public void ClearingChargesOnlyWhatItRemovesAndIsFinal()
    {
        var (map, city) = City(1000, (3, 3, Shift + 1, 0x40, 1), (5, 3, 15310, 0x40, 4), (6, 3, Shift + 581, 0x40, 8));
        city.Preview(BuildTool.Road, (2, 5), (4, 5));
        city.Commit();
        city.Preview(BuildTool.Clear, (2, 2), (7, 6));
        Assert.Equal(4 * Costs.Clear, city.Cost); // a tree and 3 of road; the water and the finished building stay
        city.Commit();

        Assert.Equal((Terrain)0, map.TerrainAt(3, 3));
        Assert.Equal((321, 321), (Image(map, 3, 3), Image(map, 3, 5)));
        Assert.Equal((Terrain.Water, Terrain.Building, false), (map.TerrainAt(5, 3), map.TerrainAt(6, 3), city.CanUndo));
    }

    [Fact]
    public void ClearedGroundFollowsTheGrassAround()
    {
        var grass = Enumerable.Range(0, Size * Size).Select(i => (i % Size, i / Size, (uint)(Shift + 217 + 4), (byte)0x40, 0x80u)).ToArray();
        grass[3 * Size + 3] = (3, 3, Shift + 1, 0x40, 0x81);
        var (map, city) = City(1000, grass);
        city.Preview(BuildTool.Clear, (3, 3), (3, 3));
        Assert.Equal((221, Terrain.Groundwater), (Image(map, 3, 3), map.TerrainAt(3, 3)));
    }

    [Fact]
    public void BuildingOnALargePieceSplitsIt()
    {
        uint piece = Shift + 330;
        var (map, city) = City(1000, (4, 4, piece, 0, 0), (5, 4, piece, 1, 0), (4, 5, piece, 0x48, 0), (5, 5, piece, 9, 0));
        city.Preview(BuildTool.House, (5, 4), (5, 4));
        Assert.True(map.IsDrawn(4, 4) && map.IsDrawn(5, 4) && map.IsDrawn(4, 5) && map.IsDrawn(5, 5));
        Assert.Equal((10, 321), (city.Cost, Image(map, 4, 4)));
        city.Cancel();
        Assert.True(!map.IsDrawn(4, 4) && map.IsDrawn(4, 5) && Image(map, 4, 5) == 330);
    }

    [Fact]
    public void DebtHasALimit()
    {
        var (map, city) = City(Construction.CreditLimit + 1);
        city.Preview(BuildTool.Road, (2, 2), (2, 2));
        Assert.Equal(BuildResult.Done, city.Commit());
        city.Preview(BuildTool.Road, (5, 5), (5, 5));
        Assert.Equal(BuildResult.OutOfCredit, city.Commit());
        Assert.False(IsRoad(map, 5, 5));
    }

    [Fact]
    public void DraggingOffTheMapIsHarmless()
    {
        var (_, city) = City();
        city.Preview(BuildTool.House, (10, 10), (20, 20));
        Assert.Equal(4 * Costs.House, city.Cost);
        city.Preview(BuildTool.Road, (10, 10), (20, 20));
        Assert.Equal(0, city.Cost);
    }

    [Fact]
    public void ReadsCostsFromTheModel()
    {
        const string text = "5,Unit without data\r\n5,Road,{,1,0,},,\r\n9,Dig,{, 3 ,0,},\r\n10,House 1,{,x,0,},\r\n5,House,{,99,},\r\n";
        var models = BuildingModels.Parse(text);
        Assert.Equal((3, 1, 10), (models.ClearCost, models.RoadCost, models.HouseCost));
        Assert.Equal((2, 4, 10), (BuildingModels.Parse(string.Empty).ClearCost, new BuildingModels().RoadCost, new BuildingModels().HouseCost));
        Assert.Equal(("Pharaoh_Model_VeryEasy.txt", "Pharaoh_Model_Impossible.txt"), (BuildingModels.FileFor(0), BuildingModels.FileFor(9)));
    }

    [Fact]
    public void ReadsWorkersAndRisksFromTheModel()
    {
        var models = BuildingModels.Parse("71,Granary,{,250,-8,1,2,4,12,20,5,0,0,},\r\n");
        Assert.Equal(new BuildingModel(250, 12, 20, 5, new DesirabilityModel(-8, 1, 2, 4)), models[71]);
        Assert.Equal(default, models[72]);
    }

    private static BuildTool Tool(int type) => BuildTool.For(BuildingCatalog.Find(type)!);

    [Fact]
    public void BuildingTakesItsWholeSquare()
    {
        var (map, city) = City();
        city.Preview(Tool(BuildingCatalog.Bazaar), (1, 1), (3, 4));
        Assert.Equal(BuildResult.NoRoad, city.Commit());

        Assert.All(new[] { (3, 4), (4, 4), (3, 5), (4, 5) }, at =>
        {
            Assert.Equal(816, Image(map, at.Item1, at.Item2));
            Assert.Equal(Terrain.Building, map.TerrainAt(at.Item1, at.Item2));
        });
        Assert.Equal((true, false), (map.IsDrawn(3, 5), map.IsDrawn(4, 5)));
        Assert.Equal(0, (int)map.TerrainAt(1, 1));

        city.Preview(Tool(BuildingCatalog.Bazaar), (4, 5), (4, 5));
        Assert.Equal(BuildResult.Blocked, city.Commit());

        city.Preview(BuildTool.Clear, (4, 4), (4, 4));
        Assert.Equal(Costs.Clear, city.Cost); // once, whatever its size
        Assert.Equal(4, city.Doomed.Count);   // and all of it goes
        city.Cancel();
        Assert.Empty(city.Doomed);
        Assert.Equal(4, city.BuildingAt(4, 4).Count);
        Assert.Empty(city.BuildingAt(8, 8));
        city.Preview(BuildTool.Clear, (4, 4), (4, 4));
        city.Commit();
        Assert.Empty(city.Doomed);
        Assert.Equal(0, (int)map.TerrainAt(3, 5));
    }

    [Fact]
    public void BuildingBesideTheRoadIsConnected()
    {
        var (_, city) = City();
        city.Preview(BuildTool.Road, (2, 6), (6, 6));
        city.Commit();
        city.Preview(Tool(BuildingCatalog.Granary), (2, 2), (2, 2));
        Assert.Equal(BuildResult.Done, city.Commit());
    }

    [Fact]
    public void WellNeedsGroundwaterAndNobodyInTheWay()
    {
        var (_, city) = City(1000, (5, 5, Sand, 0x40, (uint)Terrain.Groundwater));
        city.Preview(Tool(BuildingCatalog.Well), (4, 5), (4, 5));
        Assert.Equal(BuildResult.WrongSite, city.Commit());
        city.Rules = new TestRules { IsOccupied = (x, y) => (x, y) == (5, 5) };
        city.Preview(Tool(BuildingCatalog.Well), (5, 5), (5, 5));
        Assert.Equal(BuildResult.Blocked, city.Commit());
        city.Rules = new TestRules();
        city.Preview(Tool(BuildingCatalog.Well), (5, 5), (5, 5));
        Assert.Equal(BuildResult.Done, city.Commit());
    }

    [Fact]
    public void WithoutRulesNothingIsRefused()
    {
        var (_, city) = City();
        city.Preview(BuildTool.Road, (2, 6), (6, 6));
        city.Commit();
        city.Preview(Tool(BuildingCatalog.TaxCollector), (2, 4), (2, 4));
        Assert.Equal(BuildResult.Done, city.Commit()); // nobody knows whether there is a palace
        city.Rules = new TestRules { HasBuilding = _ => false };
        city.Preview(Tool(BuildingCatalog.TaxCollector), (4, 4), (4, 4));
        Assert.Equal(BuildResult.NoPalace, city.Commit());
    }

    /// <summary>A member of another signature would be left to the interface, which refuses nothing.</summary>
    [Fact]
    public void TheSiteAnswersEveryRuleItself() =>
        Assert.All(typeof(CitySite).GetInterfaceMap(typeof(ICityRules)).TargetMethods, method => Assert.NotEqual(typeof(ICityRules), method.DeclaringType));
}
