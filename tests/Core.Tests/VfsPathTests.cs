using Pharaoh.Core.Vfs;
using Xunit;

public class VfsPathTests
{
    [Theory]
    [InlineData("vfs://AbuSimbelDummy.sg3/dummy/201.png", "AbuSimbelDummy", "dummy", 201)]
    [InlineData("vfs://AbuSimbelDummy/dummy/201.png", "AbuSimbelDummy", "dummy", 201)]
    [InlineData("vfs://Pharaoh_Unloaded.SG3/FE_Map Editor/504", "Pharaoh_Unloaded", "FE_Map Editor", 504)]
    [InlineData("vfs://SprMain.sg3/1234.png", "SprMain", null, 1234)]
    public void Parse_Valid(string text, string archive, string? folder, int index) =>
        Assert.Equal(new VfsPath(archive, folder, index), VfsPath.Parse(text));

    [Theory]
    [InlineData("")]
    [InlineData("res://Data/x.sg3")]
    [InlineData("vfs://")]
    [InlineData("vfs://SprMain.sg3")]
    [InlineData("vfs://SprMain.sg3/abc.png")]
    [InlineData("vfs://SprMain.sg3/-1.png")]
    [InlineData("vfs://a/b/c/1.png")]
    [InlineData("vfs://../1.png")]
    [InlineData("vfs:///1.png")]
    [InlineData("vfs://a//1.png")]
    public void Parse_Invalid(string text) => Assert.Null(VfsPath.Parse(text));

    [Theory]
    [InlineData("vfs://AbuSimbelDummy.sg3/dummy/201.png")]
    [InlineData("vfs://SprMain.sg3/1234.png")]
    public void ToString_RoundTrips(string text) => Assert.Equal(text, VfsPath.Parse(text)!.ToString());
}
