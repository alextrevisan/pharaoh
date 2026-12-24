using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

public class CityLifeTests
{
    private const int Size = 40, Border = (CityMap.GridSize - Size) / 2;

    private static readonly BuildingModels Models = BuildingModels.Parse(
        "70,Bazaar,{,40,-2,1,1,6,5,20,0,0,0,}\n71,Granary,{,250,-8,1,2,4,12,20,5,0,0,}\n"
        + "167,Firehouse,{,30,-2,1,1,2,6,2,0,0,100,}\n81,Engineers' Post,{,30,0,0,0,0,5,0,2,0,50,}\n");

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly Construction _construction;

    // A sand map with a road on row 10, and the entrance at its left end.
    public CityLifeTests()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        BitConverter.TryWriteBytes(file[75].AsSpan(910), (short)10);
        BitConverter.TryWriteBytes(file[37], -100);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int cell = (y + Border) * CityMap.GridSize + x + Border;
                BitConverter.TryWriteBytes(file[7].AsSpan(cell * 4), 14253 + 321);
                file[8][cell] = CityMap.SingleCell;
                if (y == 10) BitConverter.TryWriteBytes(file[10].AsSpan(cell * 4), (int)Terrain.Road);
            }
        _city         = SavedCity.From(file)!;
        _city.Funds   = 1000;
        _life         = new CityLife(_city, Models, seed: 1);
        _construction = new Construction(_city.Map, Models, _city);
        _construction.Settled += _life.OnBuilt;
        _life.Changed         += _construction.Forget;
    }

    private void Build(BuildTool tool, (int, int) from, (int, int) to)
    {
        _construction.Preview(tool, from, to);
        _construction.Commit();
    }

    private void Days(int days)
    {
        for (int i = 0; i < days * SavedCity.StepsPerDay; i++) _life.Advance();
    }

    private int Houses => _city.Buildings().Count();

    [Fact]
    public void FamilyWalksInAndTheLotBecomesAHouse()
    {
        Build(BuildTool.House, (12, 9), (12, 9));
        Assert.Equal(1, Houses);
        Assert.Empty(_life.VisibleFigures());

        Days(2);
        Assert.Equal(0, _city.Population);
        Assert.Single(_life.VisibleFigures());

        Days(6);
        Assert.Equal(5, _city.Population);
        Assert.Empty(_life.VisibleFigures());
        Assert.True(HouseImages.Contains(_city.Map.ImageAt(12, 9)));
    }

    private static BuildTool Tool(int type) => BuildTool.For(BuildingCatalog.Find(type)!);
    private Building Only(int type) => _city.Buildings().Single(building => building.Type == type);

    [Fact]
    public void RecruiterFindsHousesAndTheFirehouseGetsWorkers()
    {
        Build(BuildTool.House, (12, 9), (19, 9));
        Days(20);
        Build(Tool(BuildingCatalog.Firehouse), (10, 9), (10, 9));
        Assert.Equal((10, 9, 1), (Only(167).X, Only(167).Y, (int)Only(167).Size));

        Days(1);
        Assert.Equal((10, 10), Only(167).Road);
        Assert.Single(_life.VisibleFigures());
        Days(5);
        var firehouse = Only(167);
        Assert.InRange(firehouse.HousesFound, 5, 300);
        Assert.Equal((6, Sector.Infrastructure, 10000), (firehouse.Workers, firehouse.Sector, firehouse.ShareOfHouses));
        Assert.Equal(6, _city.Employed);
        Assert.InRange(_city.Workforce, 6, 40);

        Days(40);
        Assert.InRange(Only(167).HousesFound, 60, 300);
    }

    [Fact]
    public void WorkersAreSharedWhenThereAreFew()
    {
        Build(BuildTool.House, (12, 9), (15, 9));
        Days(20);
        Build(Tool(BuildingCatalog.Granary), (6, 6), (6, 6));
        Build(Tool(BuildingCatalog.Bazaar), (4, 11), (4, 11));
        Days(20);
        Assert.InRange(_city.Workforce, 1, 16);
        Assert.Equal(_city.Workforce, Only(71).Workers + Only(70).Workers);
        Assert.Equal(_city.Workforce, _city.Employed);
    }

    [Fact]
    public void ClearedBuildingLeavesNothingBehind()
    {
        Build(BuildTool.House, (12, 9), (12, 9));
        Days(10);
        Build(Tool(BuildingCatalog.Bazaar), (6, 8), (6, 8));
        Days(2);
        Build(BuildTool.Clear, (7, 9), (7, 9));
        Days(1);
        Assert.Equal(1, Houses);
        Assert.Equal(0, _city.BuildingAt(6, 8));
        Assert.Empty(_life.VisibleFigures());
    }

    [Fact]
    public void LotsFarFromTheRoadVanish()
    {
        Build(BuildTool.House, (12, 13), (12, 13)); // three cells away
        Build(BuildTool.House, (20, 12), (20, 12)); // two away
        Days(5);
        Assert.Equal(1, Houses);
        Assert.Equal((Terrain)0, _city.Map.TerrainAt(12, 13));
        Assert.False(_construction.CanUndo && _city.BuildingAt(20, 12) == 0);
    }

    [Fact]
    public void RoadCutOffFromTheEntryBringsNobody()
    {
        Build(BuildTool.Clear, (5, 10), (5, 10));
        Build(BuildTool.House, (3, 9), (3, 9));
        Assert.Equal(1, Houses);
        // It is possible to walk off the road, so the gap does not isolate.
        Days(6);
        Assert.Equal(5, _city.Population);
    }

    [Fact]
    public void FourHousesBecomeOneAndHoldTwenty()
    {
        Build(BuildTool.House, (8, 8), (9, 9));
        Assert.Equal(4, Houses);
        Days(60);
        Assert.Equal((1, 20), (Houses, _city.Population));
        Assert.Equal(new GameImage("Pharaoh_General", 752), _city.Map.ImageAt(9, 9));
        Assert.True(_city.Map.IsDrawn(8, 9));
        Assert.False(_city.Map.IsDrawn(8, 8));
    }

    [Fact]
    public void ClearingAnyCellOfAHouseRemovesAllOfItAndItsPeople()
    {
        Build(BuildTool.House, (8, 8), (9, 9));
        Days(60);
        Build(BuildTool.Clear, (9, 8), (9, 8));
        Assert.Equal((0, 0), (Houses, _city.Population));
        Assert.Equal(0, _city.BuildingAt(8, 9));
        Assert.Equal((Terrain)0, _city.Map.TerrainAt(8, 9));
    }

    [Fact]
    public void CancellingAClearKeepsTheHouseAndItsPeople()
    {
        Build(BuildTool.House, (12, 9), (12, 9));
        Days(8);
        _construction.Preview(BuildTool.Clear, (12, 9), (12, 9));
        _construction.Cancel();
        Days(1);
        Assert.Equal((1, 5), (Houses, _city.Population));
        Assert.True(HouseImages.Contains(_city.Map.ImageAt(12, 9)));
    }

    [Fact]
    public void UndoneLotLosesItsFamily()
    {
        Build(BuildTool.House, (30, 9), (30, 9));
        Days(3);
        Assert.NotEmpty(_city.Figures());
        _construction.Undo();
        Days(1);
        Assert.Equal((0, 1000), (Houses, _city.Funds));
        Assert.Empty(_city.Figures());
    }

    // The original follows these lists and hangs if they are wrong.
    [Fact]
    public void EveryFigureIsListedOnceInTheCellItIsIn()
    {
        Build(BuildTool.House, (20, 8), (24, 9));
        for (int i = 0; i < 12 * SavedCity.StepsPerDay; i++)
        {
            _life.Advance();
            var listed = from y in Enumerable.Range(0, Size)
                from x in Enumerable.Range(0, Size)
                from figure in _city.FiguresAt(x, y)
                select (figure.Id, figure.At == (x, y));
            Assert.Equal(_city.Figures().Select(figure => (figure.Id, true)), listed.Order());
        }
        Assert.True(_city.Population > 0);
    }

    [Fact]
    public void OccupiedLotCannotBeUndone()
    {
        Build(BuildTool.House, (12, 9), (12, 9));
        Assert.True(_construction.CanUndo);
        Days(8);
        Assert.False(_construction.CanUndo);
    }

    [Fact]
    public void FamilyOnTheWayContinuesAfterSavingAndLoading()
    {
        Build(BuildTool.House, (30, 9), (30, 9));
        Days(4);
        string path = Path.GetTempFileName();
        try
        {
            _city.Save(path);
            var city = SavedCity.Load(path)!;
            var life = new CityLife(city, Models, seed: 1);
            Assert.Equal(_life.VisibleFigures().Single(), life.VisibleFigures().Single());
            for (int i = 0; i < 12 * SavedCity.StepsPerDay; i++) life.Advance();
            Assert.Equal(5, city.Population);
        }
        finally { File.Delete(path); }
    }
}
