using Pharaoh.Core.GameData;
using Xunit;

public class GameInstallTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(_root, true);

    private void Touch(params string[] files)
    {
        foreach (var f in files)
        {
            var path = Path.Combine(_root, f);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "");
        }
    }

    private void Install() => Touch(
        "DATA/Pharaoh_General.sg3", "DATA/Pharaoh_General.555", "DATA/pharaoh_unloaded.SG3",
        "DATA/Pharaoh_Unloaded.555", "DATA/Pharaoh_Fonts.sg3", "DATA/Pharaoh_Fonts.555");

    [Fact]
    public void FindRoot_AcceptsInstallFolderAndItsDataFolder()
    {
        Install();
        Assert.Equal(_root, GameInstall.FindRoot(_root));
        Assert.Equal(_root, GameInstall.FindRoot(_root + "/"));
        Assert.Equal(_root, GameInstall.FindRoot(Path.Combine(_root, "DATA")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("/does/not/exist")]
    public void FindRoot_RejectsInvalid(string dir) => Assert.Null(GameInstall.FindRoot(dir));

    [Fact]
    public void FindRoot_RejectsIncompleteInstall()
    {
        Install();
        File.Delete(Path.Combine(_root, "DATA/Pharaoh_Fonts.555"));
        Assert.Null(GameInstall.FindRoot(_root));
        Assert.Equal(["Data/Pharaoh_Fonts.555"], GameInstall.MissingFiles(_root));
    }

    [Fact]
    public void Resolve_IgnoresCaseInEverySegment()
    {
        Install();
        Assert.Equal(Path.Combine(_root, "DATA", "pharaoh_unloaded.SG3"),
            GameInstall.Resolve(_root, "Data/Pharaoh_Unloaded.sg3"));
        Assert.Equal(Path.Combine(_root, "DATA"), GameInstall.Resolve(_root, "Data"));
        Assert.Null(GameInstall.Resolve(_root, "Maps"));
        Assert.Null(GameInstall.Resolve(_root, "../x"));
    }
}
