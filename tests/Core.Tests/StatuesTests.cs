using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class StatuesTests
{
    [Theory]
    [InlineData(BuildingCatalog.SmallStatue, 2297, 2301, 835, 839, 2298)]
    [InlineData(BuildingCatalog.MediumStatue, 2305, 2309, 827, 831, 2306)]
    [InlineData(BuildingCatalog.LargeStatue, 2313, 2317, 819, 823, 2314)]
    public void TurningGoesThroughTheStylesAndThenToTheNextSide(int type, params int[] images)
    {
        var tool = BuildTool.For(BuildingCatalog.Find(type)!);
        var seen = new List<GameImage>();
        for (int turn = 0; turn < 16; turn++, tool = tool.Turned()) seen.Add(tool.Kind!.Image);

        Assert.Equal(images, seen.Take(images.Length).Select(image => image.Index));
        Assert.Equal(16, seen.Distinct().Count());
        Assert.Equal(BuildTool.For(BuildingCatalog.Find(type)!), tool); // all the way around
        Assert.All(seen, image => Assert.Equal(type, BuildingCatalog.DrawnWith(image)?.Type));
    }

    [Theory]
    [InlineData(0, 0x02)]
    [InlineData(1, 0x12)]
    [InlineData(3, 0x32)]
    [InlineData(4, 0x03)]
    [InlineData(8, 0x00)]
    [InlineData(12, 0x01)]
    public void TheStatueIsKeptAsInTheOriginal(int turns, int look)
    {
        var (city, _, construction) = CityLifeTests.Village();
        var tool = BuildTool.For(BuildingCatalog.Find(BuildingCatalog.LargeStatue)!);
        for (int turn = 0; turn < turns; turn++) tool = tool.Turned();
        construction.Preview(tool, (22, 5), (22, 5));
        Assert.Equal(BuildResult.Done, construction.Commit());

        var statue = city.Buildings().Single(b => b.Type == BuildingCatalog.LargeStatue);
        Assert.Equal((tool.Kind!.Image, look), (city.Map.ImageAt(statue.X, statue.Y)!.Value, statue.Side));
    }
}
