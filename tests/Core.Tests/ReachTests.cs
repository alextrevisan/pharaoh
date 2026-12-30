using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class ReachTests
{
    private static BuildTool Tool(int type) => BuildTool.For(BuildingCatalog.Find(type)!);

    // What is foretold is what the city measures once the building is there.
    [Theory]
    [InlineData(BuildingCatalog.PapyrusMaker)]
    [InlineData(BuildingCatalog.Granary)]
    [InlineData(BuildingCatalog.StorageYard)]
    [InlineData(64)]
    [InlineData(BuildingCatalog.JugglerSchool)]
    [InlineData(BuildingCatalog.Police)]
    [InlineData(BuildingCatalog.Garden)]
    [InlineData(BuildingCatalog.TaxCollector)]
    [InlineData(BuildingCatalog.Booth, 20, 9)]
    [InlineData(BuildingCatalog.Bandstand, 20, 9)]
    public void TheReachIsWhatChangesOnceBuilt(int type, int x = 24, int y = 15)
    {
        var (city, life, construction) = CityLifeTests.Village();
        var before   = Measure(city);
        var expected = life.View.ReachOf(Tool(type), x, y).ToDictionary(cell => (cell.X, cell.Y), cell => cell.Kind == ReachKind.Pleasant ? cell.Strength : -cell.Strength);
        construction.Preview(Tool(type), (x, y), (x, y));
        construction.Commit();

        var after = Measure(city);
        Assert.NotEmpty(expected);
        for (int row = 0; row < city.Map.Size; row++)
            for (int column = 0; column < city.Map.Size; column++)
                Assert.Equal(((column, row), expected.GetValueOrDefault((column, row))), ((column, row), after[column, row] - before[column, row]));
    }

    [Fact]
    public void AWellShowsWhereItsWaterGets()
    {
        var (_, life, _) = CityLifeTests.Village();
        var cells = life.View.ReachOf(Tool(BuildingCatalog.Well), 24, 15);
        Assert.Equal(24, cells.Count);
        Assert.All(cells, cell => Assert.Equal(ReachKind.Water, cell.Kind));
        Assert.Equal((22, 13, 26, 17), (cells.Min(c => c.X), cells.Min(c => c.Y), cells.Max(c => c.X), cells.Max(c => c.Y)));
    }

    [Fact]
    public void RoadsAndHousesHaveNone()
    {
        var (_, life, _) = CityLifeTests.Village();
        Assert.Empty(life.View.ReachOf(BuildTool.Road, 24, 15));
        Assert.Empty(life.View.ReachOf(BuildTool.House, 24, 15));
    }

    private static int[,] Measure(SavedCity city)
    {
        var scene = new CityScene(city, CityLifeTests.CityModels, new System.Random(1));
        new Desirability(scene).Measure();
        return scene.Pleasantness;
    }
}
