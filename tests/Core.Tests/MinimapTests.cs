using Pharaoh.Core.GameData;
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
    [InlineData(0x80005, 1, 2005)]
    public void MatchesTheOriginal(uint terrain, byte random, int image) =>
        Assert.Equal(image, Minimap.ImageOf((Terrain)terrain, random));
}
