using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class HealthTests
{
    private const int Size = 40, Road = 1022, Sand = 321;

    private static readonly BuildingModels Models = BuildingModels.Parse(
        "46,Apothecary,{,30,1,1,-1,1,5,20,0,0,25,}\n206,Physician,{,50,2,1,-1,2,8,15,0,0,25,}\n"
        + "House 1 - Small Hut,{,-99,99,0,0,0,0,0,0,0,0,0,0,0,0,0,30,25,5,5,1,50,40,2.5,,}\n");

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly List<int> _messages = [], _warnings = [];
    private readonly List<Disaster> _disasters = [];
    private readonly List<Lesson> _lessons = [];

    public HealthTests() => (_city, _life) = Start(SaveFile.NoMission);

    /// <summary>A city of 2000 people, too many to be healthy by itself, with a road along row 10.</summary>
    private (SavedCity, CityLife) Start(int mission)
    {
        var file = SaveFile.Create();
        file.Mission = mission;
        file[75][1032 + 2 * 18] = 1; // the first mission allows nothing
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        BitConverter.TryWriteBytes(file[37], -100);
        int border = (CityMap.GridSize - Size) / 2;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int cell = (y + border) * CityMap.GridSize + x + border;
                BitConverter.TryWriteBytes(file[7].AsSpan(cell * 4), 14253 + (y == 10 ? Road : Sand));
                file[8][cell] = CityMap.SingleCell;
                BitConverter.TryWriteBytes(file[10].AsSpan(cell * 4), (int)(y == 10 ? Terrain.Road : Terrain.Groundwater));
            }
        var city = SavedCity.From(file)!;
        city.Population = 2000;
        city.Ratings.Health = 60;
        var life = new CityLife(city, Models, seed: 1);
        life.Announced += _messages.Add;
        life.Warned    += _warnings.Add;
        life.Taught    += _lessons.Add;
        life.Struck    += (disaster, _, _) => _disasters.Add(disaster);
        return (city, life);
    }

    private static Building AddHouse(SavedCity city, int x, int y = 11, int people = 5)
    {
        var house = city.BuildingStore.New()!.Value;
        house.Create(Building.FirstHouse, x, y, 1, city.Map);
        house.Population = people;
        city.BuildingStore.SetAt(x, y, house.Id);
        return house;
    }

    private Building AddHouse(int x, int y = 11) => AddHouse(_city, x, y);

    [Fact]
    public void HealthGoesSlowlyToWhatFoodAndPhysiciansDeserve()
    {
        var house = AddHouse(5);
        house.Population = 100;
        (house.Physician, house.FoodsEaten) = (96, 2);
        _life.Health.TurnMonth();
        Assert.Equal((70, 62), (_city.Ratings.HealthDeserved, _city.Ratings.Health));

        (house.Physician, house.FoodsEaten) = (0, 0);
        _life.Health.TurnMonth();
        Assert.Equal((0, 60), (_city.Ratings.HealthDeserved, _city.Ratings.Health));
    }

    [Fact]
    public void SmallCitiesAreHealthier()
    {
        AddHouse(5);
        _city.Population = 199;
        _life.Health.TurnMonth();
        Assert.Equal(100, _city.Ratings.HealthDeserved);
        _city.Population = 1499;
        _life.Health.TurnMonth();
        Assert.Equal(10, _city.Ratings.HealthDeserved);
    }

    [Fact]
    public void RisksGrowWithPoorHealthAndDistances()
    {
        var house = AddHouse(5);
        _city.Ratings.Health = 45;
        _life.Health.TurnMonth();
        Assert.Equal(50, house.DiseaseRisk); // 40 of the table and twice 5
        Assert.Equal((Size, Size), (house.WaterDistance, house.MarshDistance));
        // 50 of the table less the health, twice 55 less 40, and 16 less 1 as the land is humid
        Assert.Equal(50 - 45 + 2 * 15 + 16 - 1, house.MalariaRisk);
    }

    [Theory]
    [InlineData(Misfortune.Sickness, "Pharaoh_General", 1714)]
    [InlineData(Misfortune.Frogs, "Expansion", 242)]
    internal void AMarkOverAHouseShowsWhatEmptiedIt(Misfortune misfortune, string archive, int image)
    {
        var house = AddHouse(5);
        Assert.Empty(Piles.Of(house));
        house.Misfortune = misfortune;
        Assert.Equal((archive, image), (Piles.Of(house).Single().Archive, Piles.Of(house).Single().Image));
    }

    [Fact]
    public void DiseaseKillsAHouseForSomeMonths()
    {
        var (house, neighbour) = (AddHouse(5), AddHouse(6));
        house.DiseaseRisk = 990;
        _city.Ratings.Health = 50;
        _life.Health.TurnMonth();
        Assert.Equal([Disaster.Disease], _disasters);
        Assert.Equal((0, true, 0, 1995), (house.Population, house.IsSick, house.DiseaseRisk, _city.Population));
        Assert.Equal((5, false), (neighbour.Population, neighbour.IsSick));
        Assert.Equal([(house.X, house.Y)], _life.View.VisiblePiles().Select(mark => mark.At)); // the skull

        _life.Health.TurnMonth();
        Assert.Equal((0, false), (house.MonthsShut, house.IsSick));
        Assert.Empty(_life.View.VisiblePiles());
    }

    [Fact]
    public void MalariaGetsToTheHousesAroundLater()
    {
        var houses = Enumerable.Range(5, 6).Select(x => AddHouse(x)).ToArray();
        houses[0].MalariaRisk = Building.WorstRisk;
        _city.Ratings.Health = 50; // it goes two cells away
        _life.Health.TurnMonth();
        Assert.Equal([Disaster.Malaria], _disasters);
        Assert.Equal([0, 0, 5, 5, 5, 5], houses.Select(house => house.Population));
        _life.Health.TurnMonth();
        Assert.Equal([0, 0, 0, 5, 5, 5], houses.Select(house => house.Population));
        Assert.Equal(0, _city.Ratings.Malarias); // none broke out this month, it only spread
    }

    [Fact]
    public void ThePlagueWalksTheStreets()
    {
        AddHouse(5).DiseaseRisk = 500;
        for (int x = 8; x < 30; x++) AddHouse(x);
        _life.Health.StartPlague(isSent: false);
        Assert.Equal((1, 1995), (_city.Ratings.Plagues, _city.Population));
        for (int step = 0; step < 700 && _city.Figures().Any(f => f.Type == Health.Plagued); step++)
            foreach (var figure in _city.Figures().Where(f => f.Type == Health.Plagued).ToArray()) _life.Health.Move(figure);
        Assert.DoesNotContain(_city.Figures(), figure => figure.Type == Health.Plagued);
        Assert.True(_city.Population < 1980);
        _life.Health.TurnMonth();
        Assert.Contains(Disaster.Plague, _disasters);
    }

    [Fact]
    public void ThePlagueNeedsARiskUnlessAGodSendsIt()
    {
        var house = AddHouse(5);
        _life.Health.StartPlague(isSent: false);
        Assert.Equal(5, house.Population);
        _life.Health.StartPlague(isSent: true);
        Assert.Equal(0, house.Population);
    }

    [Fact]
    public void PeopleHearOfPoorHealth()
    {
        AddHouse(5);
        _city.Ratings.Health = 40;
        _life.Health.TurnMonth();
        _life.Health.TurnMonth();
        Assert.Equal([96], _warnings); // only once in each ten

        _city.Ratings.Health = 1;
        _life.Health.TurnMonth();
        Assert.Equal([96, 93], _warnings);

        _city.Population = 1350; // which deserves 20
        _city.Ratings.Health = 19;
        _life.Health.TurnMonth();
        Assert.Equal([96, 93, 98], _warnings);
    }

    [Fact]
    public void TheFirstMissionsHaveNoSickness()
    {
        var (city, life) = Start(1);
        var house = AddHouse(city, 5);
        house.DiseaseRisk = Building.WorstRisk;
        life.Health.TurnMonth();
        Assert.Equal((75, 5), (city.Ratings.Health, house.Population));
    }

    [Fact]
    public void TheThirdMissionTeachesHealthWithTheFirstDeaths()
    {
        var (city, life) = Start(2);
        Assert.False(city.Permissions.Allows(BuildingCatalog.Physician));
        AddHouse(city, 5).DiseaseRisk = Building.WorstRisk;
        life.Health.TurnMonth();
        Assert.Equal([Lesson.Health], _lessons);
        Assert.True(city.Permissions.Allows(BuildingCatalog.Physician) && city.Permissions.Allows(BuildingCatalog.Apothecary));
    }

    [Fact]
    public void MilestonesOfThePopulationAreToldOnce()
    {
        _life.Advance();
        Assert.Equal([101, 102, 103], _messages);
        _city.Population = 3000;
        _life.Advance();
        _city.Population = 2999;
        _life.Advance();
        _city.Population = 3000;
        _life.Advance();
        Assert.Equal([101, 102, 103, 104], _messages);
    }
}
