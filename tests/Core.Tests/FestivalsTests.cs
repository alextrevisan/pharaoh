using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class FestivalsTests
{
    private const int Size = 40, Road = 1022, Sand = 321;

    private static readonly BuildingModels Models = BuildingModels.Parse(
        "209,Festival Square,{,500,20,2,-4,5,0,0,0,0,0,}\n72,Storage Yard,{,70,-5,2,2,3,6,0,0,0,0,}\n"
        + "House 1 - Small Hut,{,-99,99,0,0,0,0,0,0,0,0,0,0,0,0,0,30,25,5,5,1,50,40,2.5,,}\n");

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly Construction _construction;
    private readonly List<int> _messages = [];

    private Festivals Festivals => _life.Festivals;

    /// <summary>A city of 1000 people with roads that cross at 20, 10. It knows Osiris and Ptah.</summary>
    public FestivalsTests()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        BitConverter.TryWriteBytes(file[37], -100);
        file[75][10 + 2 * Gods.Osiris] = 1;
        file[75][10 + 2 * Gods.Ptah]   = Permissions.Patron;
        int border = (CityMap.GridSize - Size) / 2;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int cell    = (y + border) * CityMap.GridSize + x + border;
                bool isRoad = y == 10 || x == 20;
                BitConverter.TryWriteBytes(file[7].AsSpan(cell * 4), 14253 + (isRoad ? Road : Sand));
                file[8][cell] = CityMap.SingleCell;
                BitConverter.TryWriteBytes(file[10].AsSpan(cell * 4), (int)(isRoad ? Terrain.Road : Terrain.Groundwater));
            }
        _city = SavedCity.From(file)!;
        _city.Funds      = 5000;
        _city.Population = 1000;
        for (int god = 0; god < BuildingCatalog.Gods; god++) _city.Gods.SetDivine(Divine.Mood, god, 50);
        _life = new CityLife(_city, Models, seed: 1);
        _life.Announced += _messages.Add;
        _construction = new Construction(_city.Map, Models, _city) { Rules = new TestRules { HasBuilding = _life.Site.HasBuilding } };
        _construction.Settled += _life.Site.OnBuilt;
        _life.Changed         += _construction.Forget;
    }

    private BuildResult PlaceSquare(int x, int y)
    {
        _construction.Preview(BuildTool.For(BuildingCatalog.Find(BuildingCatalog.FestivalSquare)!), (x, y), (x, y));
        return _construction.Commit();
    }

    private Building AddHouse()
    {
        var house = _city.BuildingStore.New()!.Value;
        house.Create(Building.FirstHouse, 5, 5, 1, _city.Map);
        house.Population = 7;
        house.Spirits    = 40;
        return house;
    }

    private void Hold(FestivalSize size, int god = Gods.Osiris)
    {
        (Festivals.ChosenGod, Festivals.ChosenSize) = (god, size);
        Assert.True(Festivals.Order());
    }

    private int Mood(int god) => _city.Gods.DivineOf(Divine.Mood, god);

    /// <summary>Works whatever the test knows about it.</summary>
    private Building AddPlace(int type, int x, int y, int size)
    {
        var place = _city.BuildingStore.New()!.Value;
        place.Create(type, x, y, size, _city.Map);
        (place.Workers, place.EntryDistance, place.Road) = (5, 10, (x, 10));
        return place;
    }

    [Theory]
    [InlineData(1, 1, 3, 3)]
    [InlineData(3, 4, 9, 10)]
    public void PeopleOfManyKindsCelebrate(int size, int teachers, int priests, int performers)
    {
        var scene = new CityScene(_city, Models, new Random(1));
        for (int i = 0; i < 6; i++) AddPlace(BuildingCatalog.ScribalSchool, 5 + i, 11, 1);
        for (int i = 0; i < 30; i++) AddPlace(BuildingCatalog.FirstTemple, 5 + i, 12, 1);
        for (int i = 0; i < 12; i++) AddPlace(BuildingCatalog.Booth, 5 + i, 13, 1);
        new Celebrants(scene, new Walking(scene)).Gather(size);
        var roles = _city.Figures().Where(f => f.Type == Celebrants.Celebrant).Select(Celebrants.RoleOf).ToArray();
        Assert.Equal(teachers, roles.Count(role => role == 29));
        // There are no nobles, so there are more priests.
        Assert.Equal(priests + 2 * size, roles.Count(role => role == Services.Priest));
        Assert.Equal(performers, roles.Count(role => role == Entertainment.Juggler));
    }

    [Fact]
    public void ThePriestsCelebrateInTheSquareAndLeave()
    {
        Assert.Equal(BuildResult.Done, PlaceSquare(18, 8));
        var temple = AddPlace(BuildingCatalog.FirstTemple + Gods.Ptah, 5, 11, 1);
        var scene  = new CityScene(_city, Models, new Random(1));
        var celebrants = new Celebrants(scene, new Walking(scene));
        celebrants.Gather((int)FestivalSize.Common);
        var priest = _city.Figures().Single(f => f.Type == Celebrants.Celebrant);
        Assert.Equal((temple.Id, (5, 10)), (priest.Building, priest.At));

        var visited = new HashSet<(int X, int Y)>();
        for (int step = 0; step < 5000 && priest.InUse; step++)
        {
            celebrants.Move(priest);
            if (priest.InUse && priest.TripsLeft < 10) visited.Add(priest.At);
        }
        Assert.False(priest.InUse);
        Assert.True(visited.Count > 8);
        Assert.All(visited, at => Assert.True(at.X is >= 18 and < 23 && at.Y is >= 8 and < 13));
    }

    [Fact]
    public void CelebrantsComeWithTheFestival()
    {
        PlaceSquare(18, 8);
        AddPlace(BuildingCatalog.FirstTemple, 5, 11, 1);
        Hold(FestivalSize.Common);
        Festivals.TurnMonth();
        Assert.DoesNotContain(_city.Figures(), f => f.Type == Celebrants.Celebrant);
        Festivals.TurnMonth();
        Assert.Contains(_city.Figures(), f => f.Type == Celebrants.Celebrant);
    }

    [Fact]
    public void SquareGoesOverACrossingAndThereIsOnlyOne()
    {
        Assert.Equal(BuildResult.WrongSite, PlaceSquare(17, 8));
        Assert.Equal(BuildResult.WrongSite, PlaceSquare(25, 20));
        Assert.Equal(BuildResult.Done, PlaceSquare(18, 8));
        Assert.Equal((4500, (18, 8)), (_city.Funds, _city.Gods.Square!.Value));
        var square = Assert.Single(_city.Buildings());
        Assert.Equal((BuildingCatalog.FestivalSquare, 5), (square.Type, square.Size));
        Assert.True(_life.Records.ReportOn(19, 9).IsFestivalSquare);
        for (int i = 0; i < 25; i++)
        {
            var (x, y) = (18 + i % 5, 8 + i / 5);
            Assert.Equal(square.Id, _city.BuildingAt(x, y));
            Assert.Equal(2405 + i, _city.Map.ImageAt(x, y)!.Value.Index);
            Assert.Equal(x == 20 || y == 10, (_city.Map.TerrainAt(x, y) & Terrain.Road) != 0);
        }
        _construction.Preview(BuildTool.Road, (30, 11), (30, 20));
        _construction.Commit();
        Assert.Equal(BuildResult.OnlyOne, PlaceSquare(28, 8));
    }

    [Theory]
    [InlineData(18, 8)]
    [InlineData(20, 10)]
    public void SquareIsClearedWholeAndLeavesTheRoads(int x, int y)
    {
        PlaceSquare(18, 8);
        _construction.Preview(BuildTool.Clear, (x, y), (x, y));
        _construction.Commit();
        Assert.Empty(_city.Buildings());
        Assert.Null(_city.Gods.Square);
        for (int i = 0; i < 25; i++)
        {
            var (column, row) = (18 + i % 5, 8 + i / 5);
            Assert.Equal(0, _city.BuildingAt(column, row));
            Assert.Equal(column == 20 || row == 10 ? Terrain.Road : Terrain.Groundwater, _city.Map.TerrainAt(column, row));
        }
        Assert.Equal(BuildResult.Done, PlaceSquare(18, 8));
    }

    [Fact]
    public void UndoneSquareCanBeBuiltAgain()
    {
        PlaceSquare(18, 8);
        _construction.Undo();
        Assert.Equal((5000, true), (_city.Funds, _city.Gods.Square == null));
        Assert.Equal(BuildResult.Done, PlaceSquare(18, 8));
    }

    [Fact]
    public void PriceDependsOnThePeople()
    {
        _city.Population = 13580;
        Assert.Equal([689, 1378, 2756], new[] { FestivalSize.Common, FestivalSize.Lavish, FestivalSize.Grand }.Select(Festivals.CostOf));
        Assert.Equal(2800, Festivals.Beer);
    }

    [Fact]
    public void FestivalNeedsASquareAndCredit()
    {
        Assert.Equal(FestivalProblem.NoSquare, Festivals.Problem);
        PlaceSquare(18, 8);
        _city.Funds = Construction.CreditLimit;
        Assert.Equal((FestivalProblem.NoCredit, false), (Festivals.Problem, Festivals.Order()));
        _city.Funds = 100;
        Festivals.ChosenGod = Gods.Seth; // the city does not know this god
        Assert.False(Festivals.Order());
        Hold(FestivalSize.Common);
        Assert.Equal((FestivalProblem.Preparing, 40, 60), (Festivals.Problem, _city.Funds, _city.Accounts.ThisYear(Entry.Requests)));
    }

    [Fact]
    public void FestivalPleasesTheGodAndThePeopleWhenItIsReady()
    {
        var house = AddHouse();
        PlaceSquare(18, 8);
        _city.Gods.SetMonthsSinceFestival(Gods.Osiris, 9);
        Hold(FestivalSize.Lavish);
        for (int i = 0; i < 2; i++) Festivals.TurnMonth();
        Assert.Equal((FestivalSize.Lavish, 1, 50, 40), (Festivals.Preparing, Festivals.MonthsLeft, Mood(Gods.Osiris), house.Spirits));
        Festivals.TurnMonth();
        // The order itself is already remembered.
        Assert.Equal((FestivalSize.None, 52, 50, 43), (Festivals.Preparing, Mood(Gods.Osiris), Mood(Gods.Ptah), house.Spirits));
        Assert.Equal((0, 1), (_city.Gods.MonthsSinceFestival(Gods.Osiris), Festivals.MonthsSinceLast));
        Assert.Equal([138], _messages);
    }

    [Fact]
    public void ThirdFestivalInAYearWaits()
    {
        PlaceSquare(18, 8);
        Hold(FestivalSize.Common);
        for (int i = 0; i < 2; i++) Festivals.TurnMonth();
        Assert.False(Festivals.IsTired);
        Hold(FestivalSize.Common);
        Assert.Equal((true, 2), (Festivals.IsTired, Festivals.MonthsLeft));
        for (int i = 0; i < 2; i++) Festivals.TurnMonth();
        Hold(FestivalSize.Common);
        Assert.Equal(2 + 8, Festivals.MonthsLeft);
    }

    [Fact]
    public void GrandFestivalDrinksTheBeer()
    {
        PlaceSquare(18, 8);
        Festivals.ChosenSize = FestivalSize.Grand;
        Assert.Equal(FestivalSize.Lavish, Festivals.ChosenSize);

        _construction.Preview(BuildTool.For(BuildingCatalog.Find(BuildingCatalog.StorageYard)!), (5, 15), (5, 15));
        _construction.Commit();
        var storage = new Storage(new CityScene(_city, Models, new Random(1)));
        var yard    = _city.Buildings().Single(b => b.Type == BuildingCatalog.StorageYard);
        storage.Add(yard, Building.Beer, 400);
        Hold(FestivalSize.Grand);
        Assert.Equal((4, 100), (Festivals.MonthsLeft, storage.StockOf(Building.Beer)));
    }

    [Fact]
    public void BastPleasesAllTheOthers()
    {
        var house = AddHouse();
        Festivals.HoldForBast();
        Assert.Equal((53, 53, 50, 55), (Mood(Gods.Osiris), Mood(Gods.Ptah), Mood(Gods.Bast), house.Spirits));
        Assert.Equal((FestivalSize.None, 1), (Festivals.Preparing, Festivals.MonthsSinceLast));
        Assert.Empty(_messages);
    }

    [Fact]
    public void PriestsWarnAboutTheAngriestGod()
    {
        const int tooEarly = 13, aboutPtah = 17;
        Assert.Equal(tooEarly, _life.Records.WorshipAdvice);
        _city.Gods.SetDivine(Divine.Anger, Gods.Ptah, 5);
        Assert.Equal(aboutPtah, _life.Records.WorshipAdvice);
        Assert.Equal((Permissions.Patron, 5), (_life.Records.Worship[Gods.Ptah].Role, _life.Records.Worship[Gods.Ptah].Anger));
    }
}
