using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

/// <summary>People who lose their house look for another one, and leave the city if there is none.</summary>
public class HomelessTests
{
    private const int Size = 40, Road = 1022, Sand = 321, NobodyComes = 45;

    private static readonly BuildingModels Models = BuildingModels.Parse(
        "House 1 - Small Hut,{,-99,99,0,0,0,0,0,0,0,0,0,0,0,0,0,30,25,5,5,1,50,40,2.5,,}\n"
        + "House 2 - Large Hut,{,-99,99,0,0,0,0,0,0,0,0,0,0,0,0,0,27,25,10,7,1,40,30,3.5,,}\n");

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly Construction _construction;

    /// <summary>A road along row 10, from the entrance to the exit.</summary>
    public HomelessTests()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        BitConverter.TryWriteBytes(file[75].AsSpan(910), (short)10);
        BitConverter.TryWriteBytes(file[75].AsSpan(912), (short)(Size - 1));
        BitConverter.TryWriteBytes(file[75].AsSpan(914), (short)10);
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
        _city = SavedCity.From(file)!;
        (_city.Funds, _city.Health) = (5000, 100);
        _life = new CityLife(_city, Models, seed: 1);
        _construction = new Construction(_city.Map, Models, _city);
        _construction.Settled += _life.Site.OnBuilt;
        _life.Changed         += _construction.Forget;
    }

    private Building AddHouse(int x, int people)
    {
        _construction.Preview(BuildTool.House, (x, 11), (x, 11));
        Assert.Equal(BuildResult.Done, _construction.Commit());
        var house = _city.Building(_city.BuildingAt(x, 11));
        (house.Population, house.Spirits) = (people, NobodyComes);
        _city.Population += people;
        return house;
    }

    private void Demolish(int x, int y)
    {
        _construction.Preview(BuildTool.Clear, (x, y), (x, y));
        Assert.Equal(BuildResult.Done, _construction.Commit());
    }

    private void Steps(int steps)
    {
        for (int i = 0; i < steps; i++)
        {
            _city[PeopleFact.Mood] = NobodyComes;
            _life.Advance();
        }
    }

    private Figure[] Homeless => _city.Figures().Where(figure => figure.Type == Figure.Homeless).ToArray();

    [Fact]
    public void PeopleOfADemolishedHouseMoveToAFreeOne()
    {
        AddHouse(5, people: 4);
        var free = AddHouse(12, people: 0);
        Steps(SavedCity.StepsPerDay);
        Demolish(5, 11);
        Assert.Equal(4, Assert.Single(Homeless).People);
        Assert.Equal(0, _city.Population);

        Steps(12 * SavedCity.StepsPerDay);
        Assert.Empty(Homeless);
        Assert.Equal((4, 4, 0), (free.Population, _city.Population, free.Immigrant));
    }

    [Fact]
    public void WithoutAFreeHouseTheyLeaveTheCity()
    {
        AddHouse(5, people: 4);
        Demolish(5, 11);
        Steps(3 * SavedCity.StepsPerDay);
        var leaving = Assert.Single(Homeless);
        Assert.Equal(_city.Scenario.Exit, leaving.Destination);
        Assert.False(leaving.IsHidden);
        Steps(40 * SavedCity.StepsPerDay);
        Assert.Empty(Homeless);
        Assert.Equal(0, _city.Population);
    }

    [Fact]
    public void AHouseThatBecomesFreeOnTheirWayOutTakesThemIn()
    {
        AddHouse(5, people: 4);
        Demolish(5, 11);
        Steps(3 * SavedCity.StepsPerDay);
        Assert.Equal(_city.Scenario.Exit, Assert.Single(Homeless).Destination);
        var late = AddHouse(5, people: 0);
        Steps(12 * SavedCity.StepsPerDay);
        Assert.Equal(4, late.Population);
        Assert.Empty(Homeless);
    }

    [Fact]
    public void PeopleLeaveAHouseThatLostItsRoad()
    {
        var house = AddHouse(5, people: 4);
        for (int x = 0; x < 9; x++) Demolish(x, 10);
        Steps(3 * SavedCity.StepsPerDay);
        Assert.Equal(4, house.Population);
        Steps(3 * SavedCity.StepsPerDay);
        Assert.False(house.InUse);
        Assert.Equal(0, _city.Population);
        Assert.Equal(4, Assert.Single(Homeless).People);
    }

    [Fact]
    public void ThoseWhoDoNotFitLookForAnotherHouse()
    {
        var full = AddHouse(5, people: 9); // four more than it takes
        var free = AddHouse(12, people: 0);
        Steps(12 * SavedCity.StepsPerDay);
        Assert.Equal((5, 4, 9), (full.Population, free.Population, _city.Population));
    }
}
