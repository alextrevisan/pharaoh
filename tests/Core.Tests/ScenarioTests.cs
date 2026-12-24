using System.Text;
using Pharaoh.Core.GameData;
using Xunit;

public class ScenarioTests
{
    private static byte[] Bytes(params (int At, int Value)[] ints)
    {
        var data = new byte[Scenario.Size];
        foreach (var (at, value) in ints) BitConverter.TryWriteBytes(data.AsSpan(at), value);
        return data;
    }

    private record Event(int Type, int Trigger = 0, int Next = -1, int Refused = -1);

    private static byte[] Events(params Event[] events)
    {
        var data = new byte[ScenarioEvents.Size];
        BitConverter.TryWriteBytes(data, events.Length);
        for (int i = 0; i < events.Length; i++)
        {
            var record = data.AsSpan(4 + i * 124, 124);
            BitConverter.TryWriteBytes(record, (short)i);
            record[2] = (byte)events[i].Type;
            BitConverter.TryWriteBytes(record[36..], (short)events[i].Next);
            BitConverter.TryWriteBytes(record[38..], (short)events[i].Refused);
            BitConverter.TryWriteBytes(record[40..], events[i].Trigger);
            BitConverter.TryWriteBytes(record[82..], (short)-1);
            BitConverter.TryWriteBytes(record[84..], (short)-1);
        }
        return data;
    }

    private static Event[] Repeat(int count, Event e) => Enumerable.Repeat(e, count).ToArray();

    [Fact]
    public void Parse_ReadsFields()
    {
        var data = Bytes((32, 7500), (44, 226), (844, 65), (848, 75), (852, 30), (856, 40), (860, 5), (864, 19),
            (880, 1), (884, 20), (888, 1), (892, 7), (896, 1), (900, 20000));
        BitConverter.TryWriteBytes(data, (short)-400);
        Encoding.Latin1.GetBytes("An Affair\0lixo").CopyTo(data, 60);
        data[646] = 15;
        data[868] = data[869] = data[870] = data[871] = 1;
        data[984] = 1;
        data[985] = 200;
        data[1290] = 3;

        var s = Scenario.Parse(data, Events())!;

        Assert.Equal((-400, "An Affair", 226, 1, 15, false), (s.StartYear, s.Subtitle, s.MapSize, s.Climate, s.Picture, s.OpenPlay));
        Assert.Equal((65, 75, 30, 40), (s.Culture, s.Prosperity, s.Monument, s.Kingdom));
        Assert.Equal((5, 19, 20000, 20, 7), (s.HousingCount, s.HousingLevel, s.Population, s.TimeLimitYears, s.SurvivalYears));
        Assert.Equal([3], s.Monuments);
        Assert.Equal(7500, s.Funds);
    }

    [Fact]
    public void Parse_DisabledGoalsAreNull()
    {
        var s = Scenario.Parse(Bytes((844, 10), (848, 10), (852, 10), (856, 10), (884, 5), (892, 5), (900, 100)), Events())!;
        Assert.Null(s.Culture ?? s.Prosperity ?? s.Monument ?? s.Kingdom ?? s.Population ?? s.TimeLimitYears ?? s.SurvivalYears);
        Assert.Empty(s.Monuments);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(4, 2)]
    [InlineData(5, 3)]
    [InlineData(10, 3)]
    [InlineData(11, 4)]
    public void MilitaryActivity_FollowsInvasionCount(int invasions, int expected) =>
        Assert.Equal(expected, Scenario.Parse(Bytes(), Events(Repeat(invasions, new Event(2))))!.MilitaryActivity);

    [Fact]
    public void Invasions_FromKingdomFavourAndTheirChain_DoNotCount()
    {
        const int onlyByEvent = 1, favour = 16;
        var events = Events(
            new Event(2, favour, Next: 1),
            new Event(2, onlyByEvent, Next: 2),
            new Event(1, onlyByEvent, Refused: 3),
            new Event(2, onlyByEvent),
            new Event(2),
            new Event(2, onlyByEvent));
        Assert.Equal(2, ScenarioEvents.CountInvasions(events));
    }

    [Fact]
    public void Invasions_InACycle_Terminate()
    {
        var events = Events(new Event(2, 17, Next: 1), new Event(2, 1, Next: 0), new Event(2, 17, Next: 2));
        Assert.Equal(0, ScenarioEvents.CountInvasions(events));
    }

    // Without requests the sum already starts at 20.
    [Theory]
    [InlineData(80, 0)]
    [InlineData(81, 1)]
    [InlineData(880, 4)]
    [InlineData(881, 5)]
    [InlineData(2480, 8)]
    [InlineData(2481, 9)]
    public void Difficulty_CountsThresholdsPassed(int kingdom, int expected) =>
        Assert.Equal(expected, Scenario.Parse(Bytes((856, kingdom)), Events())!.Difficulty);

    [Fact]
    public void Difficulty_SumsEveryFactor()
    {
        // 50 + 2*(10+20+10*3) + population 50 + 1 invasion 40 + 6 requests 40 + gods 50 = 350
        var data = Bytes((844, 10), (848, 20), (852, 3), (856, 50), (896, 1), (900, 2001));
        data[10] = 2; data[12] = 1;
        // The request at index 0 does not count.
        var events = Events([new Event(1), new Event(2), .. Repeat(6, new Event(1))]);
        Assert.Equal(2, Scenario.Parse(data, events)!.Difficulty);
        BitConverter.TryWriteBytes(data.AsSpan(856), 101);
        Assert.Equal(3, Scenario.Parse(data, events)!.Difficulty);
    }

    [Fact]
    public void Parse_WrongSize_IsNull()
    {
        Assert.Null(Scenario.Parse(new byte[10], Events()));
        Assert.Null(Scenario.Parse(Bytes(), []));
    }
}

public class ScenarioFileTests : IDisposable
{
    private readonly string _path = Path.GetTempFileName();

    public void Dispose() => File.Delete(_path);

    private static void Entry(byte[] table, int index, bool compressed, int size, int count = 1)
    {
        BitConverter.TryWriteBytes(table.AsSpan(index * 20), compressed ? 1 : 0);
        BitConverter.TryWriteBytes(table.AsSpan(index * 20 + 8), size);
        BitConverter.TryWriteBytes(table.AsSpan(index * 20 + 12), count);
    }

    private static byte[] ScenarioBytes(short year)
    {
        var data = new byte[Scenario.Size];
        BitConverter.TryWriteBytes(data, year);
        return data;
    }

    private static byte[] Map()
    {
        var table = new byte[6000];
        Entry(table, 0, false, 12);
        Entry(table, 1, false, 20, 300);
        Entry(table, 5, true, 999); // compressed: takes what the prefix says, not the final size
        Entry(table, 14, false, Scenario.Size);
        Entry(table, 15, false, 3);
        Entry(table, 16, false, ScenarioEvents.Size);
        return [.. "MAPS"u8, .. new byte[8], .. table, 7, 0, 0, 0, .. new byte[7],
            .. ScenarioBytes(-1234), .. new byte[3], .. new byte[ScenarioEvents.Size]];
    }

    [Fact]
    public void LoadMap_FindsScenarioAfterCompressedChunk()
    {
        File.WriteAllBytes(_path, Map());
        Assert.Equal(-1234, ScenarioFile.LoadMap(_path)!.StartYear);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(500)]
    [InlineData(6020)]
    [InlineData(8000)]
    public void LoadMap_Truncated_IsNull(int length)
    {
        File.WriteAllBytes(_path, Map()[..length]);
        Assert.Null(ScenarioFile.LoadMap(_path));
    }

    [Fact]
    public void LoadMap_NotAMap_IsNull()
    {
        File.WriteAllBytes(_path, Enumerable.Repeat((byte)0xFF, 40000).ToArray());
        Assert.Null(ScenarioFile.LoadMap(_path));
        Assert.Null(ScenarioFile.LoadMap(_path + ".nada"));
        Assert.Null(ScenarioFile.LoadMapTerrain(_path));
        Assert.Null(ScenarioFile.LoadMapTerrain(_path + ".nada"));
        Assert.Null(ScenarioFile.LoadMissionTerrain(_path, 0));
        Assert.Null(ScenarioFile.LoadMissionTerrain(_path, 99));
    }

    [Fact]
    public void LoadCampaign_IndexesByMission_AndSkipsEmptyOnes()
    {
        byte[] Mission(short year)
        {
            var table = new byte[6000];
            Entry(table, 3, false, 5000); // before the first chunk: takes no space
            Entry(table, 7, true, 10);
            Entry(table, 75, false, Scenario.Size);
            Entry(table, 136, false, ScenarioEvents.Size);
            return [.. new byte[12], .. table, 2, 0, 0, 0, 9, 9, .. ScenarioBytes(year), .. new byte[ScenarioEvents.Size]];
        }

        byte[] first = Mission(-3500), third = Mission(-35);
        var offsets = new byte[240];
        BitConverter.TryWriteBytes(offsets, 240);
        BitConverter.TryWriteBytes(offsets.AsSpan(8), 240 + first.Length);
        File.WriteAllBytes(_path, [.. offsets, .. first, .. third]);

        var missions = ScenarioFile.LoadCampaign(_path);
        Assert.Equal([-3500, null, -35], missions.Take(3).Select(m => m?.StartYear));
        Assert.All(missions.Skip(3), Assert.Null);
    }

    [Fact]
    public void LoadCampaign_Missing_IsEmpty() => Assert.Empty(ScenarioFile.LoadCampaign(_path + ".nada"));
}
