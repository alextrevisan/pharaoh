using Pharaoh.Core.GameData;
using Xunit;
using Pharaoh.Core.Simulation;

namespace Core.Tests;

public class GodsTests
{
    private const int Temple = BuildingCatalog.FirstTemple, Size = 40;

    private readonly SavedCity _city;
    private readonly List<int> _messages = [];
    private readonly CityLife _life;

    public GodsTests()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        BitConverter.TryWriteBytes(file[37], -100);
        _city = SavedCity.From(file)!;
        file[75][10 + 2 * Gods.Osiris] = 1;
        file[75][10 + 2 * Gods.Ptah]   = Permissions.Patron;
        file[166][(int)Lesson.Gods]    = 1;
        for (int god = 0; god < BuildingCatalog.Gods; god++)
        {
            _city.Gods.SetDivine(Divine.Mood, god, 50);
            _city.Gods.SetDivine(Divine.Deserved, god, 50);
        }
        _city.Population = 1000;
        _life = new CityLife(_city, FloodplainTests.Models, seed: 1);
        _life.Gods.Acted += _messages.Add;
    }

    private Building Add(int type, int x, int workers = 0)
    {
        var building = _city.BuildingStore.New()!.Value;
        building.Create(type, x, 5, 1, _city.Map);
        building.Workers = workers;
        return building;
    }

    private int Mood(int god) => _city.Gods.DivineOf(Divine.Mood, god);
    private int Deserved(int god) => _city.Gods.DivineOf(Divine.Deserved, god);

    [Fact]
    public void TemplesOfThePatronAreWorthHalf()
    {
        Add(Temple + Gods.Osiris, 5, workers: 8);
        Add(Temple + Gods.Ptah, 10, workers: 8);
        Add(Temple + Gods.Ptah, 15); // nobody works there
        _city.Gods.SetMonthsSinceFestival(Gods.Osiris, 2);
        _life.Gods.Update();

        Assert.Equal((75 + 12 - 2, 37 + 12), (Deserved(Gods.Osiris), Deserved(Gods.Ptah)));
        Assert.Equal((51, 49), (Mood(Gods.Osiris), Mood(Gods.Ptah)));
        Assert.Equal(50, Mood(Gods.Bast)); // the city does not know her
    }

    [Fact]
    public void ATempleComplexIsEnoughForAWholeCity()
    {
        _city.Population = 16000;
        Add(BuildingCatalog.FirstComplex + Gods.Ptah, 5);
        Assert.Equal(0, Gods.CoverageOf(_city, Gods.Ptah)); // nobody works there
        Add(BuildingCatalog.FirstComplex + Gods.Ptah, 10, workers: 50);
        Add(BuildingCatalog.FirstComplex + Gods.Ptah, 15, workers: 50); // another piece of the same
        Assert.Equal(50, Gods.CoverageOf(_city, Gods.Ptah));
    }

    [Fact]
    public void SmallCitiesAreLeftAlone()
    {
        _city.Population = 399;
        _life.Gods.Update();
        Assert.Equal(50, Deserved(Gods.Ptah));

        _city.Population = 449;
        _life.Gods.Update();
        Assert.Equal(40, Deserved(Gods.Ptah));
    }

    [Fact]
    public void NeglectedGodsPunishAndLovedOnesBless()
    {
        for (int i = 0; i < 3; i++) Add(Temple + Gods.Osiris, 5 + i, workers: 8);
        for (int day = 0; day < 3000 && _messages.Count < 2; day++)
        {
            _city.Gods.SetMonthsSinceFestival(Gods.Osiris, 0);
            _life.Gods.Update();
        }
        Assert.Contains(_messages, message => message is 295 or 321 or 340);
        Assert.Contains(_messages, message => message is 141 or 142 or 148 or 292);
    }

    [Fact]
    public void GodsCalmDownAfterTheyAct()
    {
        _city.Gods.SetDivine(Divine.Mood, Gods.Ptah, 5);
        _city.Gods.SetDivine(Divine.Anger, Gods.Ptah, 50);
        _life.Gods.Act(Gods.Ptah, Deed.Wrath);
        Assert.Equal((35, 0), (Mood(Gods.Ptah), _city.Gods.DivineOf(Divine.Anger, Gods.Ptah)));

        _city.Gods.SetDivine(Divine.Mood, Gods.Osiris, 90);
        _life.Gods.Act(Gods.Osiris, Deed.SmallBlessing);
        Assert.Equal(78, Mood(Gods.Osiris));
    }

    [Fact]
    public void PlagueEmptiesAHouseForTwoMonths()
    {
        var house = Add(Building.FirstHouse, 5);
        house.Population = 7;
        _life.Gods.Act(Gods.Bast, Deed.Displeasure);
        Assert.Equal((0, 2, 993), (house.Population, house.MonthsShut, _city.Population));
        Assert.Equal(Misfortune.Sickness, house.Misfortune);
        Assert.Equal([294], _messages);
    }

    [Fact]
    public void WrathOfBastLeavesRubbleOfTheHouses()
    {
        Add(Building.FirstHouse, 5);
        var temple = Add(Temple, 10, workers: 8);
        _life.Gods.Act(Gods.Bast, Deed.Wrath);
        Assert.Equal(temple.Id, Assert.Single(_city.Buildings()).Id);
        Assert.Equal(Terrain.Rubble, _city.Map.TerrainAt(5, 5));
    }

    [Fact]
    public void FestivalOfBastPleasesTheOthers()
    {
        _city.Gods.SetMonthsSinceFestival(Gods.Osiris, 9);
        _city.Gods.SetMonthsSinceFestival(Gods.Bast, 9);
        _life.Gods.Act(Gods.Bast, Deed.SmallBlessing);
        Assert.Equal((53, 0, 9), (Mood(Gods.Osiris), _city.Gods.MonthsSinceFestival(Gods.Osiris), _city.Gods.MonthsSinceFestival(Gods.Bast)));
    }

    [Fact]
    public void SecondMissionWaitsForTheLesson()
    {
        var file = SaveFile.Create();
        file.Mission = 1;
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        file[75][10 + 2 * Gods.Bast] = 1;
        file[75][1032 + 2] = 1; // it allows something, unlike the first mission
        var city = SavedCity.From(file)!;
        city.Population = 200;
        var life = new CityLife(city, FloodplainTests.Models, seed: 1);
        life.Gods.Update();
        Assert.Equal(30, city.Gods.DivineOf(Divine.Mood, Gods.Bast));

        city.Permissions.Give(Lesson.Gods);
        for (int day = 0; day < 10 * CityClock.StepsPerDay; day++) life.Advance();
        Assert.False(city.Permissions.WasGiven(Lesson.Entertainment) && city.Gods.DivineOf(Divine.Mood, Gods.Bast) < Gods.BastToEntertain);
        for (int day = 0; day < 2 * CityClock.StepsPerDay; day++) life.Advance();
        Assert.True(city.Permissions.WasGiven(Lesson.Entertainment));
    }
}
