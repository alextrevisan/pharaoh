using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

public class VictoryTests
{
    private static readonly MissionResult Result = new(3, 50, 239, 1310, 22, 2);

    private static SavedCity City(int houses, int level, int? population = null)
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), 40);
        BitConverter.TryWriteBytes(file[75].AsSpan(860), houses);
        BitConverter.TryWriteBytes(file[75].AsSpan(864), level);
        BitConverter.TryWriteBytes(file[75].AsSpan(896), population == null ? 0 : 1);
        BitConverter.TryWriteBytes(file[75].AsSpan(900), population ?? 0);
        return SavedCity.From(file)!;
    }

    private static void AddHouse(SavedCity city, int level, int people)
    {
        var house = city.BuildingStore.New()!.Value;
        (house.Type, house.Level, house.Population) = (Building.FirstHouse + level, level, people);
    }

    [Fact]
    public void NeedsEnoughInhabitedHousesOfTheLevelOrAbove()
    {
        var city = City(houses: 2, level: 2);
        AddHouse(city, 2, 5);
        AddHouse(city, 1, 5);
        AddHouse(city, 2, 0);
        Assert.False(Victory.IsWon(city));
        AddHouse(city, 3, 5);
        Assert.True(Victory.IsWon(city));
    }

    [Fact]
    public void NeedsThePopulationToo()
    {
        var city = City(houses: 0, level: 0, population: 100);
        Assert.False(Victory.IsWon(city));
        city.Population = 100;
        Assert.True(Victory.IsWon(city));
    }

    [Fact]
    public void CityWithoutGoalsIsNeverWon() => Assert.False(Victory.IsWon(City(houses: 0, level: 10)));

    [Fact]
    public void ScoreIsTheOneOfTheOriginal() => Assert.Equal(1810, Result.Score);

    [Fact]
    public void ProgressKeepsTheMissionAndItsBestResult()
    {
        var progress = PlayerDat.CreateEmpty();
        PlayerDat.Complete(progress, Result, "Kiya");
        PlayerDat.Complete(progress, Result with { Funds = 0 }, "Kiya");
        Assert.True(PlayerDat.IsMissionCompleted(progress, 3));
        Assert.False(PlayerDat.IsMissionCompleted(progress, 4));
        Assert.Equal(new ScoreEntry(1810, 3, "Kiya", 22, 2), HighScores.Parse(progress[(11476 + 3 * 76)..]).Single());
    }

    [Fact]
    public void AMissionWonWithoutAnyScoreCountsToo()
    {
        var progress = PlayerDat.CreateEmpty();
        PlayerDat.Complete(progress, Result with { Mission = 10, Funds = -500 }, "Kiya");
        Assert.True(PlayerDat.IsMissionCompleted(progress, 10));
    }

    [Fact]
    public void HighScoresStayInOrder()
    {
        var data = HighScores.Add(HighScores.Add([], Result, "Kiya"), Result with { Funds = 5000 }, "Teti");
        Assert.Equal(7600, data.Length);
        Assert.Equal(["Teti", "Kiya"], HighScores.Parse(data).Select(entry => entry.Family));
    }
}
