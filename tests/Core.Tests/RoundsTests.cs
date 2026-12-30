using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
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
        var shown = life.View.RoundsOf(Tool(type), 25, 11);
        Assert.Equal(BuildResult.Done, CityLifeTests.Place(construction, type, 25, 11));
        Assert.Equal(shown, life.View.RoundsOf(25, 11)); // the same once it is there
        int id = city.Buildings().Single(b => b.Type == type).Id;

        var passed = new Dictionary<(int, int), int>();
        var (exits, entrances) = (new HashSet<(int, int)>(), new HashSet<(int, int)>());
        int rounds = 0;
        (int, int)? last = null;
        for (int step = 0; step < 400 * SavedCity.StepsPerDay && (rounds < 4 || last != null); step++)
        {
            life.Advance();
            var walker = city.Figures().Where(f => f.Building == id && Services.Has(f.Type)).Select(f => ((int, int)?)f.At).SingleOrDefault();
            if (walker is { } at && at != last)
            {
                passed[at] = passed.GetValueOrDefault(at) + 1;
                if (last == null && ++rounds > 0) exits.Add(at);
            }
            if (walker == null && last is { } home) entrances.Add(home);
            last = walker;
        }
        Assert.Equal(4, rounds);
        Assert.Equal(passed.Select(each => (each.Key, each.Value)).Order(), shown.Select(cell => ((cell.X, cell.Y), cell.Times)).Order());
        Assert.Equal(exits, shown.Where(cell => cell.IsExit).Select(cell => (cell.X, cell.Y)).ToHashSet());
        Assert.Equal(entrances, shown.Where(cell => cell.IsEntrance).Select(cell => (cell.X, cell.Y)).ToHashSet());
    }

    // An overlay shows the rounds of all the buildings that it is about, and what is about to be built adds its own.
    [Fact]
    public void OverlaysShowTheRoundsOfTheirBuildings()
    {
        var (_, life, construction) = CityLifeTests.Village();
        Assert.Equal(BuildResult.Done, CityLifeTests.Place(construction, BuildingCatalog.Firehouse, 25, 11));
        Assert.Equal(BuildResult.Done, CityLifeTests.Place(construction, BuildingCatalog.Police, 27, 11));
        life.View.ForgetRounds();
        var fire   = life.View.RoundsOf(25, 11);
        var police = life.View.RoundsOf(27, 11);
        Assert.Empty(life.View.RoundsOnOverlay());

        life.View.Choose(Overlay.Fire);
        Assert.Equal(fire, life.View.RoundsOnOverlay());
        Assert.Equal(police, life.View.RoundsOf(27, 11));
        Assert.Equal(fire, life.View.RoundsOf(Tool(BuildingCatalog.Well), 30, 11));
        int Total(IEnumerable<PatrolledCell> cells) => cells.Sum(cell => cell.Times);
        var second = life.View.RoundsOf(Tool(BuildingCatalog.Firehouse), 30, 11);
        Assert.True(Total(second) > Total(fire));
        Assert.Equal(2, second.Count(cell => cell.IsExit));
        Assert.Single(life.View.RoundsOf(Tool(BuildingCatalog.Police), 30, 11), cell => cell.IsExit);

        life.View.Choose(Overlay.Crime);
        Assert.Equal(police, life.View.RoundsOnOverlay());
        life.View.Choose(Overlay.Desirability);
        Assert.Empty(life.View.RoundsOnOverlay());
    }

    // Beside the end of a street, one of the sides has only a few cells: they come back past the door and go on.
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    public void ADeadEndIsNotAWholeRound(int side)
    {
        var (city, _, construction) = CityLifeTests.Village();
        construction.Preview(BuildTool.Road, (21, 20), (33, 20));
        construction.Commit();
        Assert.Equal(BuildResult.Done, CityLifeTests.Place(construction, BuildingCatalog.Firehouse, 31, 21));
        var station = city.Buildings().Single(b => b.Type == BuildingCatalog.Firehouse);
        (station.RoamDirection, station.Road) = (side, (31, 20));
        var walking = new Walking(new CityScene(city, CityLifeTests.CityModels, new Random(1)));
        var marshal = walking.Appear(Fires.Marshal, station.Road, FigureAction.Roaming)!.Value;
        walking.StartCircuit(marshal, station);
        var passed = new HashSet<(int, int)>();
        do passed.Add(marshal.At);
        while (walking.Patrol(marshal, station, FigureAction.Roaming));
        Assert.Superset(Enumerable.Range(21, 11).Select(x => (x, 20)).ToHashSet(), passed);
    }

    [Fact]
    public void ShowingThemLeavesNoTrace()
    {
        var (city, life, _) = CityLifeTests.Village();
        int people = city.Figures().Count();
        var cells  = life.View.RoundsOf(Tool(BuildingCatalog.Firehouse), 22, 11);
        Assert.NotEmpty(cells);
        Assert.Equal(cells, life.View.RoundsOf(Tool(BuildingCatalog.Firehouse), 22, 11));
        Assert.Equal(people, city.Figures().Count());
    }

    [Theory]
    [InlineData(BuildingCatalog.Granary, 22, 11)] // nobody wanders from there
    [InlineData(BuildingCatalog.Firehouse, 28, 24)] // far from any road
    public void OthersHaveNone(int type, int x, int y)
    {
        var (_, life, _) = CityLifeTests.Village();
        Assert.Empty(life.View.RoundsOf(Tool(type), x, y));
    }
}
