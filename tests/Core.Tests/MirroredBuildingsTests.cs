using System;
using System.IO;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class MirroredBuildingsTests
{
    private static BuildTool Tool(int type) => BuildTool.For(BuildingCatalog.Find(type)!);

    [Fact]
    public void ATurnedBuildingStaysSoInTheSavedGame()
    {
        var (city, life, construction) = CityLifeTests.Village();
        construction.Preview(Tool(BuildingCatalog.Potter).Turned(), (22, 8), (22, 8));
        Assert.Equal(BuildResult.Done, construction.Commit());
        construction.Preview(Tool(BuildingCatalog.Potter), (25, 8), (25, 8));
        Assert.Equal(BuildResult.Done, construction.Commit());
        for (int step = 0; step < 3 * SavedCity.StepsPerDay; step++) life.Advance();

        string path = Path.GetTempFileName();
        try
        {
            city.Save(path);
            foreach (var each in new[] { city, SavedCity.Load(path)! })
            {
                Assert.Equal([true, false], each.Buildings().Where(b => b.Type == BuildingCatalog.Potter).OrderBy(b => b.X).Select(b => b.IsMirrored));
                Assert.True(each.Map.IsMirrored(22, 8) && each.Map.IsMirrored(23, 9));
                Assert.False(each.Map.IsMirrored(25, 8));
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void NothingIsLeftOfATurnedBuildingThatGoes()
    {
        var (city, _, construction) = CityLifeTests.Village();
        var turned = Tool(BuildingCatalog.Potter).Turned();
        construction.Preview(turned, (22, 7), (22, 7));
        Assert.True(city.Map.IsMirrored(22, 7));
        construction.Preview(turned.Turned(), (22, 7), (22, 7)); // R again, with the mouse still
        Assert.False(city.Map.IsMirrored(22, 7));

        construction.Preview(turned, (22, 7), (22, 7));
        construction.Commit();
        construction.Preview(BuildTool.Clear, (22, 7), (22, 7));
        Assert.False(city.Map.IsMirrored(22, 7));
        construction.Cancel();
        Assert.True(city.Map.IsMirrored(23, 8));
        construction.Undo();
        Assert.False(city.Map.IsMirrored(23, 8));
    }

    [Theory]
    [InlineData(60, true)]
    [InlineData(BuildingCatalog.Granary, true)]
    [InlineData(BuildingCatalog.GoldMine, true)]
    [InlineData(BuildingCatalog.Bazaar, true)]
    [InlineData(BuildingCatalog.StorageYard, false)]
    [InlineData(BuildingCatalog.Dock, false)]
    [InlineData(BuildingCatalog.GrainFarm, false)]
    [InlineData(BuildingCatalog.Roadblock, false)]
    [InlineData(BuildingCatalog.Garden, false)]
    public void OnlyWhatDoesNotDependOnItsSideTurns(int type, bool turns)
    {
        Assert.Equal(turns, BuildingCatalog.CanMirror(type));
        Assert.Equal(turns, Tool(type).Turned() != Tool(type));
        Assert.Equal(Tool(type), Tool(type).Turned().Turned());
    }
}
