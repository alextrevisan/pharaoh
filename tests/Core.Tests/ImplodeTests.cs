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
}
