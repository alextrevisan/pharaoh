using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;
using static CityLifeTests;

/// <summary>What the city tells the screen when the player orders something, and in which order.</summary>
public class CityNewsTests
{
    private const int Barley = 14, Loads = 5;

    /// <summary>All that the city tells from now on about its cells and its numbers.</summary>
    internal static List<string> Listen(CityLife life)
    {
        var told = new List<string>();
        life.Changed       += _ => told.Add("changed");
        life.StatusChanged += () => told.Add("status");
        return told;
    }

    /// <summary>A village with a storage yard that holds some of a good.</summary>
    private static (SavedCity City, CityLife Life, Construction Construction) Stocked(int resource, Action<SavedCity>? before = null)
    {
        var (city, life, construction) = Village();
        life.SharesLabor = true; // a yard with nobody in it takes nothing
        before?.Invoke(city);
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StorageYard, 17, 22));
        life.Commands.InstructionsAt(17, 22)!.Orders[resource] = StorageOrder.Accept; // a yard takes only what the city has use for
        var space = city.Buildings().First(b => b.Type == BuildingCatalog.StorageSpace);
        (space.Stored, space.Goods) = (resource, 700);
        while (life.Advance() is not (TimePassed.Month or TimePassed.Year)) { } // what was built is told with the time
        return (city, life, construction);
    }

    /// <summary>An event of the scenario that starts next month.</summary>
    private static int Add(SavedCity city, EventKind kind, int item, int amount)
    {
        var added  = city.Events.Add(-1)!.Value;
        var record = city.File[136].AsSpan(4 + added.Number * 124, 124);
        int years  = city.CurrentYear - city.Scenario.StartYear, next = city.CurrentMonth + 1;
        (record[2], record[3]) = ((byte)kind, (byte)(next % SavedCity.MonthsPerYear));
        record.Slice(106, 4).Fill(6);
        foreach (var (at, value) in new[] { (4, item), (12, amount), (20, years + next / SavedCity.MonthsPerYear), (28, 1), (36, -1), (38, -1), (44, 8), (52, -1), (82, -1), (84, -1) })
            BitConverter.TryWriteBytes(record[at..], (short)value);
        return added.Number;
    }

    [Theory]
    [InlineData(Barley, "changed", "status")] // the goods leave the yard
    [InlineData(EventItems.Deben, "status")]
    public void ARequestThatIsAnsweredTellsItsCellsAndThenTheNumbers(int item, params string[] expected)
    {
        int number = 0;
        var (city, life, _) = Stocked(Barley, city => number = Add(city, EventKind.Request, item, Loads));
        var request = city.Events[number];
        var told = Listen(life);

        Assert.True(life.Commands.Answer(request));
        Assert.Equal(expected, told);

        told.Clear();
        Assert.False(life.Commands.Answer(request));
        Assert.Empty(told);
    }

    [Theory]
    [InlineData(GiftAnswer.Accept, "changed", "status")]
    [InlineData(GiftAnswer.Refuse, "status")]
    public void AGiftThatIsAnsweredTellsItsCellsAndThenTheNumbers(GiftAnswer answer, params string[] expected)
    {
        int gift = 0;
        var (_, life, _) = Stocked(Barley, city => gift = Add(city, EventKind.Gift, Barley, Loads));
        var told = Listen(life);

        Assert.True(life.Commands.Answer(gift, answer));
        Assert.Equal(expected, told);

        told.Clear();
        Assert.False(life.Commands.Answer(gift, answer));
        Assert.Empty(told);
    }

    [Fact]
    public void ABurialTellsItsCellsAndThenTheNumbers()
    {
        var (_, life, _) = Stocked(Building.Beer, city => BitConverter.TryWriteBytes(city.File[75].AsSpan(1296 + Building.Beer * 4), 5));
        var told = Listen(life);

        Assert.True(life.Commands.Bury(Building.Beer, 1));
        Assert.Equal(["changed", "status"], told);

        told.Clear();
        Assert.False(life.Commands.Bury(Building.Linen, 1));
        Assert.Empty(told);
    }

    [Fact]
    public void WhatIsClearedTellsOnlyOfThePeopleWhoLostTheirHome()
    {
        var (city, life, construction) = Village();
        var told = Listen(life);

        construction.Preview(BuildTool.Road, (8, 14), (12, 14));
        Assert.Equal(BuildResult.Done, construction.Commit());
        Assert.Empty(told); // nobody came or went, and the cells are told with the time

        int before = city.Population;
        construction.Preview(BuildTool.Clear, (8, 11), (19, 12));
        construction.Commit();
        Assert.True(city.Population < before);
        Assert.Equal(["status"], told);
    }

    [Fact]
    public void PrioritiesAndClosedWorkplacesTellNothing()
    {
        var (city, life, construction) = Village();
        life.SharesLabor = true;
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.GoldMine, 5, 8));
        for (int i = 0; i < 40 * SavedCity.StepsPerDay; i++) life.Advance();
        var mine = city.Buildings().Single(b => b.Type == BuildingCatalog.GoldMine);
        Assert.True(mine.Workers > 0);
        var told = Listen(life);

        life.Commands.SetPriority(Sector.Industry, 1);
        life.Commands.CloseAt(5, 8, true);
        Assert.Equal(0, mine.Workers);
        life.Commands.CloseAt(5, 8, false);
        life.Commands.CloseAt(30, 30, true); // nothing is there

        Assert.Empty(told);
    }
}
