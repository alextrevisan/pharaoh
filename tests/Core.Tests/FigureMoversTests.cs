using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;
using static CityLifeTests;

public class FigureMoversTests
{
    // The types that each one moves when they are not in a fight and have no building. Nobody moves the others.
    private static readonly (string Name, int[] Types)[] Calm =
    [
        ("Fleets.Move", [92, 93, 100, 101]),
        ("Navy.Move", [77, 78]),
        ("Combat.Fly", [60, 71]),
        ("Invasions.Move", [43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56, 57, 99]),
        ("Crime.Move", [23]),
        ("TombRobbers.Move", [24]),
        ("Army.Wave", [14]),
        ("Army.Move", [11, 12, 13]),
        ("Sentries.Move", [42]),
        ("Hunting.Move", [73]),
        ("Hunting.MoveSpear", [74]),
        ("Reeds.Move", [90]),
        ("Wood.Move", [75]),
        ("Industry.MoveYardMan", [9]),
        ("Farming.Move", [85]),
        ("Monuments.MoveLayer", [80, 81]),
        ("Monuments.MoveCarpenter", [79]),
        ("RoyalTombs.MoveArtisan", [108]),
        ("Sleds.Follow", [86, 96]),
        ("Food.MoveTrader", [26]),
        ("Caravans.Move", [19]),
        ("Caravans.Follow", [21]),
        ("Ships.Move", [20]),
        ("Fishing.Move", [25]),
        ("Docks.Move", [38]),
        ("Ferries.Move", [76]),
        ("Food.MoveBuyer", [39]),
        ("Food.MoveBoy", [66]),
        ("Hunting.MoveAnimal", [68, 69, 70]),
        ("Beasts.Move", [82, 83, 84, 102, 103, 104]),
        ("Shoals.Move", [95]),
        ("Immigration.Move", [1]),
        ("Immigration.MoveAway", [2]),
        ("Immigration.MoveHomeless", [3]),
        ("Labor.MoveRecruiter", [5]),
        ("Celebrants.Move", [91]),
        ("Health.Move", [98]),
        ("Services.Move", [7, 8, 10, 15, 16, 17, 18, 27, 29, 30, 31, 32, 33, 34, 87, 88, 89, 105]),
    ];

    // In a fight, these go on as before, and everyone else fights.
    private static readonly int[] KeepGoingInAFight = [92, 93, 100, 101, 77, 78, 68, 69, 70, 25, 20];

    private static string? CalmNameOf(int type) => Calm.SingleOrDefault(rule => rule.Types.Contains(type)).Name;

    private static (SavedCity City, CityLife Life, Figure Figure) Someone()
    {
        var (city, life, _) = Village();
        return (city, life, city.FigureStore.New()!.Value);
    }

    [Fact]
    public void EveryTypeIsMovedByItsOwn()
    {
        var (_, life, figure) = Someone();
        var expected = new List<string?>();
        var found    = new List<string?>();
        for (int type = 0; type <= byte.MaxValue; type++)
        {
            figure.Type = type;
            expected.Add($"{type} {CalmNameOf(type)}");
            found.Add($"{type} {life.Movers.NameFor(figure)}");
        }
        Assert.Equal(expected, found);
    }

    [Theory]
    [InlineData(4)] // dying
    [InlineData(5)] // fighting
    public void WhoIsInAFightGoesOnWithIt(int action)
    {
        var (_, life, figure) = Someone();
        figure.Action = (FigureAction)action;
        var expected = new List<string?>();
        var found    = new List<string?>();
        for (int type = 0; type <= byte.MaxValue; type++)
        {
            figure.Type = type;
            expected.Add($"{type} {(KeepGoingInAFight.Contains(type) ? CalmNameOf(type) : "Combat.Continue")}");
            found.Add($"{type} {life.Movers.NameFor(figure)}");
        }
        Assert.Equal(expected, found);
    }

    [Theory]
    [InlineData(BuildingCatalog.GoldMine, "Mining.Move")]
    [InlineData(BuildingCatalog.Brewery, "Industry.Move")]
    [InlineData(BuildingCatalog.Well, null)]
    public void TheManWithACartGoesByWhereHeComesFrom(int type, string? name)
    {
        var (city, life, figure) = Someone();
        var building = city.BuildingStore.New()!.Value;
        building.Create(type, 3, 3, 1, city.Map);
        (figure.Type, figure.Building) = (4, building.Id);
        Assert.Equal(name, life.Movers.NameFor(figure));
    }

    [Theory]
    [InlineData(15)]
    [InlineData(16)]
    [InlineData(17)]
    public void APerformerOnTheWayToAStageDoesNotWanderYet(int type)
    {
        var (_, life, figure) = Someone();
        (figure.Type, figure.Action) = (type, (FigureAction)10);
        Assert.Equal("Entertainment.Move", life.Movers.NameFor(figure));
    }

    [Fact]
    public void AnUnknownFigureStaysWhereItIs()
    {
        var (city, life, _) = Village();
        var walking = new Walking(new CityScene(city, CityModels, new System.Random(1)));
        var figure  = walking.Appear(byte.MaxValue, (10, 10), FigureAction.Roaming)!.Value;
        var at      = (figure.At, figure.Fine);
        for (int i = 0; i < CityClock.StepsPerDay; i++) life.Advance();
        Assert.True(figure.InUse);
        Assert.Equal((byte.MaxValue, at), (figure.Type, (figure.At, figure.Fine)));
    }
}
