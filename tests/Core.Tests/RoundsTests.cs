using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class RoundsTests
{
    private static BuildTool Tool(int type) => BuildTool.For(BuildingCatalog.Find(type)!);

    // What is foretold is where they do go, in the four rounds.
    [Theory]
    [InlineData(BuildingCatalog.Police, false)]
    [InlineData(BuildingCatalog.Physician, false)]
    [InlineData(BuildingCatalog.WaterSupply, false)]
    [InlineData(BuildingCatalog.WaterSupply, true)]
    [InlineData(BuildingCatalog.Police, true)]
    [InlineData(BuildingCatalog.Physician, true)]
    public void WalkersGoWhereItWasShown(int type, bool isForced)
    {
        var (city, life, construction) = CityLifeTests.Village();
        (life.SharesLabor, life.ForcesWalkers) = (true, isForced); // recruiters would take some of the turns
        foreach (var (from, to) in new[] { ((20, 16), (32, 16)), ((32, 10), (32, 16)) })
        {
            construction.Preview(BuildTool.Road, from, to);
            construction.Commit();
        }
        var shown = life.RoundsOf(Tool(type), 25, 11).Select(cell => (cell.X, cell.Y)).ToHashSet();
        Assert.Equal(BuildResult.Done, CityLifeTests.Place(construction, type, 25, 11));
        int id = city.Buildings().Single(b => b.Type == type).Id;

        var passed = new HashSet<(int, int)>();
        var trip   = new HashSet<(int, int)>();
        var next   = Next(life.RoundsOf(Tool(type), 25, 11));
        int rounds = 0;
        bool wasOut = false;
        for (int step = 0; step < 400 * SavedCity.StepsPerDay && (rounds < 4 || wasOut); step++)
        {
            life.Advance();
            var walkers = city.Figures().Where(f => f.Building == id && Services.Has(f.Type)).ToArray();
            if (walkers.Length > 0 && !wasOut)
            {
                rounds++;
                Assert.Equal(next, Next(life.RoundsOf(25, 11))); // whoever is out does the round that was next
            }
            if (walkers.Length == 0 && wasOut)
            {
                Assert.Equal(next, trip.Order());
                trip.Clear();
                next = Next(life.RoundsOf(25, 11));
            }
            trip.UnionWith(walkers.Select(f => f.At));
            wasOut = walkers.Length > 0;
            passed.UnionWith(walkers.Select(f => f.At));
        }
        Assert.Equal(4, rounds);
        Assert.Equal(passed.Order(), shown.Order());

        static (int, int)[] Next(IEnumerable<PatrolledCell> cells) => cells.Where(cell => cell.IsNext).Select(cell => (cell.X, cell.Y)).Order().ToArray();
    }

    // Beside the end of a street, one of the sides has only a few cells: they come back past the door and go on.
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    public void ADeadEndIsNotAWholeRound(int side)
    {
        var (city, life, construction) = CityLifeTests.Village();
        (life.SharesLabor, life.ForcesWalkers) = (true, true);
        construction.Preview(BuildTool.Road, (21, 20), (33, 20));
        construction.Commit();
        Assert.Equal(BuildResult.Done, CityLifeTests.Place(construction, BuildingCatalog.Firehouse, 31, 21));
        city.Buildings().Single(b => b.Type == BuildingCatalog.Firehouse).RoamDirection = side;
        var next = life.RoundsOf(31, 21).Where(cell => cell.IsNext).Select(cell => (cell.X, cell.Y)).ToHashSet();
        Assert.Superset(Enumerable.Range(21, 11).Select(x => (x, 20)).ToHashSet(), next);
    }

    [Fact]
    public void ShowingThemLeavesNoTrace()
    {
        var (city, life, _) = CityLifeTests.Village();
        int people = city.Figures().Count();
        var cells  = life.RoundsOf(Tool(BuildingCatalog.Firehouse), 22, 11);
        Assert.NotEmpty(cells);
        Assert.Contains(cells, cell => cell.IsNext);
        Assert.Equal(cells, life.RoundsOf(Tool(BuildingCatalog.Firehouse), 22, 11));
        Assert.Equal(people, city.Figures().Count());
    }

    [Theory]
    [InlineData(BuildingCatalog.Granary, 22, 11)] // nobody wanders from there
    [InlineData(BuildingCatalog.Firehouse, 28, 24)] // far from any road
    public void OthersHaveNone(int type, int x, int y)
    {
        var (_, life, _) = CityLifeTests.Village();
        Assert.Empty(life.RoundsOf(Tool(type), x, y));
    }
}
