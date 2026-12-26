using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

/// <summary>Choices of the player that the original does not have.</summary>
public class ConveniencesTests
{
    private static BuildTool Tool(int type) => BuildTool.For(BuildingCatalog.Find(type)!);

    private static (SavedCity City, CityLife Life, Construction Construction) Woods()
    {
        var village = CityLifeTests.Village();
        for (int y = 11; y < 15; y++)
            for (int x = 22; x < 28; x++)
                village.City.Map.SetCell(x, y, village.City.Map.CellAt(x, y) with { Terrain = Terrain.Tree | Terrain.Groundwater });
        return village;
    }

    [Fact]
    public void TreesAreInTheWayUnlessToldOtherwise()
    {
        var (city, _, construction) = Woods();
        Assert.Equal(BuildResult.Blocked, CityLifeTests.Place(construction, BuildingCatalog.PapyrusMaker, 22, 11));
        Assert.All(construction.FreeCells(Tool(BuildingCatalog.PapyrusMaker), 22, 11), Assert.False);
        Assert.Equal(0, city.Buildings().Count(b => b.Type == BuildingCatalog.PapyrusMaker));
    }

    [Fact]
    public void TreesGoWithWhatIsBuiltForThePriceOfClearingThem()
    {
        var (city, _, construction) = Woods();
        construction.ClearsTrees = true;
        Assert.All(construction.FreeCells(Tool(BuildingCatalog.PapyrusMaker), 22, 11), Assert.True);
        int funds = city.Funds, price = CityLifeTests.CityModels[BuildingCatalog.PapyrusMaker].Cost + 4 * CityLifeTests.CityModels.ClearCost;
        construction.Preview(Tool(BuildingCatalog.PapyrusMaker), (22, 11), (22, 11));
        Assert.Equal(price, construction.Cost);
        Assert.Equal(BuildResult.Done, construction.Commit());
        Assert.Equal(funds - price, city.Funds);
        Assert.Equal((Terrain)0, city.Map.TerrainAt(22, 11) & Terrain.Tree);
        Assert.Equal(Terrain.Tree, city.Map.TerrainAt(24, 11) & Terrain.Tree); // only those under it

        construction.Undo();
        Assert.Equal((funds, Terrain.Tree), (city.Funds, city.Map.TerrainAt(22, 11) & Terrain.Tree));
    }

    [Fact]
    public void RoadsAndPlotsGoThroughTheTreesToo()
    {
        var (city, _, construction) = Woods();
        construction.ClearsTrees = true;
        var models = CityLifeTests.CityModels;
        construction.Preview(BuildTool.Road, (23, 11), (23, 14));
        Assert.Equal(4 * (models.RoadCost + models.ClearCost), construction.Cost);
        construction.Commit();
        construction.Preview(BuildTool.House, (24, 11), (25, 12));
        Assert.Equal(4 * (models.HouseCost + models.ClearCost), construction.Cost);
        construction.Commit();
        Assert.Equal(Terrain.Road, city.Map.TerrainAt(23, 13) & (Terrain.Road | Terrain.Tree));
        construction.Preview(BuildTool.Clear, (26, 11), (26, 11));
        Assert.Equal(models.ClearCost, construction.Cost); // once
    }
}
