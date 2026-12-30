using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;
using static CityLifeTests;

/// <summary>What the foreman of a monument tells about how far it is, and the stone that is missing.</summary>
public class MonumentAccountTests
{
    private const int Bricks = BuildingCatalog.Bricks, Limestone = BuildingCatalog.Limestone;

    private static string LinesOf(MonumentAccount account) => string.Join(" ", account.Lines().Select(line => string.Join("+", line.Parts.Cast<GameTextLine>().Select(text => text.Line))));

    [Fact]
    public void EachThingHasItsPhrase()
    {
        var account = new MonumentAccount(3, 40, [(Bricks, 5), (Limestone, 1)]) { Courses = 2, Course = [(Bricks, 1), (Limestone, 0)], Total = [(Bricks, 9), (Limestone, 3)] };
        Assert.Equal("61 64+65 70", LinesOf(account));
        Assert.Equal("61 63+66 69", LinesOf(account with { Courses = 1, Course = [(Bricks, 0), (Limestone, 1)], Left = [(Bricks, 0), (Limestone, 1)] }));
        Assert.Equal("61 62+67 68", LinesOf(account with { Courses = 0, Course = [(Bricks, 1), (Limestone, 1)], Left = [(Bricks, 3), (Limestone, 0)] }));
        Assert.Equal("61", LinesOf(account with { Course = [], Left = [] }));
        Assert.Equal("72", LinesOf(account with { Percent = 100 }));
        Assert.Equal("71", LinesOf(account with { Percent = 100, Total = [(Bricks, 9)] }));
        Assert.Empty(new MonumentAccount(22, 100, []).Lines());

        var values = account.Lines().Last().Values;
        Assert.Equal([2000, new GameTextLine(178, 94)], values["quantity_needed_remainder_main"]);
        Assert.Equal([5, new GameTextLine(8, 55)], values["number_loads_remainder_main"]);
        Assert.Equal([4, new GameTextLine(178, 91)], values["quantity_needed_remainder_secondary"]);
        Assert.Equal([1, new GameTextLine(8, 54)], values["number_loads_remainder_secondary"]);
        Assert.Equal(["40%"], values["percent_complete"]);
        Assert.Equal([new GameTextLine(178, 77)], values["monument_name"]);
    }

    [Theory]
    [InlineData(18, 22, 14)] // a mastaba
    [InlineData(3, 22, 14)]  // a pyramid of bricks and limestone
    public void TheCountGoesDownWithEachLayer(int number, int west, int north)
    {
        var plan = MonumentPlan.Numbered(number)!;
        var (city, life, construction) = Village();
        BitConverter.TryWriteBytes(city.File[75].AsSpan(1288), (short)number);
        city.Map.Monument = plan.Archive.ToLowerInvariant();
        Assert.Equal(BuildResult.Done, Place(construction, plan.Type, west + plan.Handle.X, north + plan.Handle.Y));
        var scene     = new CityScene(city, CityModels, new Random(1));
        var monuments = Monuments.Of(scene, new Walking(scene), new Storage(scene));
        Building Door() => city.Buildings().First(b => b.Type == BuildingCatalog.Monument);

        var first = monuments.Pyramids.AccountOf(Door());
        Assert.InRange(first.Percent, 0, 4);
        Assert.Equal((0, 0), (first.Courses, first.Course.Count)); // the ground comes first
        Assert.Equal(first.Total, first.Left);
        Assert.Equal(plan.Materials, first.Total.Select(each => each.Material));
        Assert.All(first.Total, each => Assert.True(each.Loads > 0));

        var seen = new List<MonumentAccount>();
        while (!monuments.Pyramids.IsDone(Door()) && seen.Count < 20000)
        {
            city.StepsOfHelp = 2;
            monuments.Pyramids.ContinueHelp();
            seen.Add(monuments.Pyramids.AccountOf(Door()));
        }
        var last = seen[^1];
        Assert.Equal((100, 0), (last.Percent, last.Left.Sum(each => each.Loads)));
        Assert.Equal(first.Total, last.Total);
        foreach (var (before, after) in seen.Zip(seen.Skip(1)))
        {
            Assert.True(after.Left.Sum(each => each.Loads) <= before.Left.Sum(each => each.Loads));
            if (after.Course.Count > 0) Assert.InRange(after.Courses, before.Courses, before.Courses + 1);
        }
        int top = plan.Parts.Select((_, part) => plan.LayersBelow(plan.LastStepOf(part)) + plan.LayersOf(plan.LastStepOf(part))).Max();
        Assert.Equal(top - 1, seen.Max(each => each.Courses));
    }
}
