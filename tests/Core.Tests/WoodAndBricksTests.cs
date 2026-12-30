using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class WoodAndBricksTests
{
    private const int Size = 40, Road = 1022, Sand = 321;
    private const int FirstTree = 1367, FirstCut = 1431;

    private static readonly BuildingModels Models = BuildingModels.Parse(
        "108,Wood Cutter,{,75,-2,1,1,2,8,0,0,0,0,}\n204,Brickworks,{,80,-3,1,1,3,12,0,0,0,0,}\n205,Chariot Maker,{,250,-6,1,1,4,30,0,0,0,0,}\n232,Lamp Maker,{,100,-4,1,1,4,12,20,0,0,0,}\n"
        + "194,Cattle Ranch,{,75,-4,1,1,4,12,5,0,0,0,}\n106,Stone,{,75,-6,1,1,6,12,0,5,0,0,}\n107,Limestone,{,75,-6,1,1,6,12,0,5,0,0,}\n"
        + "221,Sandstone,{,50,-6,1,1,6,12,0,5,0,0,}\n71,Granary,{,250,-8,1,2,4,12,20,5,0,0,}\n"
        + "72,Storage Yard,{,50,-5,2,2,3,6,0,0,0,0,}\n94,Academy,{,1000,-3,1,1,3,20,0,0,0,0,}\n95,Recruiter,{,150,-6,1,1,3,10,0,0,0,0,}\n");

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly Construction _construction;
    private CityMap Map => _city.Map;

    /// <summary>An empty city with a road along row 10 and woods of 5x5 cells below it.</summary>
    public WoodAndBricksTests()
    {
        var file = SaveFile.Create();
        file.Mission = SaveFile.NoMission;
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        BitConverter.TryWriteBytes(file[75], (short)-100);
        BitConverter.TryWriteBytes(file[75].AsSpan(910), (short)10);
        BitConverter.TryWriteBytes(file[37], -100);
        int border = (CityMap.GridSize - Size) / 2;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int cell = (y + border) * CityMap.GridSize + x + border;
                bool isTree = x is >= 20 and < 25 && y is >= 13 and < 18;
                BitConverter.TryWriteBytes(file[7].AsSpan(cell * 4), 14253 + (y == 10 ? Road : isTree ? FirstTree : Sand));
                file[8][cell] = CityMap.SingleCell;
                BitConverter.TryWriteBytes(file[10].AsSpan(cell * 4), (int)(y == 10 ? Terrain.Road : isTree ? Terrain.Tree : Terrain.Groundwater));
                if (isTree) file[144][cell] = Gathering.Grown;
            }
        _city = SavedCity.From(file)!;
        _city.Funds = 30000;
        _life = new CityLife(_city, Models, seed: 1);
        _construction = new Construction(Map, Models, _city) { Rules = new TestRules { IsOccupied = _life.Site.IsOccupied, HasBuilding = _life.Site.HasBuilding } };
        _construction.Settled += _life.Site.OnBuilt;
    }

    private BuildResult Build(int type, int x, int y)
    {
        _construction.Preview(BuildTool.For(BuildingCatalog.Find(type)!), (x, y), (x, y));
        return _construction.Commit();
    }

    private Building Only(int type) => _city.Buildings().Single(b => b.Type == type);

    /// <summary>Days go by, and every workplace has all its workers.</summary>
    private void Days(int days, Action? each = null)
    {
        for (int i = 0; i < days * SavedCity.StepsPerDay; i++)
        {
            foreach (var building in _city.Buildings().Where(b => b.InUse && Models[b.Type].Employees > 0))
            {
                var workplace = building;
                (workplace.Workers, workplace.FireRisk, workplace.DamageRisk) = (Models[building.Type].Employees, 0, 0);
            }
            _life.Advance();
            each?.Invoke();
        }
    }

    [Fact]
    public void AWoodCutterThatLosesItsMenSendsOthers()
    {
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.WoodCutter, 20, 11));
        Days(3);
        foreach (var man in _city.Figures().Where(f => f.Type == Crop.Trees.Gatherer).ToArray()) _city.DeleteFigure(man); // killed by the enemy
        Assert.Equal(0, Only(BuildingCatalog.WoodCutter).Team);

        Days(3);

        Assert.Equal(3, _city.Figures().Count(f => f.Type == Crop.Trees.Gatherer));
    }

    [Fact]
    public void TheTeamsAreCountedAgainWhenACityIsLoaded()
    {
        Build(BuildingCatalog.WoodCutter, 20, 11);
        var house = Only(BuildingCatalog.WoodCutter);
        house.Team = 3; // an older version forgot to take away the dead

        _ = new CityLife(_city, Models, seed: 1);

        Assert.Equal(0, Only(BuildingCatalog.WoodCutter).Team);
    }

    private static byte[] AllFlags()
    {
        var scenario = new byte[2000];
        for (int flag = 1; flag < 46; flag++) scenario[1032 + flag * 2] = 1;
        return scenario;
    }

    private void BuildYard(int x, int y)
    {
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.StorageYard, x, y));
        _city.RemoveOrders(Only(BuildingCatalog.StorageYard));
    }

    [Fact]
    public void WoodCuttersBringWoodFromTheTrees()
    {
        Assert.Equal(BuildResult.WrongSite, Build(BuildingCatalog.WoodCutter, 5, 11));
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.WoodCutter, 20, 11));
        BuildYard(10, 11);

        int mostOut = 0;
        bool wasCutting = false;
        Days(48, () =>
        {
            var cutters = _city.Figures().Where(f => f.Type == Crop.Trees.Gatherer).ToArray();
            mostOut = Math.Max(mostOut, cutters.Length);
            wasCutting |= cutters.Any(f => (int)f.Action == 10 && (Map.TerrainAt(f.At.X, f.At.Y) & Terrain.Tree) != 0);
        });

        Assert.Equal(3, mostOut);
        Assert.True(wasCutting);
        Assert.True(_life.Records.StockOf(BuildingCatalog.Wood) >= 200, $"{_life.Records.StockOf(BuildingCatalog.Wood)}");
        // The trees remain, but have to grow again.
        Assert.Equal(25, Trees().Count());
        Assert.Contains(Trees(), at => _city.GrowthAt(at.X, at.Y) < Gathering.Grown && Map.ImageAt(at.X, at.Y)!.Value.Index is >= FirstCut and < FirstCut + 8);

        IEnumerable<(int X, int Y)> Trees() => from y in Enumerable.Range(0, Size) from x in Enumerable.Range(0, Size)
            where (Map.TerrainAt(x, y) & Terrain.Tree) != 0 select (x, y);
    }

    /// <summary>People walk among the trees, so once those outside are cut the others have their turn.</summary>
    [Fact]
    public void WoodCuttersGoIntoTheWoods()
    {
        for (int y = 13; y < 18; y++)
            for (int x = 20; x < 25; x++)
                if (x is 20 or 24 || y is 13 or 17) _city.SetGrowth(x, y, 0);
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.WoodCutter, 20, 11));

        var cut = new HashSet<(int X, int Y)>();
        Days(10, () => cut.UnionWith(_city.Figures().Where(f => f.Type == Crop.Trees.Gatherer && (int)f.Action == 10).Select(f => f.At)));

        Assert.NotEmpty(cut);
        Assert.All(cut, at => Assert.True(at.X is > 20 and < 24 && at.Y is > 13 and < 17, $"{at}"));
        Assert.Equal((21, 14), cut.MinBy(at => at.X + at.Y)); // the closest one
        Days(5);
        Assert.True(Only(BuildingCatalog.WoodCutter).Goods > 0); // and they come out
    }

    /// <summary>Whoever is on the way to a tree has it for himself, instead of all going to the closest one.</summary>
    [Fact]
    public void EachWoodCutterGoesToATreeOfHisOwn()
    {
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.WoodCutter, 20, 11));

        int mostGoing = 0;
        Days(20, () =>
        {
            var trees = _city.Figures().Where(f => f.Type == Crop.Trees.Gatherer && (int)f.Action is 9 or 10).Select(f => f.Destination).ToArray();
            mostGoing = Math.Max(mostGoing, trees.Length);
            Assert.Equal(trees.Length, trees.Distinct().Count());
        });

        Assert.Equal(3, mostGoing);
    }

    [Fact]
    public void TreesAreTallerDeepInTheWoods()
    {
        Assert.InRange(Woods.ImageFor(Map, 0, (20, 13), isGrown: true).Index, FirstTree, FirstTree + 7);
        Assert.InRange(Woods.ImageFor(Map, 0, (21, 14), isGrown: true).Index, FirstTree + 8, FirstTree + 15);
        Assert.InRange(Woods.ImageFor(Map, 0, (22, 15), isGrown: true).Index, FirstTree + 48, FirstTree + 55);
        Assert.InRange(Woods.ImageFor(Map, 100, (20, 13), isGrown: true).Index, FirstTree + 32, FirstTree + 39);
        Assert.InRange(Woods.ImageFor(Map, 100, (20, 13), isGrown: false).Index, FirstCut + 16, FirstCut + 23);
    }

    [Fact]
    public void BricksTakeClayAndStraw()
    {
        Build(BuildingCatalog.Brickworks, 5, 11);
        BuildYard(10, 11);
        var works = Only(BuildingCatalog.Brickworks);
        works.Goods = 200;
        Days(10);
        Assert.Equal(0, works.Progress);

        works.OtherGoods = 100;
        Days(48);
        Assert.Equal((100, 75), (works.Goods, works.OtherGoods));
        Days(20);
        Assert.True(_life.Records.StockOf(BuildingCatalog.Bricks) >= 100);
    }


    [Fact]
    public void LampsTakeOilAndPottery()
    {
        Build(BuildingCatalog.LampMaker, 5, 11);
        BuildYard(10, 11);
        var maker = Only(BuildingCatalog.LampMaker);
        maker.Goods = 200;
        Days(10);
        Assert.Equal(0, maker.Progress);

        maker.OtherGoods = 100;
        Days(48);
        Assert.Equal((100, 0), (maker.Goods, maker.OtherGoods));
        Days(20);
        Assert.True(_life.Records.StockOf(BuildingCatalog.Lamps) >= 100);
        Assert.Contains(_city.Buildings(), b => b.Stored == BuildingCatalog.Lamps && StorageImages.For(b.Stored, b.Goods) == new GameImage("Expansion", 255));
    }
    [Fact]
    public void YardsSendBothMaterialsOfTheBricks()
    {
        Build(BuildingCatalog.Brickworks, 5, 11);
        BuildYard(10, 11);
        var storage = new Storage(new CityScene(_city, Models, new Random(1)));
        storage.Add(Only(BuildingCatalog.StorageYard), 11, 400);
        storage.Add(Only(BuildingCatalog.StorageYard), BuildingCatalog.Straw, 400);

        Days(20);
        var works = Only(BuildingCatalog.Brickworks);
        Assert.True(works.Goods >= 100 && works.OtherGoods >= 75, $"{works.Goods} {works.OtherGoods}");
    }

    [Fact]
    public void ChariotsAreMadeOfWoodForTheRecruiter()
    {
        Build(BuildingCatalog.ChariotMaker, 4, 11);
        Build(BuildingCatalog.Recruiter, 12, 11);
        Only(BuildingCatalog.ChariotMaker).Goods = 100;
        Days(30);
        Assert.Equal(100, Only(BuildingCatalog.Recruiter).OtherGoods);
        Assert.Equal(0, Only(BuildingCatalog.Recruiter).Goods);
    }

    [Fact]
    public void ThereIsOnlyOneRecruiterAndOnePalaceAndTaxesNeedThePalace()
    {
        Assert.Equal(BuildResult.NoPalace, Build(BuildingCatalog.TaxCollector, 20, 11));
        Assert.Equal(BuildResult.Done,    Build(BuildingCatalog.Recruiter, 4, 11));
        Assert.Equal(BuildResult.OnlyOne, Build(BuildingCatalog.Recruiter, 8, 11));
        Assert.Equal(BuildResult.Done,    Build(BuildingCatalog.FirstPalace, 12, 11));
        Assert.Equal(BuildResult.OnlyOne, Build(BuildingCatalog.FirstPalace + 1, 20, 11));
        Assert.Equal(BuildResult.Done,    Build(BuildingCatalog.TaxCollector, 20, 11));
    }

    [Fact]
    public void OneAcademyIsEnough()
    {
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.Academy, 4, 11));
        Assert.Equal(BuildResult.OnlyOne, Build(BuildingCatalog.Academy, 12, 11));
        Days(1);
        Assert.Contains(_life.Records.ReportOn(4, 11).Text, line => line.Parts.Contains(new GameTextLine(135, 3)));
    }

    [Fact]
    public void StrawOfTheHarvestGoesBesideTheGrain()
    {
        BuildYard(10, 11);
        var farm = _city.NewBuilding()!.Value;
        farm.Create(BuildingCatalog.GrainFarm, 3, 7, 3, Map);
        (farm.Road, farm.EntryDistance) = ((5, 10), 1);
        foreach (var at in CityScene.SquareFrom(farm))
        {
            _city.SetBuildingAt(at.X, at.Y, farm.Id);
            Map.SetCell(at.X, at.Y, Map.CellAt(at.X, at.Y) with { Terrain = Terrain.Building });
        }
        var scene = new CityScene(_city, Models, new Random(1));
        new Industry(scene, new Walking(scene), new Storage(scene)).SendStraw(farm);
        Assert.NotEqual(0, farm.StrawMan);

        Days(20);
        Assert.Equal(100, _life.Records.StockOf(BuildingCatalog.Straw));
        Assert.Equal(0, farm.StrawMan);
    }

    [Theory]
    [InlineData(6, new[] { 1, 11 }, new int[0], false)]
    [InlineData(12, new[] { 1, 11 }, new int[0], true)]
    [InlineData(12, new[] { 11 }, new int[0], false)]
    [InlineData(12, new[] { 11 }, new[] { 9 }, true)]
    [InlineData(12, new[] { 1 }, new[] { 11 }, true)]
    public void BrickworksNeedClayAndGrainOrStraw(int mission, int[] made, int[] bought, bool isAllowed)
    {
        var permissions = new Permissions(AllFlags(), new byte[26], mission, resources: new CityResources(made.ToHashSet(), bought.Contains));
        Assert.Equal(isAllowed, permissions.Allows(BuildingCatalog.Brickworks));
    }

    [Fact]
    public void RanchesTurnStrawIntoMeatForTheGranary()
    {
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.CattleRanch, 4, 11));
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.Granary, 10, 11));
        BuildYard(16, 11);
        _city.RemoveOrders(Only(BuildingCatalog.Granary));
        new Storage(new CityScene(_city, Models, new Random(1))).Add(Only(BuildingCatalog.StorageYard), BuildingCatalog.Straw, 100);

        Days(12);
        Assert.Equal(100, Only(BuildingCatalog.CattleRanch).Goods);
        Assert.Contains(_life.Records.ReportOn(4, 11).Text, line => line.Parts.Contains(new GameTextLine(23, BuildingCatalog.Straw)));

        Days(40);
        Assert.Equal(0, Only(BuildingCatalog.CattleRanch).Goods);
        Assert.Equal(100, Only(BuildingCatalog.Granary).GranaryStock(BuildingCatalog.ResourceOf(BuildingCatalog.CattleRanch)));
    }

    [Theory]
    [InlineData(BuildingCatalog.StoneQuarry, 24, 118)]
    [InlineData(BuildingCatalog.LimestoneQuarry, 25, 119)]
    [InlineData(BuildingCatalog.SandstoneQuarry, 30, 194)]
    public void QuarriesSendTheirStoneToTheYard(int quarry, int stone, int section)
    {
        Map.SetCell(3, 11, Map.CellAt(3, 11) with { Terrain = Terrain.Rock });
        Assert.Equal(BuildResult.Done, Build(quarry, 4, 11));
        BuildYard(10, 11);

        Days(25);

        Assert.Equal(100, _life.Records.StockOf(stone));
        Assert.Contains(_life.Records.ReportOn(4, 11).Text, line => line.Parts.Contains(new GameTextLine(section, 2)));
        Assert.Equal(2, _life.Records.ReportOn(4, 11).Text.Count);
    }

    [Theory]
    [InlineData(new[] { 1, 2 }, true, true)]
    [InlineData(new[] { 1 }, false, false)]
    public void RanchesNeedOnlyThePermissionForMeatAndMakeStrawUseful(int[] made, bool isAllowed, bool usesStraw)
    {
        var permissions = new Permissions(AllFlags(), new byte[26], 16, resources: new CityResources(made.ToHashSet(), _ => false));
        Assert.Equal((isAllowed, usesStraw), (permissions.Allows(BuildingCatalog.CattleRanch), permissions.UsesStraw));
    }
}
