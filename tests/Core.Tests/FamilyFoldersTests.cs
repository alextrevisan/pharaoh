using Pharaoh.Core.GameData;
using Xunit;

public class FamilyFoldersTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory().FullName;
    private readonly FamilyFolders _families;

    public FamilyFoldersTests()
    {
        foreach (string file in new[] { "own/Kiya/b.sav", "own/Kiya/notes.txt", "own/Kiya.dat", "game/KIYA/B.SAV", "game/KIYA/a.sav", "game/Kiya.dat", "game/Ahmose/c.sav", "game/ahmose.DAT" })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(_dir, file))!);
            File.WriteAllText(Path.Combine(_dir, file), "");
        }
        _families = new(Path.Combine(_dir, "own"), Path.Combine(_dir, "game"));
    }

    public void Dispose() => Directory.Delete(_dir, true);

    private string Relative(string? path) => Path.GetRelativePath(_dir, path!).Replace('\\', '/');

    [Fact]
    public void Families_OfTheOriginal_AreListedWithOurs() => Assert.Equal(["Ahmose", "Kiya"], _families.Names(), StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void Saves_OfTheOriginal_JoinOurs_ThatHideThoseWithTheSameName() =>
        Assert.Equal(["game/KIYA/a.sav", "own/Kiya/b.sav"], _families.Saves("Kiya").Select(Relative));

    [Fact]
    public void Progress_IsOurs_OrElseThatOfTheOriginal()
    {
        Assert.Equal("own/Kiya.dat", Relative(_families.Progress("Kiya")));
        Assert.Equal("game/ahmose.DAT", Relative(_families.Progress("Ahmose")));
        Assert.Null(_families.Progress("Nobody"));
    }

    [Fact]
    public void OnlyOurs_MayBeDeleted()
    {
        Assert.True(_families.Owns("Kiya"));
        Assert.False(_families.Owns("Ahmose"));
        Assert.True(_families.Exists("ahmose"));
        Assert.Equal([false, true], _families.Saves("Kiya").Select(_families.OwnsSave));
    }

    [Fact]
    public void WithoutAGameFolder_ThereAreOnlyOurs()
    {
        var families = new FamilyFolders(Path.Combine(_dir, "own"), null);
        Assert.Equal(["Kiya"], families.Names());
        Assert.False(families.Exists("Ahmose"));
        Assert.Empty(families.Saves("Ahmose"));
    }
}
