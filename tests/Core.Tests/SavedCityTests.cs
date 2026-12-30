using Pharaoh.Core.GameData;
using Xunit;

public class SavedCityTests
{
    private static SavedCity City(int year = -2, int month = 0, int day = 0, int step = 0)
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), 40); // map size
        foreach (var (chunk, value) in new[] { (34, step), (35, day), (36, month), (37, year) })
            BitConverter.TryWriteBytes(file[chunk], value);
        return SavedCity.From(file)!;
    }

    [Fact]
    public void NewFileHasEveryChunkAndSurvivesWriting()
    {
        var file = SaveFile.Create();
        Assert.Equal((160, 181, 264, 24), (file.Version, file.Count, file.ItemSize(32), file.ItemSize(180)));
        Assert.Equal((264 * 4000, 4, 1592, 26, 75 * 24), (file[32].Length, file[49].Length, file[75].Length, file[166].Length, file[180].Length));
        var written = new MemoryStream();
        file.Write(written);
        Assert.Equal(181, SaveFile.Read(written)!.Count);
    }

    [Fact]
    public void ItemsFromOldVersionsKeepTheirPlace()
    {
        var file = SaveFile.Create();
        file.CopyItems([1, 2, 3, 4], 2, 142); // here the items have 98 bytes
        Assert.Equal([1, 2, 0], file[142][..3]);
        Assert.Equal([3, 4, 0], file[142][98..101]);
    }

    [Fact]
    public void ClockTurnsDaysMonthsAndYears()
    {
        var city = City();
        var seen = Enumerable.Range(0, 51 * 16 * 12).Select(_ => city.Clock.Advance()).ToArray();
        Assert.Equal((1, 11, 12 * 15), (seen.Count(t => t == TimePassed.Year), seen.Count(t => t == TimePassed.Month), seen.Count(t => t == TimePassed.Day)));
        Assert.Equal((-1, 0, 0, 0), (city.CurrentYear, city.CurrentMonth, city.CurrentDay, city.CurrentStep));
    }

    [Fact]
    public void ThereIsNoYearZero()
    {
        var city = City(-1, 11, 15, 50);
        Assert.Equal(TimePassed.Year, city.Clock.Advance());
        Assert.Equal(1, city.CurrentYear);
    }

    [Fact]
    public void SavingKeepsStateAndMap()
    {
        var city = City(-300, 5);
        city.Funds      = 1234;
        city.Population = 77;
        string path = Path.GetTempFileName();
        try
        {
            city.Save(path);
            var again = SavedCity.Load(path)!;
            Assert.Equal((1234, 77, -300, 5), (again.Funds, again.Population, again.CurrentYear, again.CurrentMonth));
        }
        finally { File.Delete(path); }
    }

    /// <summary>Without this the original hangs on loading the city, or does not show its monuments.</summary>
    [Theory]
    [InlineData(159, 255, 255, 1, 0)] // no images of monuments
    [InlineData(160, 2, 0, 2, 0)]     // the later ones say which
    public void AMissionStartsAsTheOriginalConvertsIt(int version, byte images, byte flag, byte newImages, byte newFlag)
    {
        const int refresh = 131, slots = ScenarioFile.MissionSlots;
        var file = City().File;
        file[refresh][0] = 1;
        (file[75][996], file[75][997]) = (images, flag);
        string path = Path.GetTempFileName();
        try
        {
            using (var stream = File.Create(path))
            {
                stream.Write(BitConverter.GetBytes(slots * 4));
                stream.Write(new byte[(slots - 1) * 4]);
                file.Write(stream);
                stream.Position = slots * 4 + 4;
                stream.Write(BitConverter.GetBytes(version));
            }
            var started = CityStart.OfMission(path, 0)!.File;
            Assert.Equal((0, newImages, newFlag), (started[refresh][0], started[75][996], started[75][997]));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void LoadingAndSavingChangesNothing()
    {
        var saved = Scenes.SaveInTheMiddle("village");
        var again = SavedCity.From(saved.Copy())!.Snapshot();
        Assert.NotEmpty(SavedCity.From(saved.Copy())!.Figures());
        Assert.Equal((saved.Version, saved.Count, saved.Mission), (again.Version, again.Count, again.Mission));
        Assert.All(Enumerable.Range(0, saved.Count), chunk => Assert.Equal(saved[chunk], again[chunk]));
    }

    /// <summary>The city and its components show the same people and the same date.</summary>
    [Fact]
    public void ARecordSeesWhatAnotherWrites()
    {
        var city = City();
        city.Population = 10;
        Assert.Equal((10, 10), (city.People.Count, city.People.Most));
        city.People.Count = 7;
        Assert.Equal((7, 10), (city.Population, city.People.Most));

        city.Clock.Start(-20);
        city.Clock.Advance();
        Assert.Equal((-20, 1), (city.CurrentYear, city.CurrentStep));
    }

    /// <summary>None of the components keeps a copy of what is in the save: each writes there, and sees what is written there.</summary>
    [Fact]
    public void TheComponentsReadAndWriteTheSave()
    {
        const int clock = 37, cityData = 28, fertility = 135, help = 106, x = 3, y = 4;
        var city     = City();
        var building = city.BuildingStore.New()!.Value;
        var figure   = city.FigureStore.New()!.Value;
        AssertShared(clock, 0, city.Clock.Start, () => city.Clock.Year);
        AssertShared(cityData, 18940, value => city.People.Count = value, () => city.People.Count);
        AssertShared(cityData, 30176, value => city.Workforce.Wages = value, () => city.Workforce.Wages);
        AssertShared(cityData, 30180, value => city.Workforce.UsualWages = value, () => city.Workforce.UsualWages);
        AssertShared(cityData, 36016, value => city.Ratings.Kingdom = value, () => city.Ratings.Kingdom);
        AssertShared(fertility, city.Map.GridCell(x, y), value => city.Land.SetFertility(x, y, value), () => city.Land.FertilityAt(x, y));
        AssertShared(help, 0, value => city.Gods.StepsOfHelp = value, () => city.Gods.StepsOfHelp);
        AssertShared(32, building.Id * Building.RecordSize + 16, value => building.Type = value, () => city.BuildingStore[building.Id].Type);
        AssertShared(21, figure.Id * Figure.RecordSize + 10, value => figure.Type = value, () => city.FigureStore[figure.Id].Type);

        void AssertShared(int chunk, int at, Action<int> write, Func<int> read)
        {
            write(41);
            Assert.Equal((41, 41), (city.File[chunk][at], read()));
            city.File[chunk][at] = 42;
            Assert.Equal(42, read());
        }
    }

    [Fact]
    public void MissingFilesAreNull()
    {
        Assert.Null(SavedCity.Load("/does/not/exist.sav"));
        Assert.Null(CityStart.OfMission("/does/not/exist.pak", 0));
        Assert.Null(CityStart.OfMap("/does/not/exist.map", "/does/not/exist.pak"));
    }

    [Fact]
    public void TheLevelOfDifficultyGoesWithTheCity()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), 40);
        var city = SavedCity.From(file)!;
        Assert.Equal(2, city.Difficulty);
        city.File[28][37248] = 2;
        city.ChangeDifficulty(1);
        city.ChangeDifficulty(4);
        Assert.Equal((4, 1), (SavedCity.From(city.File)!.Difficulty, city.LeastDifficulty));
    }

    [Fact]
    public void PrioritiesMakeRoomForEachOther()
    {
        var city = City(-300, 5);
        city.Workforce.SetPriority(Sector.Food, 1);
        city.Workforce.SetPriority(Sector.Religion, 1);
        city.Workforce.SetPriority(Sector.Military, 3);
        Assert.Equal((2, 1, 3, 0), Priorities());
        city.Workforce.SetPriority(Sector.Religion, 3);
        Assert.Equal((1, 3, 2, 0), Priorities());
        city.Workforce.SetPriority(Sector.Food, 0);
        Assert.Equal((0, 2, 1, 0), Priorities());

        (int, int, int, int) Priorities() =>
            (city.Workforce.PriorityOf(Sector.Food), city.Workforce.PriorityOf(Sector.Religion), city.Workforce.PriorityOf(Sector.Military), city.Workforce.PriorityOf(Sector.Health));
    }
}
