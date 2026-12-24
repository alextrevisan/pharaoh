using Pharaoh.Core.Formats.Util;
using Xunit;

public class GameFilesTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory().FullName;

    public GameFilesTests()
    {
        foreach (var f in new[] { "C3Title.555", "B.sg3", "a.SG3", "._a.sg3" })
            File.WriteAllText(Path.Combine(_dir, f), "");
    }

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void FindIgnoreCase_FindsRealName() =>
        Assert.Equal("C3Title.555", Path.GetFileName(GameFiles.FindIgnoreCase(_dir, "C3title.555")));

    [Fact]
    public void FindIgnoreCase_Missing_IsNull()
    {
        Assert.Null(GameFiles.FindIgnoreCase(_dir, "nada.555"));
        Assert.Null(GameFiles.FindIgnoreCase(Path.Combine(_dir, "missing"), "a.sg3"));
    }

    [Fact]
    public void List_ComparesNamesWithoutExtension()
    {
        foreach (string name in new[] { "Sandbox Bent.map", "Sandbox.map" }) File.WriteAllText(Path.Combine(_dir, name), "");
        Assert.Equal(["Sandbox.map", "Sandbox Bent.map"], GameFiles.List(_dir, ".map").Select(Path.GetFileName));
    }

    [Fact]
    public void List_SortsAndSkipsMacMetadata()
    {
        Assert.Equal(["a.SG3", "B.sg3"], GameFiles.List(_dir, ".sg3").Select(Path.GetFileName));
        Assert.Empty(GameFiles.List(Path.Combine(_dir, "missing"), ".sg3"));
    }
}
