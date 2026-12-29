using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;
using static CityLifeTests;

public class DayPlanTests
{
    // What is done in each step of the day, in this order. Nothing is done in the others.
    private static readonly Dictionary<int, string> Works = new()
    {
        [1]  = "gods, mood, crime, entertainment lesson",
        [4]  = "debt",
        [5]  = "give up, command, invasions",
        [12] = "forget houses",
        [21] = "roads, river",
        [23] = "houses",
        [25] = "workers, ferries",
        [28] = "wells, irrigation",
        [29] = "command, invasions",
        [31] = "mines, industry, wharves, efficiency, shipwrights, ferries, farms, reeds, trees, army, walkers",
        [34] = "money",
        [35] = "decay, entertainment",
        [37] = "desirability",
        [40] = "evolution, goods, education lesson, monuments lesson",
        [43] = "merge houses, fires",
        [44] = "fire risk",
        [45] = "break-ins",
    };

    [Fact]
    public void EveryStepOfTheDayHasItsWorksInOrder()
    {
        var (_, life, _) = Village();
        Assert.Equal(Enumerable.Range(0, SavedCity.StepsPerDay).Select(step => $"{step}: {Works.GetValueOrDefault(step)}"),
            Enumerable.Range(0, SavedCity.StepsPerDay).Select(step => $"{step}: {string.Join(", ", life.Day.NamesAt(step))}"));
    }

    [Fact]
    public void RunsOnlyTheWorksOfTheStepInTheOrderGiven()
    {
        var done = new List<string>();
        var plan = new DayPlan();
        plan.At(3, "first", () => done.Add("first"));
        plan.At(7, "other", () => done.Add("other"));
        plan.At(3, "second", () => done.Add("second"));
        plan.Run(3);
        plan.Run(4);
        Assert.Equal(["first", "second"], done);
    }
}
