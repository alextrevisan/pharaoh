using Pharaoh.Core.GameData;
using Xunit;

/// <summary>What each category of the panel offers.</summary>
public class BuildingMenuTests
{
    private const int Industry = 4, Entertainment = 6, Religion = 7;

    private static int[] TypesOf(int category) => BuildingMenu.For(category, _ => true).Select(entry => entry.Type).ToArray();

    [Fact]
    public void WorkshopsComeInTheOrderOfTheOriginal() => Assert.Equal([3, 113, 114, 110, 111, 203, 204, 74, 232, 233, 4], TypesOf(Industry));

    [Fact]
    public void ComplexesComeAfterTheTemples() => Assert.Equal([150, 96, 97, 48, BuildingCatalog.FestivalSquare], TypesOf(Religion));

    [Fact]
    public void TheFestivalSquareIsAmongTheReligiousBuildings()
    {
        Assert.Equal(BuildingCatalog.FestivalSquare, TypesOf(Religion)[^1]);
        Assert.DoesNotContain(BuildingCatalog.FestivalSquare, TypesOf(Entertainment));
    }
}
