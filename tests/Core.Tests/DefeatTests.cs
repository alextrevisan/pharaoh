using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class DefeatTests
{
    private const int Goal = 1000, Enemy = 45;

    private static SavedCity City(int people, int most, int goal = Goal)
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), 40);
        BitConverter.TryWriteBytes(file[75].AsSpan(896), goal > 0 ? 1 : 0);
        BitConverter.TryWriteBytes(file[75].AsSpan(900), goal);
        var city = SavedCity.From(file)!;
        city.Population = most;
        city.Population = people;
        return city;
    }

    private static void Add(SavedCity city, int type, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var figure = city.FigureStore.New()!.Value;
            figure.Create();
            figure.Type = (byte)type;
        }
    }

    [Theory]
    [InlineData(0, 0, 0, false)]    // nobody came yet
    [InlineData(0, 1, 0, true)]
    [InlineData(0, 1, 5, true)]     // nobody is left to defend
    [InlineData(249, 3, 0, true)]
    [InlineData(249, 2, 0, false)]
    [InlineData(249, 7, 5, false)]
    [InlineData(249, 8, 5, true)]
    [InlineData(250, 50, 0, false)] // a quarter of the people
    public void EnemiesTakeTheCityWithFewPeople(int people, int enemies, int soldiers, bool isLost)
    {
        var city = City(people, most: 1000);
        Add(city, Enemy, enemies);
        Add(city, Army.Archer, soldiers);
        Assert.Equal(isLost, Defeat.IsLost(city));
    }

    [Theory]
    [InlineData(Fleets.Transport, true)]
    [InlineData(Fleets.Warship, true)]
    [InlineData(Fleets.EgyptianWarship, false)]
    public void ShipsOfTheEnemyCount(int ship, bool isLost)
    {
        var city = City(people: 0, most: 0);
        Add(city, ship, 1);
        Assert.Equal(isLost, Defeat.IsLost(city));
    }

    [Fact]
    public void CityWithoutGoalsIsNeverLost()
    {
        var city = City(people: 0, most: 0, goal: 0);
        Add(city, Enemy, 10);
        Assert.False(Defeat.IsLost(city));
    }

    [Fact]
    public void IsToldOnlyOnce()
    {
        var city = City(people: 0, most: 0);
        Add(city, Fleets.Warship, 1);
        var (told, lost) = Live(city);
        Assert.Equal((1, 1), (told, lost));
        Assert.True(city.IsLost);
        Assert.Equal((0, 1), Live(city)); // as after loading it again
    }

    private static (int Told, int Lost) Live(SavedCity city)
    {
        int told = 0, lost = 0;
        var life = new CityLife(city, BuildingModels.Parse("10,Hut,{,0,0,0,0,0,0,0,0,0,0,}\n"), seed: 1);
        life.Announced += message => told += message == 311 ? 1 : 0;
        life.Lost      += () => lost++;
        for (int i = 0; i < 5; i++) life.Advance();
        return (told, lost);
    }
}
