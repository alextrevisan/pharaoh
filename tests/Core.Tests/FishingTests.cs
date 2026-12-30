using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

public class FishingTests
{
    private const int Size = 40, Border = (CityMap.GridSize - Size) / 2, North = 20, South = 30, Sand = 321, Water = 100;
    private const int Fish = 7;
    private static readonly (int X, int Y) Place = (33, 25);

    private static readonly BuildingModels Models = BuildingModels.Parse(
        "71,Granary,{,100,-8,2,2,3,12,0,0,0,0,}\n74,Shipwright,{,350,-12,2,2,6,20,0,0,0,0,}\n76,Fishing Wharf,{,60,-8,2,2,4,6,0,0,0,0,}\n");

    private readonly SavedCity _city = NewCity();
    private readonly CityLife _life;
    private readonly Construction _construction;

    public FishingTests()
    {
        _life = new CityLife(_city, Models, seed: 1);
        _construction = new Construction(_city.Map, Models, _city) { RiverEntry = _city.Scenario.RiverEntry };
        _construction.Settled += _life.Site.OnBuilt;
        _city.Funds = 5000;
    }

    private static int Cell(int x, int y) => (y + Border) * CityMap.GridSize + x + Border;

    /// <summary>A river from side to side with one place to fish, and a road along its north shore.</summary>
    private static SavedCity NewCity()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        foreach (var (at, value) in new[] { (908, 0), (910, 17), (912, Size - 1), (914, 17), (948, 0), (950, 25), (952, Size - 1), (954, 25), (668, Place.X), (684, Place.Y), (1042, 1) }) // the last one allows fishing
            BitConverter.TryWriteBytes(file[75].AsSpan(at), (short)value);
        BitConverter.TryWriteBytes(file[37], -100);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                bool isWater = y is >= North and <= South, isRoad = y == 17;
                BitConverter.TryWriteBytes(file[7].AsSpan(Cell(x, y) * 4), 14253 + (isRoad ? 1022 : !isWater ? Sand : Water));
                file[8][Cell(x, y)] = CityMap.SingleCell;
                BitConverter.TryWriteBytes(file[10].AsSpan(Cell(x, y) * 4), (int)(isRoad ? Terrain.Road : isWater ? Terrain.Water : 0));
            }
        return SavedCity.From(file)!;
    }

    private BuildResult Build(int type, int x, int y)
    {
        _construction.Preview(BuildTool.For(BuildingCatalog.Find(type)!), (x, y), (x, y));
        return _construction.Commit();
    }

    private Building Only(int type) => _city.Buildings().Single(b => b.Type == type);
    private Building Wharf => Only(BuildingCatalog.FishingWharf);
    private Building Shipwright => Only(BuildingCatalog.Shipwright);
    private Figure[] Boats => _city.Figures().Where(f => f.Type == Fishing.Boat).ToArray();

    private void Pass(int days, bool isWharfWorking = true, Func<bool>? until = null)
    {
        for (int step = 0; step < days * 51 && until?.Invoke() != true; step++)
        {
            foreach (var each in _city.Buildings().Where(b => Models[b.Type].Employees > 0))
            {
                var building = each;
                building.Workers = each.Type == BuildingCatalog.FishingWharf && !isWharfWorking ? 0 : Models[each.Type].Employees;
            }
            _life.Advance();
        }
    }

    private void BuildPort()
    {
        // The wharf is two cells deep, so a road has to come down to it.
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.Shipwright, 4, 18));
        _construction.Preview(BuildTool.Road, (12, 18), (12, 18));
        Assert.Equal(BuildResult.Done, _construction.Commit());
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.FishingWharf, 12, 19));
    }

    [Fact]
    public void TheyGoOnTheShoreWithImagesOfTheirOwn()
    {
        BuildPort();
        Assert.Equal((2, 2, 2), (Wharf.Side, (int)Wharf.Size, Shipwright.Side));
        Assert.Equal(new GameImage("Pharaoh_Terrain", 828), _city.Map.ImageAt(12, 19));
        Assert.Equal(new GameImage("Pharaoh_Terrain", 836), _city.Map.ImageAt(4, 18));
        Assert.Equal(BuildResult.WrongSite, Build(BuildingCatalog.FishingWharf, 20, 12));
    }

    [Fact]
    public void TheShipwrightBuildsOneBoatForEachWharf()
    {
        BuildPort();
        Pass(12);
        Assert.Empty(Boats);
        Assert.InRange(Shipwright.Progress, 10, Shipwrights.BoatProgress - 1);
        Pass(60);
        Assert.Equal(Wharf.Id, Assert.Single(Boats).Building);
        Assert.Equal((Boats[0].Id, Boats[0].Id), (Wharf.OrderedBoat, Wharf.Ship));
        Assert.Equal((50, 0), (Boats[0].Life, Shipwright.Order));
    }

    [Fact]
    public void NobodyOrdersABoatWithoutWorkers()
    {
        BuildPort();
        Pass(40, isWharfWorking: false);
        Assert.Empty(Boats);
        Assert.Equal(0, Shipwright.Order);
    }

    [Fact]
    public void TheBoatFishesAndTheFishGoesToTheGranary()
    {
        BuildPort();
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.Granary, 14, 13));
        Pass(60, until: () => Boats.Any(boat => boat.Action == Fishing.AtWork));
        Assert.Equal(Place, Boats[0].At);
        Assert.InRange(Boats[0].Image, 7728, 7799);
        Pass(60, until: () => _city.Figures().Any(f => f.Type == Carts.Man));
        var man = _city.Figures().Single(f => f.Type == Carts.Man);
        Assert.Equal((Fish, 100), (man.Resource, man.Amount));
        Assert.Equal((false, 0), (Wharf.HasCatch, Wharf.Catches));
        Pass(30, until: () => Only(BuildingCatalog.Granary).GranaryStock(Fish) > 0);
        Assert.Equal(100, Only(BuildingCatalog.Granary).GranaryStock(Fish));
    }

    [Fact]
    public void AWharfThatCameWithTheMissionBringsFishToo()
    {
        BuildPort();
        var wharf = Wharf;
        wharf.Output = 0; // as in the file of the mission
        Pass(120, until: () => _city.Figures().Any(f => f.Type == Carts.Man));
        Assert.Equal(Fish, _city.Figures().Single(f => f.Type == Carts.Man).Resource);
    }

    [Fact]
    public void TheBoatStaysWhileTheFishIsStillInTheWharf()
    {
        BuildPort(); // with no granary, the man never comes back
        Pass(200);
        Assert.Equal(Fishing.Moored, Assert.Single(Boats).Action);
        Assert.Equal(1, Wharf.Catches);
    }

    [Fact]
    public void TheBoatSinksWithItsWharf()
    {
        BuildPort();
        Pass(60, until: () => Boats.Any(boat => boat.Action == Fishing.AtWork));
        _construction.Preview(BuildTool.Clear, (12, 19), (12, 19));
        Assert.Equal(BuildResult.Done, _construction.Commit());
        Pass(1);
        Assert.Equal(Fishing.Sinking, Assert.Single(Boats).Action);
        Pass(3);
        Assert.Empty(Boats);
        Assert.Equal(Terrain.Water, _city.Map.TerrainAt(12, 20) & (Terrain.Water | Terrain.Building));
    }

    /// <summary>It goes down, and the bubbles over it open in rings, of which the last one stays.</summary>
    [Fact]
    public void ThereAreBubblesWhereABoatSank()
    {
        BuildPort();
        Pass(60, until: () => Boats.Length > 0);
        var boat = Boats[0];
        boat.Wait = 0;
        var images = new List<(string, int)>();
        for (int i = 0; i < Fleets.StepsToSink; i++)
        {
            Fleets.Sink(boat, 7800);
            images.Add(Fighters.Find(boat.Image, 0));
        }
        Assert.All(images.Take(32), image => Assert.Equal("SprMain", image.Item1));
        Assert.Equal(Enumerable.Range(214, 23).Select(index => ("SprAmbient", index)), images.Skip(32).Distinct());
    }

    [Fact]
    public void ThePanelTellsWhatTheBoatIsDoing()
    {
        BuildPort();
        Assert.Equal(new GameTextLine(102, 2), LineOf(12, 19));
        Pass(60, until: () => Boats.Any(boat => boat.Action == Fishing.AtWork));
        Assert.Equal(new GameTextLine(102, 4), LineOf(12, 19));

        GameTextLine LineOf(int x, int y) => (GameTextLine)Reports.About(new CityScene(_city, Models, new Random(1)), x, y, [Fish]).Text[0].Parts[0];
    }
}
