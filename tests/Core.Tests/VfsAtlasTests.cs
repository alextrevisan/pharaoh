using Pharaoh.Core.Vfs;
using Xunit;

public class VfsAtlasTests
{
    [Fact]
    public void Parse_ReadsRowsGapsAndRanges()
    {
        var atlas = VfsAtlas.Parse("vfs://Pharaoh_General.sg3/714,0,716;501-503.png");
        Assert.NotNull(atlas);
        Assert.Equal("Pharaoh_General", atlas.Archive);
        Assert.Equal([[714, 0, 716], [501, 502, 503]], atlas.Rows);
    }

    [Fact]
    public void Parse_ReadsWhatIsBehind()
    {
        var atlas = VfsAtlas.Parse("vfs://Pharaoh_General.sg3/526+714-716;721,0,717.png");
        Assert.NotNull(atlas);
        Assert.Equal(526, atlas.Ground);
        Assert.Equal([[714, 715, 716], [721, 0, 717]], atlas.Rows);
    }

    [Theory]
    [InlineData("vfs://A.sg3/+1,2.png")]
    [InlineData("vfs://A.sg3/1+2+3,4.png")]
    [InlineData("vfs://A.sg3/5.png")]
    [InlineData("vfs://A.sg3/grupo-1/5.png")]
    [InlineData("vfs://A.sg3/1,2;3.png")]
    [InlineData("vfs://A.sg3/1,,2.png")]
    [InlineData("vfs://A.sg3/5-1.png")]
    [InlineData("vfs://A.sg3/1-2-3.png")]
    [InlineData("vfs://A.sg3/0-2000000000.png")]
    [InlineData("vfs://../x.sg3/1,2.png")]
    [InlineData("res://A.sg3/1,2.png")]
    public void Parse_RejectsOthers(string path) => Assert.Null(VfsAtlas.Parse(path));
}
