using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

/// <summary>A river on the west, a floodplain four cells wide beside it and a village to the east.</summary>
public class FloodplainTests
{
    private const int Size = 40, Border = (CityMap.GridSize - Size) / 2, River = 3, Dry = 7;
    private const int Fertility = 85;

    internal static readonly BuildingModels Models = BuildingModels.Parse(
        "199,Work Camp,{,60,-3,1,1,3,20,0,0,0,0,}\n196,Fig Farm,{,40,-2,1,1,2,10,0,0,0,0,}\n71,Granary,{,250,-8,1,2,4,12,0,0,0,0,}\n"
        + "109,Clay Pit,{,40,-3,1,1,2,8,0,0,0,0,}\n114,Potter,{,60,-4,1,1,4,12,0,0,0,0,}\n72,Storage Yard,{,70,-5,2,2,3,6,0,0,0,0,}\n"
        + "110,Brewery,{,75,-5,1,1,5,12,0,0,0,0,}\n"
        + "70,Bazaar,{,40,-2,1,1,6,5,20,0,0,0,}\n180,Water Supply,{,50,4,1,-1,4,5,0,0,0,0,}\n"
        + "House 1 - Small Hut,{,-99,99,0,0,0,0,0,0,0,0,0,0,0,0,0,30,25,5,5,1,50,40,2.5,,}\n");

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly Construction _construction;

    public FloodplainTests()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        BitConverter.TryWriteBytes(file[75].AsSpan(908), (short)(Size - 1));
        BitConverter.TryWriteBytes(file[75].AsSpan(910), (short)10);
        BitConverter.TryWriteBytes(file[37], -100);
        (file[142][0], file[142][30], file[142][31]) = (1, 6, 11); // the city makes figs and clay
        BitConverter.TryWriteBytes(file[147], 240);
        BitConverter.TryWriteBytes(file[147].AsSpan(4), 60);
        BitConverter.TryWriteBytes(file[147].AsSpan(20), 100);
        BitConverter.TryWriteBytes(file[147].AsSpan(28), 100);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int cell = (y + Border) * CityMap.GridSize + x + Border;
                bool isRoad = y == 10 && x >= River;
                BitConverter.TryWriteBytes(file[7].AsSpan(cell * 4), 14253 + (isRoad ? 1022 : x < River ? 1157 : x < Dry ? 909 : 321));
                file[8][cell]   = CityMap.SingleCell;
                file[135][cell] = Fertility;
                BitConverter.TryWriteBytes(file[10].AsSpan(cell * 4), (int)((isRoad ? Terrain.Road : 0)
                    | (x < River ? Terrain.Water : x < Dry ? Terrain.Floodplain : Terrain.Groundwater)));
            }
        file.Mission  = 2;
        file[75][1032 + 7 * 2] = 1; // otherwise it would be the first mission
        _city         = SavedCity.From(file)!;
        (_city.Funds, _city.Ratings.Health) = (9000, 50);
        _life         = new CityLife(_city, Models, seed: 1);
        _construction = new Construction(_city.Map, Models, _city);
        _construction.Settled += _life.Site.OnBuilt;
        _life.Changed         += _construction.Forget;
    }

    private BuildResult Place(int type, int x, int y)
    {
        _construction.Preview(BuildTool.For(BuildingCatalog.Find(type)!), (x, y), (x, y));
        return _construction.Commit();
    }

    private BuildResult Road((int X, int Y) from, (int X, int Y) to)
    {
        _construction.Preview(BuildTool.Road, from, to);
        return _construction.Commit();
    }

    private int? ImageAt(int x, int y) => _city.Map.ImageAt(x, y)?.Index;
    private bool HasRoad(int x, int y) => (_city.Map.TerrainAt(x, y) & Terrain.Road) != 0;

    [Fact]
    public void NothingIsBuiltOnTheEdgeOfTheFloodplain()
    {
        foreach (int type in new[] { BuildingCatalog.Granary, BuildingCatalog.WaterSupply, BuildingCatalog.FigFarm, BuildingCatalog.Garden })
            Assert.NotEqual(BuildResult.Done, Place(type, Dry, 14));
        Assert.NotEqual(BuildResult.Done, Place(BuildingCatalog.FigFarm, Dry - 1, 14)); // half on each side
        _construction.Preview(BuildTool.House, (Dry, 11), (Dry + 1, 12));
        Assert.Equal(BuildResult.Done, _construction.Commit());
        Assert.Equal((Terrain)0, _city.Map.TerrainAt(Dry, 11) & Terrain.Building);
        Assert.NotEqual((Terrain)0, _city.Map.TerrainAt(Dry + 1, 11) & Terrain.Building);
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.WaterSupply, Dry + 3, 11));
    }

    [Fact]
    public void RoadsOnlyCrossTheEdgeStraightAhead()
    {
        Road((Dry, 14), (Dry, 18)); // it goes around, through the grass
        Assert.All(Enumerable.Range(15, 3), y => Assert.False(HasRoad(Dry, y)));
        _construction.Undo();
        Assert.Equal(BuildResult.Done, Road((Dry - 2, 14), (Dry + 2, 14)));
        Assert.All(Enumerable.Range(Dry - 2, 5), x => Assert.True(HasRoad(x, 14)));
        Assert.Equal(955, ImageAt(Dry, 14)); // the plain is to the west
        Road((Dry - 2, 15), (Dry + 2, 15)); // beside the other one
        Assert.False(HasRoad(Dry, 15));

        _construction.Preview(BuildTool.Clear, (Dry, 14), (Dry, 14));
        Assert.Equal(BuildResult.Done, _construction.Commit());
        Assert.False(HasRoad(Dry, 14));
        Assert.Equal(BuildResult.Done, Road((Dry - 1, 14), (Dry + 1, 14)));
        Assert.Equal(955, ImageAt(Dry, 14));
    }

    private void Days(int days)
    {
        for (int i = 0; i < days * CityClock.StepsPerDay; i++) _life.Advance();
    }

    private void Settle()
    {
        _construction.Preview(BuildTool.House, (18, 11), (34, 12));
        _construction.Commit();
        Days(20);
    }

    private Building Only(int type) => _city.Buildings().Single(building => building.Type == type);
    private bool IsWet(int x, int y) => (_city.Map.TerrainAt(x, y) & Terrain.Water) != 0;

    [Fact]
    public void OnlyFarmsGoOnTheFloodplain()
    {
        Assert.Equal(BuildResult.WrongSite, Place(BuildingCatalog.FigFarm, 10, 11));
        Assert.Equal(BuildResult.Blocked, Place(BuildingCatalog.Granary, 3, 11));
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.FigFarm, 4, 11));
        Assert.Equal(Terrain.Building | Terrain.Floodplain, _city.Map.TerrainAt(4, 11));
        Assert.Equal(new GameImage("Pharaoh_General", 2175), _city.Map.ImageAt(4, 11));

        _construction.Preview(BuildTool.Clear, (5, 12), (5, 12));
        _construction.Commit();
        Assert.Empty(_city.Buildings());
        Assert.Equal(Terrain.Floodplain, _city.Map.TerrainAt(4, 11));
    }

    // A strip of meadow beside the houses, right by the road.
    private void GrowMeadow(int fertility)
    {
        for (int y = 11; y < 14; y++)
            for (int x = 12; x < 15; x++)
            {
                _city.Map.SetCell(x, y, _city.Map.CellAt(x, y) with { Terrain = Terrain.Meadow });
                _city.Land.SetFertility(x, y, fertility);
            }
    }

    [Fact]
    public void FarmsGoNextToAMeadowToo()
    {
        GrowMeadow(50);
        Assert.Equal(BuildResult.WrongSite, Place(BuildingCatalog.FigFarm, 16, 11)); // a cell away
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.FigFarm, 15, 11));
        Assert.Equal(new GameImage("Pharaoh_General", 2199), _city.Map.ImageAt(15, 11));
    }

    [Theory]
    [InlineData(100, 99, 95, 89)] // the whole plain, whatever the harvests took
    [InlineData(60, 99, 95, 1)]   // two of the four rows
    [InlineData(20, 1, 1, 1)]
    public void WaterRenewsTheLandByItsDistanceToTheRiver(int flood, int first, int second, int last)
    {
        for (int y = 0; y < Size; y++)
            for (int x = River; x < Dry; x++) _city.Land.SetFertility(x, y, 1);
        _city.Land.SetRiver(global::Pharaoh.Core.State.River.NextCopy, flood);
        _city.Land.SetRiver(global::Pharaoh.Core.State.River.Next, flood);
        for (int i = 0; i < 280 * 25; i++) _life.Advance();
        Assert.Equal((first, second, last), (_city.Land.FertilityAt(3, 20), _city.Land.FertilityAt(4, 20), _city.Land.FertilityAt(6, 20)));
        Assert.Equal((flood == 100, flood > 20), (IsWet(6, 20), IsWet(3, 20)));
    }

    [Fact]
    public void TheFloodIsTheOnePeopleExpectAndTheNextIsDrawnBeforeTheWaterComes()
    {
        int River(global::Pharaoh.Core.State.River fact) => _city.Land.River(fact);
        _city.Land.SetRiver(global::Pharaoh.Core.State.River.Next, 40);
        _city.Land.SetRiver(global::Pharaoh.Core.State.River.NextCopy, 52);
        Days(1);
        Assert.Equal(45, River(global::Pharaoh.Core.State.River.Next));
        var messages = new List<int>();
        _life.Announced += messages.Add;
        Days(10);
        Assert.Equal(52, River(global::Pharaoh.Core.State.River.Next));
        while (_city.CurrentMonth != 11) Days(1);
        Assert.Equal(52, River(global::Pharaoh.Core.State.River.Current));
        Assert.Contains(messages, message => message is 347); // a good one
    }

    [Theory]
    [InlineData(1, 100)]
    [InlineData(2, 80)]
    [InlineData(34, 20)]
    [InlineData(35, 0)]
    [InlineData(64, 0)]
    [InlineData(65, -20)]
    [InlineData(99, -100)]
    public void MostYearsAreAsUsualAndFewAreExtreme(int roll, int change) => Assert.Equal(change, Flood.ChangeOf(roll));

    private static int StageOf(GameImage? image) => (image!.Value.Index - 868) % 6;

    [Fact]
    public void TheFloodplainIsBareWhenTheCityOpensAndUntilTheNextFloodLeaves()
    {
        // The map came with grass.
        Assert.Equal(0, StageOf(_city.Map.ImageAt(3, 20)));
        Days(5 * CityClock.DaysPerMonth);
        Assert.All(Enumerable.Range(River, Dry - River), x => Assert.Equal(0, StageOf(_city.Map.ImageAt(x, 20))));
        while (_city.CurrentMonth != 11) Days(1);
        Assert.All(Enumerable.Range(River, Dry - River), x => Assert.Equal(5, StageOf(_city.Map.ImageAt(x, 20))));
        while (_city.CurrentMonth != 5) Days(1);
        Assert.Equal(5, StageOf(_city.Map.ImageAt(3, 20))); // it stays for as long as the city is open
    }

    [Theory]
    [InlineData(98, 0, 904)] // as in cities saved by the original
    [InlineData(75, 1, 910)]
    [InlineData(72, 1, 898)]
    [InlineData(62, 0, 892)]
    [InlineData(0, 0, 868)]
    public void TheMudIsDarkerWhereTheLandIsFertile(int fertility, int random, int image) =>
        Assert.Equal(new GameImage("Pharaoh_Terrain", image), Floodplain.Dry(fertility, random, 0));

    [Fact]
    public void TheFloodLastsLongerWhereThePlainIsWide()
    {
        // It starts at cycle 267 and takes 60, and then twice the four rows of the plain.
        for (int i = 0; i < 332 * 25; i++) _life.Advance();
        Assert.True(IsWet(River, 20));
        for (int i = 0; i < 2 * 25; i++) _life.Advance();
        Assert.False(Enumerable.Range(0, Size).Any(y => IsWet(River, y)));
    }

    [Fact]
    public void ALateFloodLeavesInTheNextYear()
    {
        const int latest = 255, longest = 120; // of an original mission
        BitConverter.TryWriteBytes(_city.File[147], latest);
        BitConverter.TryWriteBytes(_city.File[147].AsSpan(4), longest);
        BitConverter.TryWriteBytes(_city.File[147].AsSpan(8), 100);
        while (_city.CurrentMonth != 11) Days(1);
        Assert.True(IsWet(River, 20));
        while (_city.CurrentMonth != 0) Days(1);
        Days(12);
        Assert.False(IsWet(River, 20));
    }

    [Fact]
    public void MeadowFarmsHaveWorkersAndAMonthForTheHarvest()
    {
        const int harvest = 8;
        Settle();
        GrowMeadow(50);
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.FigFarm, 12, 11));
        var farm = Only(BuildingCatalog.FigFarm);
        while (_city.CurrentMonth != harvest) Days(1);
        farm.Progress = Farming.Ripe;
        Days(1);
        Assert.InRange(farm.Progress, 0, 10);
        var man = _city.Figure(farm.Walker);
        Assert.Equal(Carts.Man, man.Type);
        Assert.Equal(50, _city.Land.FertilityAt(12, 11)); // the land does not get tired

        int before = farm.Progress;
        Days(10);
        Assert.Equal((10, before + 80), (farm.Workers, farm.Progress)); // 8 a day with 52% of fertility
        farm.IsIrrigated = true;
        Assert.Equal(14, Farming.GrowthOf(new CityScene(_city, Models, new Random(1)), farm)); // as the original does
    }

    [Fact]
    public void RiverRisesRowByRowAndLeavesTheFarm()
    {
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.FigFarm, 4, 11));
        // Cycle 268 of 25 steps: the first row is wet and the second one is on its way.
        for (int i = 0; i < 268 * 25; i++) _life.Advance();
        Assert.True(IsWet(3, 20));
        Assert.False(IsWet(5, 20));
        for (int i = 0; i < 5 * 25; i++) _life.Advance();
        Assert.True(IsWet(6, 20) && IsWet(5, 12));
        Assert.False(IsWet(7, 20));
        Assert.Equal(Terrain.Floodplain | Terrain.Water | Terrain.SunkenRoad, _city.Map.TerrainAt(5, 10));
        Assert.Equal(0x40 | 1 | 1 << 3, _city.Map.CellAt(5, 12).Edge); // the middle of the farm
        Assert.Equal(Terrain.Floodplain | Terrain.Water, _city.Map.TerrainAt(5, 12));
        Assert.NotEqual(0, _city.BuildingAt(5, 12));

        Assert.Equal(BuildResult.Blocked, Place(BuildingCatalog.FigFarm, 4, 20));
        for (int i = 0; i < 80 * 25; i++) _life.Advance();
        Assert.False(IsWet(3, 20) || IsWet(5, 12));
        Assert.True(IsWet(2, 20));
        Assert.Equal(Terrain.Floodplain | Terrain.Road, _city.Map.TerrainAt(5, 10));
        Assert.Equal(Terrain.Floodplain | Terrain.Building, _city.Map.TerrainAt(5, 12));
        Assert.Single(_city.Buildings());
        Assert.Equal(new GameImage("Pharaoh_Terrain", 1350), _city.Map.ImageAt(5, 10));
        Assert.Equal(new GameImage("Pharaoh_General", 2175), _city.Map.ImageAt(5, 12));
    }

    [Fact]
    public void ClearingAFarmHalfUnderWaterLeavesTheWater()
    {
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.FigFarm, 4, 11));
        while (!IsWet(4, 11) || !IsWet(4, 12)) _life.Advance();
        Assert.False(IsWet(6, 12));
        _construction.Preview(BuildTool.Clear, (6, 12), (6, 12));
        _construction.Commit();
        Assert.Empty(_city.Buildings());
        Assert.True(IsWet(4, 11) && IsWet(4, 12));
        Assert.Equal(0, _city.BuildingAt(4, 12));
        Assert.Equal(Terrain.Floodplain, _city.Map.TerrainAt(6, 12));
    }

    [Theory]
    [InlineData(BuildingCatalog.BarleyFarm, 2242)]
    [InlineData(BuildingCatalog.FigFarm, 2248)]
    [InlineData(BuildingCatalog.LettuceFarm, 2260)]
    [InlineData(BuildingCatalog.PomegranateFarm, 2266)]
    [InlineData(BuildingCatalog.ChickpeaFarm, 2272)]
    [InlineData(BuildingCatalog.FlaxFarm, 2278)]
    [InlineData(BuildingCatalog.GrainFarm, 2254)]
    public void EachFarmHasItsOwnPlants(int farm, int first)
    {
        Assert.Equal(new GameImage("Pharaoh_General", first), Floodplain.Crop(farm, 0));
        Assert.Contains(Floodplain.Crop(farm, Floodplain.FullGrowth), Floodplain.Images);
    }

    [Fact]
    public void ThePlantsOfACellStartBeforeThoseOfTheOneBeforeAreGrown()
    {
        var farm = Sow(progress: 700);
        Assert.Equal([5, 5, 3, 1, 0, 0, 0, 0, 0], _life.View.VisibleCrops().Select(crop => crop.Image.Index - Floodplain.Crop(farm.Type, 0).Index));
    }

    [Fact]
    public void ThePeopleOfAFarmTillItAndThenSowTheCellThatGrows()
    {
        Sow(progress: 300);
        Assert.Equal((FarmWork.Tilling, (5, 12)), (_life.View.VisibleFarmhands().Single().Work, _life.View.VisibleFarmhands().Single().At));
        Sow(progress: 1200);
        Assert.Equal((FarmWork.Sowing, (6, 12)), (_life.View.VisibleFarmhands().Single().Work, _life.View.VisibleFarmhands().Single().At));
        Sow(progress: 1200, workers: 0);
        Assert.Empty(_life.View.VisibleFarmhands());
    }

    [Fact]
    public void TheyReapInTheDaysBeforeTheFlood()
    {
        while (_city.CurrentMonth != 7 || _city.CurrentDay != 11) _life.Advance();
        Sow(progress: 1200);
        Assert.Equal(FarmWork.Reaping, _life.View.VisibleFarmhands().Single().Work);
    }

    private Building Sow(int progress, int workers = 10)
    {
        if (!_city.Buildings().Any()) Assert.Equal(BuildResult.Done, Place(BuildingCatalog.FigFarm, 4, 11));
        var farm = Only(BuildingCatalog.FigFarm);
        (farm.Progress, farm.Workers) = (progress, workers);
        return farm;
    }

    [Theory]
    [InlineData(Beasts.Hippopotamus, 1, 12, 15831 + 1125, 15831 + 933)] // only water around
    [InlineData(Beasts.Hippopotamus, 2, 12, 15831 + 1221, 15831 + 773)] // by the shore
    [InlineData(Beasts.Crocodile, 1, 11, 683 + 1621, 683 + 1533)]
    public void TheBeastsOfTheWaterRestAndSwimThere(int type, int x, int frames, int rest, int move)
    {
        var beast = _city.FigureStore.New()!.Value;
        (beast.Type, beast.Action, beast.Source, beast.Image) = (type, (FigureAction)24, (x, 8), 9148);
        _city.FigureStore.Move(beast, (x, 8));
        var life = new CityLife(_city, Models, seed: 1);
        Assert.InRange(beast.Image, rest, rest + 7); // whatever the file of the mission said

        bool hasMoved = false, hasRested = false, hasYawned = false;
        for (int step = 0; step < 12000; step++)
        {
            life.Advance();
            Assert.True(IsWet(beast.At.X, beast.At.Y));
            bool isDeep = beast.At is { X: 1, Y: > 0 and < Size - 1 };
            if (isDeep != (x == 1)) continue;
            if (beast.Action == (FigureAction)26)
            {
                Assert.Equal(Beasts.Hippopotamus, type);
                if (isDeep) Assert.InRange(beast.Image, 15831 + 1029, 15831 + 1029 + 95);
                hasYawned = true;
                continue;
            }
            bool isMoving = beast.Action is (FigureAction)19 or (FigureAction)9;
            Assert.InRange(beast.Image, isMoving ? move : rest, (isMoving ? move : rest) + 8 * frames - 1);
            hasMoved  |= isMoving;
            hasRested |= !isMoving;
        }
        Assert.True(hasMoved && hasRested);
        Assert.Equal(type == Beasts.Hippopotamus, hasYawned);
    }

    [Fact]
    public void AHippopotamusKeepsItsMouthOpenForAWhileAndGoesBackToItsHerd()
    {
        var beast = _city.FigureStore.New()!.Value;
        (beast.Type, beast.Action, beast.Wait) = (Beasts.Hippopotamus, (FigureAction)26, 20);
        _city.FigureStore.Move(beast, (1, 8));
        beast.Source = (1, 2);
        var life = new CityLife(_city, Models, seed: 1);
        var frames = new List<int>();
        while (beast.Action == (FigureAction)26)
        {
            frames.Add((beast.Image - 15831 - 1029) / 8);
            life.Advance();
        }
        Assert.Equal(12, frames.Distinct().Count());
        Assert.Equal(21, frames.Count(frame => frame == 5));

        _city.FigureStore.ClearRoute(beast);
        (beast.Action, beast.Wait) = ((FigureAction)18, 1);
        life.Advance();
        for (int step = 0; beast.Action == (FigureAction)9 && step < 3000; step++) life.Advance();
        Assert.InRange(beast.At.Y, 1, 3);
    }


    private static readonly FigureAction Resting = (FigureAction)18, Hunting = (FigureAction)21;
    private const int Villager = 107, Ghost = 97; // nobody moves these, and the second one is on no side

    private Figure Put(int type, (int X, int Y) at)
    {
        var figure = _city.FigureStore.New()!.Value;
        (figure.Type, figure.Action, figure.Source, figure.Wait) = (type, Resting, at, 5000);
        _city.FigureStore.Move(figure, at);
        return figure;
    }

    private CityLife LifeWithVillagers() => new(_city, Models, seed: 1, figures: FigureModels.Parse(
        "107,Villager,{,1,10,0,0,0,0,0,0,0,6,0,0,0,0,0,}\n83,Hyena,{,7,10,5,0,0,0,0,0,0,7,0,0,0,0,0,}\n84,Hippo,{,7,6,20,16,19,0,0,0,0,5,0,0,0,0,0,}\n"));

    [Fact]
    public void AHyenaGoesAfterWhoeverIsNearbyAndThenBackToItsPlace()
    {
        var hyena = Put(Beasts.Hyena, (20, 20));
        var ghost = Put(Ghost, (22, 20));
        var life  = LifeWithVillagers();
        for (int step = 0; step < 100; step++) life.Advance();
        Assert.Equal(Resting, hyena.Action);

        var victim = Put(Villager, (27, 20));
        bool hasHunted = false, hasFought = false;
        for (int step = 0; step < 600 && victim.InUse; step++)
        {
            bool wasFighting = hyena.Action == Combat.Fighting;
            life.Advance();
            hasHunted |= hyena.Action == Hunting;
            if (hyena.Action != Combat.Fighting || !wasFighting) continue; // it is still running in the step they meet
            Assert.InRange(hyena.Image, 8889, 8889 + 47);
            hasFought = true;
        }
        Assert.True(hasHunted && hasFought && !victim.InUse && hyena.InUse && ghost.InUse);
        for (int step = 0; step < 400; step++) life.Advance();
        Assert.InRange(Combat.Distance(hyena.At, hyena.Source), 0, 3);
    }

    [Fact]
    public void AHippopotamusOnlyAttacksThoseInTheWater()
    {
        var hippo = Put(Beasts.Hippopotamus, (2, 20));
        var ashore = Put(Villager, (4, 20));
        var life  = LifeWithVillagers();
        for (int step = 0; step < 1000; step++)
        {
            life.Advance();
            Assert.NotEqual(Hunting, hippo.Action);
        }
        Assert.True(ashore.InUse);
        _city.FigureStore.Delete(ashore);

        var bather = Put(Villager, (hippo.At.X, hippo.At.Y + 2));
        for (int step = 0; step < 6000 && bather.InUse; step++)
        {
            life.Advance();
            Assert.True(IsWet(hippo.At.X, hippo.At.Y));
        }
        Assert.False(bather.InUse);
    }

    [Fact]
    public void ADyingBeastFallsAndThenGoesAway()
    {
        var hyena = Put(Beasts.Hyena, (20, 20));
        var life  = LifeWithVillagers();
        hyena.Action = Combat.Dying;
        hyena.Wait = 0;
        for (int step = 0; step < 3; step++) life.Advance();
        Assert.Equal(8937 + 3, hyena.Image);
        for (int step = 0; step < 130; step++) life.Advance();
        Assert.False(hyena.InUse);
    }

    [Theory]
    [InlineData(BuildingCatalog.FigFarm, 1, false, 202)]
    [InlineData(BuildingCatalog.FigFarm, 5, false, 203)]
    [InlineData(BuildingCatalog.FigFarm, 1, true, null)]
    [InlineData(BuildingCatalog.FlaxFarm, 5, false, null)]
    public void PeopleAreToldBeforeTheFloodThatTheHarvestDoesNotFitInTheGranaries(int type, int farms, bool hasGranary, int? warning)
    {
        _construction.Preview(BuildTool.Road, (River, 11), (River, 26));
        _construction.Commit();
        for (int i = 0; i < farms; i++) Assert.Equal(BuildResult.Done, Place(type, 4, 11 + i * 3));
        if (hasGranary) Assert.Equal(BuildResult.Done, Place(BuildingCatalog.Granary, 14, 6));
        var warnings = new List<int>();
        _life.Warned += line => { if (line is 202 or 203) warnings.Add(line); };
        // The water comes at cycle 267, and this is 49 cycles before.
        for (int i = 1; i < 218 * 25; i++) _life.Advance();
        Assert.Empty(warnings);
        _life.Advance();
        Assert.Equal(warning is { } line ? [line] : [], warnings);
    }

    [Fact]
    public void PeasantsGrowFigsThatGoToTheGranaryAtOnce()
    {
        Settle();
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.FigFarm, 4, 11));
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.WorkCamp, 14, 11));
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.Granary, 14, 6));
        Days(60);
        var farm = Only(BuildingCatalog.FigFarm);
        Assert.InRange(farm.Progress, 200, 900);
        Assert.Equal(10, farm.Workers);
        Assert.Equal(9, _life.View.VisibleCrops().Count());

        // The harvest is at cycle 245, on day 120 of the year.
        while (_city.CurrentMonth != 7 || _city.CurrentDay != 14) _life.Advance();
        Assert.Equal(0, farm.Progress);
        Assert.InRange(Only(BuildingCatalog.Granary).GranaryStock(6), 300, 800);
        Assert.Equal(Fertility / 5, _city.Land.FertilityAt(4, 11));
        while (_city.CurrentMonth != 8 || _city.CurrentDay != 14) _life.Advance();
        Assert.Equal(95, _city.Land.FertilityAt(4, 11));
    }

    [Fact]
    public void TheManOfAFloodedFarmDoesNotComeBackFromTheGranary()
    {
        Settle();
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.FigFarm, 4, 11));
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.Granary, 14, 6));
        while (_city.CurrentMonth != 7) _life.Advance();
        var farm = Only(BuildingCatalog.FigFarm);
        farm.Progress = Farming.Ripe;
        while (farm.Walker == 0) _life.Advance();
        var man = _city.Figure(farm.Walker);
        while (Only(BuildingCatalog.Granary).GranaryStock(6) == 0) _life.Advance();
        Assert.False(man.InUse);
        Assert.Equal(0, farm.Walker);
    }

    [Fact]
    public void WhoeverWaitsWithTheHarvestIsNotSeenWhileTheRoadIsUnderWater()
    {
        Settle();
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.FigFarm, 4, 11)); // and no granary
        while (_city.CurrentMonth != 7) _life.Advance();
        var farm = Only(BuildingCatalog.FigFarm);
        farm.Progress = Farming.Ripe;
        while (farm.Walker == 0) _life.Advance();
        var man = _city.Figure(farm.Walker);
        int load = man.Amount;
        bool IsSunken() => (_city.Map.TerrainAt(man.At.X, man.At.Y) & Terrain.SunkenRoad) != 0;
        bool IsSeen() => _life.View.VisibleFigures().Any(figure => figure.Id == man.Id);

        Assert.True(!IsSunken() && IsSeen());
        while (!IsSunken()) _life.Advance();
        Assert.False(IsSeen());
        while (IsSunken()) _life.Advance();
        Assert.True(man.InUse && IsSeen());
        Assert.Equal(load, man.Amount);
    }

    [Fact]
    public void ACampSendsAPeasantEveryFourDaysAndTheOnesOutAreCountedInTheSavedGame()
    {
        Settle();
        _construction.Preview(BuildTool.Road, (3, 11), (3, 25));
        _construction.Commit();
        for (int y = 11; y <= 23; y += 3) Assert.Equal(BuildResult.Done, Place(BuildingCatalog.FigFarm, 4, y));
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.WorkCamp, 14, 11));
        var camp = Only(BuildingCatalog.WorkCamp);
        Peasant[] Out() => _city.Figures().Where(f => f.Type == Farming.Peasant).Select(f => new Peasant(f.Id, f.Target)).ToArray();
        var departures = new List<int>();
        Peasant[] before = [];
        for (int day = 0; day < 60; day++)
        {
            Days(1);
            if (Out().Except(before).Any()) departures.Add(day);
            before = Out();
            Assert.InRange(before.Length, 0, 4);
        }
        Assert.InRange(departures.Count, 2, 15);
        Assert.All(departures.Zip(departures.Skip(1)), pair => Assert.True(pair.Second - pair.First >= 4));

        for (int day = 0; day < 200 && Out().Length == 0; day++) Days(1);
        camp.PeopleOut = 254; // as in the games saved before
        string path = Path.GetTempFileName();
        try { _city.Save(path); }
        finally { File.Delete(path); }
        Assert.Equal(Out().Length, camp.PeopleOut);
        Assert.NotEqual(0, camp.PeopleOut);
    }

    private readonly record struct Peasant(int Id, int Farm);

    [Fact]
    public void ClayBecomesPotteryAndGoesToTheYard()
    {
        Settle();
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.StorageYard, 14, 11));
        Assert.Equal(9, _city.Buildings().Count(b => !b.IsHouse));
        Assert.Equal(new GameImage("Pharaoh_General", 1370), _city.Map.ImageAt(16, 13));
        // Close to water, and not on the floodplain: there is none, so it is made here.
        var pit = _city.BuildingStore.New()!.Value;
        pit.Create(BuildingCatalog.ClayPit, 8, 8, 2, _city.Map);
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.Potter, 12, 8));
        Days(140);
        var yard  = Only(BuildingCatalog.StorageYard);
        var stock = new Storage(new CityScene(_city, Models, new Random(1)));
        Assert.InRange(stock.StockOf(yard, Building.Pottery), 100, 400);
        Assert.Contains(stock.SpacesOf(yard), space => _city.Map.ImageAt(space.X, space.Y) == new GameImage("Pharaoh_General", 1418 + space.Goods / 100));

        Assert.Equal(100, stock.Take(yard, Building.Pottery, 100));
        _construction.Preview(BuildTool.Clear, (15, 12), (15, 12));
        _construction.Commit();
        Assert.DoesNotContain(_city.Buildings(), b => b.Type is BuildingCatalog.StorageYard or BuildingCatalog.StorageSpace);
    }

    [Fact]
    public void YardsTakeMaterialToTheWorkshops()
    {
        const int barley = 14;
        Settle();
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.StorageYard, 14, 11));
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.Brewery, 12, 8));
        var stock = new Storage(new CityScene(_city, Models, new Random(1)));
        Assert.Equal(400, stock.Add(Only(BuildingCatalog.StorageYard), barley, 400));
        Days(60);
        Assert.True(stock.StockOf(Only(BuildingCatalog.StorageYard), barley) <= 300);
        var brewery = Only(BuildingCatalog.Brewery);
        Assert.Equal(9, brewery.Level); // the original takes it for a potter otherwise
        Assert.True(brewery.Goods > 0 || brewery.Progress > 0);
    }

    [Fact]
    public void StorageTakesWhatItsOrdersSay()
    {
        Place(BuildingCatalog.Granary, 14, 6);
        var granary = Only(BuildingCatalog.Granary);
        Assert.Equal(1, granary.Orders);
        Assert.False(_city.Accepts(granary, 3));
        _construction.Preview(BuildTool.Clear, (14, 6), (14, 6));
        _construction.Commit();
        Assert.Equal(0, _city.File[113][196 + 8]);
    }
}
