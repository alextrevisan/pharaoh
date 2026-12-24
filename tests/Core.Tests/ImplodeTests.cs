using Pharaoh.Core.Formats.Util;
using Xunit;

public class ImplodeTests
{
    // Example published with the format: "AIAIAIAIAIAIA".
    private static readonly byte[] Sample = [0x00, 0x04, 0x82, 0x24, 0x25, 0x8f, 0x80, 0x7f];

    [Fact]
    public void Decompress_ReadsLiteralsAndOverlappingCopies() =>
        Assert.Equal("AIAIAIAIAIAIA"u8.ToArray(), Implode.Decompress(Sample, 13));

    [Theory]
    [InlineData(12)]
    [InlineData(14)]
    public void Decompress_WrongSizeIsNull(int size) => Assert.Null(Implode.Decompress(Sample, size));

    [Fact]
    public void Decompress_TruncatedOrInvalidIsNull()
    {
        Assert.Null(Implode.Decompress(Sample[..5], 13));
        Assert.Null(Implode.Decompress([], 13));
        Assert.Null(Implode.Decompress([9, 4, 0], 13));
    }

    [Fact]
    public void Compress_IsReadBackAndShrinksGrids()
    {
        var random = new Random(1);
        var noise  = new byte[5000];
        random.NextBytes(noise);
        var grid = Enumerable.Range(0, 60000).Select(i => (byte)(i / 700 % 5 == 0 ? i % 7 : 0)).ToArray();
        foreach (var data in new[] { [], [7], [1, 2], "AIAIAIAIAIAIA"u8.ToArray(), noise, grid, new byte[100000] })
            Assert.Equal(data, Implode.Decompress(Implode.Compress(data), data.Length));
        Assert.True(Implode.Compress(grid).Length < 3000);
    }
}
