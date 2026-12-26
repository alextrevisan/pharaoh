using Xunit;
using Pharaoh.Core.GameData;

namespace Core.Tests;

public sealed class OldUserFolderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory().FullName;
    private string Old => Path.Combine(_root, "godot", "pharaoh");
    private string Current => Path.Combine(_root, "pharaoh");

    public OldUserFolderTests()
    {
        Write(Old, "Save/Kiya/city.sav", "city");
        Write(Old, "Save/Kiya.dat", "progress");
        Write(Old, "settings.json", "settings");
        Write(Old, "videos/intro.ogv", "video");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void SavesAndSettingsAreCopiedAndTheOldOnesStay()
    {
        Assert.True(OldUserFolder.Bring(Old, Current));
        foreach (string folder in new[] { Old, Current })
        {
            Assert.Equal("city", Read(folder, "Save/Kiya/city.sav"));
            Assert.Equal("progress", Read(folder, "Save/Kiya.dat"));
            Assert.Equal("settings", Read(folder, "settings.json"));
        }
        Assert.Equal(["Save", "settings.json"], Directory.GetFileSystemEntries(Current).Select(Path.GetFileName).Order(StringComparer.Ordinal)); // the videos are made again
    }

    [Fact]
    public void NothingIsWrittenOverWhatTheNewFolderHas()
    {
        Write(Current, "settings.json", "newer");
        Assert.False(OldUserFolder.Bring(Old, Current));
        Assert.Equal("newer", Read(Current, "settings.json"));
        Assert.False(Directory.Exists(Path.Combine(Current, "Save")));
    }

    [Fact]
    public void AnInterruptedCopyStartsAgain()
    {
        Write(Current, "arriving/Save/Kiya/city.sav", "ci");
        Assert.True(OldUserFolder.Bring(Old, Current));
        Assert.Equal("city", Read(Current, "Save/Kiya/city.sav"));
    }

    [Fact]
    public void ThereIsNothingToBringTheFirstTime() => Assert.False(OldUserFolder.Bring(Path.Combine(_root, "none"), Current));

    private static string Read(string folder, string file) => File.ReadAllText(Path.Combine(folder, file));

    private static void Write(string folder, string file, string text)
    {
        string path = Path.Combine(folder, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
