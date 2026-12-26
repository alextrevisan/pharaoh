using System.Text;
using Pharaoh.Core.GameData;
using Xunit;

public class GameTextFileTests
{
    [Fact]
    public void ReadSection_SkipsBlanksAndStopsAtNext() =>
        Assert.Equal(["A", "B"], GameTextFile.ReadSection("*10 ---\r\nA\r\n\r\nB\r\n*100 --\r\nC", 10));

    [Fact]
    public void ReadSection_DoesNotConfuseNumberPrefix() =>
        Assert.Equal(["C"], GameTextFile.ReadSection("*10 ---\nA\n*100---\nC", 100));

    [Fact]
    public void ReadSection_Missing_IsEmpty() => Assert.Empty(GameTextFile.ReadSection("*10 ---\nA", 1));

    [Fact]
    public void ReadSections_AreThoseReadOneByOne()
    {
        const string text = "before\n*10 ---\r\nA\r\n\r\nB \r\n*100 --\r\nC\n*10 again\nD\n*7\n";
        var sections = GameTextFile.ReadSections(text);
        Assert.Equal([7, 10, 100], sections.Keys.Order());
        Assert.All(sections, section => Assert.Equal(GameTextFile.ReadSection(text, section.Key), section.Value));
    }
}

public class PlayerDatTests
{
    [Fact]
    public void CreateEmpty_HasOriginalLayout()
    {
        var d = PlayerDat.CreateEmpty();
        Assert.Equal(19100, d.Length);
        Assert.Equal(38, BitConverter.ToInt32(d, 6400));
        Assert.Equal(35, BitConverter.ToInt32(d, 11404));
    }

    [Fact]
    public void IsMissionCompleted_ReadsFlagOfThatMission()
    {
        var d = PlayerDat.CreateEmpty();
        d[5 * 64 + 60] = 1;
        Assert.True(PlayerDat.IsMissionCompleted(d, 5));
        Assert.False(PlayerDat.IsMissionCompleted(d, 4));
        Assert.False(PlayerDat.IsMissionCompleted(d, 100));
        Assert.False(PlayerDat.IsMissionCompleted([], 0));
    }

    [Fact]
    public void IsMissionCompleted_FollowsTheResults_WhereTheBlocksOfTheOriginalAreMoved()
    {
        var d = PlayerDat.CreateEmpty();
        d[9 * 64 + 60] = 1;                 // what the original marks for mission 8
        d[11476 + 8 * 76 + 72] = 1;
        Assert.True(PlayerDat.IsMissionCompleted(d, 8));
        Assert.False(PlayerDat.IsMissionCompleted(d, 9));
    }
}

public class FamilyNameTests
{
    [Theory]
    [InlineData("Masmorra", true)]
    [InlineData("House of Rá", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(".", false)]
    [InlineData("../x", false)]
    [InlineData("a/b", false)]
    [InlineData("a\\b", false)]
    [InlineData("end.", false)]
    [InlineData("a\nb", false)]
    [InlineData("1234567890123456789012345678901", true)]
    [InlineData("12345678901234567890123456789012", false)]
    public void IsValid(string name, bool expected) => Assert.Equal(expected, FamilyName.IsValid(name));
}

public class HighScoresTests
{
    private static byte[] Entry(int score, int mission, string family, int months, int difficulty)
    {
        var e = new byte[76];
        void Int(int at, int v) => BitConverter.GetBytes(v).CopyTo(e, at);
        Int(0, score);
        Int(4, mission);
        Encoding.Latin1.GetBytes(family).CopyTo(e, 8);
        Int(60, months);
        Int(64, difficulty);
        return e;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(75)]
    [InlineData(7600)]
    public void Parse_EmptyTruncatedOrZeroed_IsEmpty(int size) => Assert.Empty(HighScores.Parse(new byte[size]));

    [Fact]
    public void Parse_SortsByScoreDescending() =>
        Assert.Equal(
            [new ScoreEntry(20, 7, "Rá", 24, 2), new ScoreEntry(10, 3, "Kiya", 12, 1)],
            HighScores.Parse([.. Entry(10, 3, "Kiya", 12, 1), .. Entry(20, 7, "Rá", 24, 2), 1, 2, 3]));
}

public class CustomMapTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void LoadAll_ReadsTitleAndDescription()
    {
        void Write(string name, string text) => File.WriteAllText(Path.Combine(_dir, name), text, Encoding.Latin1);
        Write("Toshka.map", "");
        Write("Empire.map", "");
        Write("EMPIRE.txt", "\"The Empire\"\r\nText é\r\n\r\nEnd\r\n");
        Write("._Empire.map", "");

        Assert.Equal(
            [
                new CustomMap(Path.Combine(_dir, "Empire.map"), "Empire", "The Empire", "Text é\n\nEnd"),
                new CustomMap(Path.Combine(_dir, "Toshka.map"), "Toshka", "", ""),
            ],
            CustomMap.LoadAll(_dir));
    }

    [Fact]
    public void LoadAll_MissingFolder_IsEmpty() => Assert.Empty(CustomMap.LoadAll(Path.Combine(_dir, "x")));
}
