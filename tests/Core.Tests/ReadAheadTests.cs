using Pharaoh.Core.GameData;
using Xunit;

public class ReadAheadTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(_root, true);

    [Fact]
    public void ReadsTheTextsThenThePicturesAndThenTheSounds()
    {
        foreach (string file in new[] { "Audio/Music/a.mp3", "AUDIO/Voice/Walker/b.wav", "AUDIO/Wavs/c.wav", "DATA/d.555", "BINKS/e.bik", "texts.txt", "Pharaoh.exe", "Save/f.sav" })
        {
            string path = Path.Combine(_root, file.Replace("Audio", "AUDIO"));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "abc");
        }
        Assert.Equal(["texts.txt", "d.555", "c.wav", "b.wav", "a.mp3"], ReadAhead.Files(_root).Select(Path.GetFileName));
        Assert.Equal(15, ReadAhead.Run(_root, CancellationToken.None));
    }

    [Fact]
    public void StopsWhenAsked() => Assert.Equal(0, ReadAhead.Run(_root, new CancellationToken(true)));
}
