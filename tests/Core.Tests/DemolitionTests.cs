using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;
using static CityLifeTests;

public class DemolitionTests
{
    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly Construction _construction;

    public DemolitionTests()
    {
        (_city, _life, _construction) = Village();
        _construction.Rules = new TestRules { MonumentAt = _life.Site.MonumentAt };
    }

    private int Count(int type) => _city.Buildings().Count(b => b.Type == type);

    private void Mark(MonumentPlan plan, int west, int north)
    {
        BitConverter.TryWriteBytes(_city.File[75].AsSpan(1288), (short)plan.Number);
        _city.Map.Monument = plan.Archive;
        Assert.Equal(BuildResult.Done, Place(_construction, plan.Type, west + plan.Handle.X, north + plan.Handle.Y));
    }

    private void Cover((int X, int Y) at, Terrain terrain)
    {
        _city.Map.SetCell(at.X, at.Y, _city.Map.CellAt(at.X, at.Y) with { Terrain = terrain });
        _construction.Forget([at]);
    }

    [Fact]
    public void AMonumentGoesWholeOnlyIfThePlayerSaysSo()
    {
        const int west = 22, north = 14;
        var mastaba = MonumentPlan.Numbered(18)!;
        Mark(mastaba, west, north);
        (int, int) tree = (west - 1, north), other = (west + 1, north + 1);
        Cover(tree, Terrain.Tree);
        int funds = _city.Funds;

        // The preview shows all that may go. Without a yes only the tree does.
        _construction.Preview(BuildTool.Clear, tree, other);
        Assert.Equal((Doubt.Monument, 2 * CityModels.ClearCost), (_construction.Doubt, _construction.Cost));
        _construction.Preview(BuildTool.Clear, tree, other, Doubt.None);
        Assert.Equal(BuildResult.Done, _construction.Commit());
        Assert.Equal((mastaba.Parts.Count, (Terrain)0, funds - CityModels.ClearCost), (Count(BuildingCatalog.Monument), _city.Map.TerrainAt(west - 1, north) & Terrain.Tree, _city.Funds));

        _construction.Preview(BuildTool.Clear, other, other, Doubt.Monument);
        Assert.Equal(BuildResult.Done, _construction.Commit());
        Assert.Equal((0, 0), (Count(BuildingCatalog.Monument), Count(BuildingCatalog.MonumentEntry)));
        Assert.Equal(funds - 2 * CityModels.ClearCost, _city.Funds);
        for (int y = north; y < north + mastaba.Rows; y++)
            for (int x = west; x < west + mastaba.Columns; x++) Assert.Equal((0, (Terrain)0), (_city.BuildingAt(x, y), _city.Map.TerrainAt(x, y) & (Terrain.Building | Terrain.OpenSite)));
        for (int i = 0; i < SavedCity.StepsPerDay; i++) _life.Advance();
        Mark(mastaba, west, north); // there is room for it again
    }

    [Fact]
    public void ACausewayGoesWithItsPyramid()
    {
        const int west = 4, north = 15, row = north + 9;
        var plan = (Pyramid)MonumentPlan.Numbered(11)!;
        for (int y = 13; y < 40; y++)
            for (int x = 20; x < 40; x++)
                if (x is 20 or >= 30) _city.Map.SetCell(x, y, _city.Map.CellAt(3, 20) with { Terrain = x >= 31 ? Terrain.Water : Terrain.Groundwater });
        _construction.Forget([.. from y in Enumerable.Range(13, 27) from x in Enumerable.Range(20, 20) select (x, y)]);
        Mark(plan, west, north);

        _construction.Preview(BuildTool.Clear, (west, north), (west, north), Doubt.Monument);
        Assert.Equal(BuildResult.Done, _construction.Commit());
        Assert.Equal(0, Count(BuildingCatalog.Monument));
        Assert.All(Enumerable.Range(west, 29), x => Assert.Equal((Terrain)0, _city.Map.TerrainAt(x, row) & (Terrain.OpenSite | Terrain.Building)));
        Assert.Equal(Terrain.Water, _city.Map.TerrainAt(31, row) & Terrain.Water);
    }

    [Fact]
    public void AYesIsOnlyForWhatWasAsked()
    {
        const int west = 22, north = 14;
        Mark(MonumentPlan.Numbered(18)!, west, north);
        Place(_construction, Forts.Infantry, west - 1, north + 14);
        Assert.Equal(1, Count(Forts.Fort));

        _construction.Preview(BuildTool.Clear, (west, north), (west, north + 15));
        Assert.Equal(Doubt.Monument, _construction.Doubt); // one question at a time
        _construction.Preview(BuildTool.Clear, (west, north), (west, north + 15), Doubt.Monument);
        _construction.Commit();
        Assert.Equal((0, 1), (Count(BuildingCatalog.Monument), Count(Forts.Fort)));

        _construction.Preview(BuildTool.Clear, (west, north), (west, north + 15));
        Assert.Equal(Doubt.Fort, _construction.Doubt);
        _construction.Preview(BuildTool.Road, (2, 2), (2, 2));
        Assert.Equal(Doubt.None, _construction.Doubt);
    }
}
