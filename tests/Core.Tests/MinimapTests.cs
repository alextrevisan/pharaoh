using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

public class MinimapTests
{
    // Pairs of terrain and image read from the original's screen; the unnamed bits come from the files.
    [Theory]
    [InlineData(0x0, 7, 1766)]
    [InlineData(0x80, 11, 1762)]
    [InlineData(0x4000004, 6, 1769)]
    [InlineData(0x81, 7, 1774)]
    [InlineData(0x2, 4, 1777)]
    [InlineData(0x20000002, 5, 1778)]
    [InlineData(0x880, 6, 1783)]
    [InlineData(0x10080, 3, 1784)]
    [InlineData(0x40000, 3, 1771)]
    [InlineData(0x40000, 4, 1775)]
    [InlineData(0xc0, 3, 1785)]
    [InlineData(0x8c0, 7, 1785)]
    [InlineData(0x2000080, 7, 2016)]
    [InlineData(0x80005, 1, 2021)]
    [InlineData(0x20, 1, 1995)]
    [InlineData(0x800000 | 0x4000, 1, 2005)]
    public void MatchesTheOriginal(uint terrain, byte random, int image) =>
        Assert.Equal(image, Minimap.ImageOf((Terrain)terrain, random));

    [Theory]
    [InlineData(10, 1, 1786)] // a house
    [InlineData(15, 2, 1787)]
    [InlineData(BuildingCatalog.StorageYard, 3, 1957)]
    [InlineData(BuildingCatalog.Bandstand, 3, 1962)]
    [InlineData(99, 1, 2005)] // ruins have no color
    public void EachKindOfBuildingHasItsColor(int type, int size, int image) =>
        Assert.Equal([new MinimapDot(image, 0, 1 - size)], Minimap.DotsOf(type, Terrain.Building, size));

    [Fact]
    public void TheLargestBuildingsAreMadeOfFourDrawings()
    {
        var dots = Minimap.DotsOf(BuildingCatalog.StorageYard, Terrain.Building, 6);
        Assert.Equal(4, dots.Length);
        Assert.All(dots, dot => Assert.Equal(1957, dot.Image));
    }

    [Fact]
    public void AStageShowsTheRoadUnderIt() =>
        Assert.Equal(1785, Minimap.DotsOf(BuildingCatalog.Booth, Terrain.Building | Terrain.Road, 1)[0].Image);

    [Theory]
    [InlineData(Army.Archer, MinimapMark.Own)]
    [InlineData(Navy.Warship, MinimapMark.Own)]
    [InlineData(Crime.Thief, MinimapMark.Own)]
    [InlineData(43, MinimapMark.Enemy)]
    [InlineData(93, MinimapMark.Enemy)]
    [InlineData(82, MinimapMark.Beast)]
    [InlineData(4, null)] // a cart man
    public void SomeFiguresAreMarked(int type, MinimapMark? mark) => Assert.Equal(mark, MinimapFigures.MarkOf(type));
}
