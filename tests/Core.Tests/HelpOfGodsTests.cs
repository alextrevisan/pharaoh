using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;
using static CityLifeTests;

/// <summary>The gods may help to build pyramids and mastabas, and some messages only show at the top of the city.</summary>
public class HelpOfGodsTests
{
    private readonly List<EventNews> _news = [];

    private (SavedCity City, CityLife Life) Site(int number, int west, int north)
    {
        var plan = MonumentPlan.Numbered(number)!;
        var (city, life, construction) = Village();
        BitConverter.TryWriteBytes(city.File[75].AsSpan(1288), (short)number);
        city.Map.Monument = plan.Archive.ToLowerInvariant();
        Assert.Equal(BuildResult.Done, Place(construction, plan.Type, west + plan.Handle.X, north + plan.Handle.Y));
        life.Told += _news.Add;
        life.GodsMayBuild = true;
        return (city, life);
    }

    private static Building Door(SavedCity city) => city.Buildings().First(b => b.Type == BuildingCatalog.Monument);

    /// <summary>Blesses until the god chooses to help, which happens half of the times.</summary>
    private void Help(SavedCity city, CityLife life, Deed deed)
    {
        for (int i = 0; i < 50 && city.Gods.StepsOfHelp == 0; i++) life.Gods.Act(Gods.Ptah, deed);
        Assert.True(city.Gods.StepsOfHelp > 0);
    }

    private static void WaitForHelp(SavedCity city, CityLife life)
    {
        while (city.Gods.StepsOfHelp > 0) life.Advance();
    }

    [Theory]
    [InlineData(18, 22, 14)] // a mastaba
    [InlineData(3, 22, 14)]  // a pyramid, with ramps
    public void AGodThatIsFondOfTheCityBuildsUntilTheEnd(int number, int west, int north)
    {
        var (city, life) = Site(number, west, north);
        int parts = city.Buildings().Count(b => b.Type == BuildingCatalog.Monument);
        Help(city, life, Deed.GreatBlessing);
        Assert.Equal(("pyramid_speedup_title", "pyramid_speedup_announcement", "pyramid_speedup_Ptah"), (_news[^1].Title, _news[^1].Text, _news[^1].Reason));

        for (int blessings = 0; blessings < 60 && !_news.Any(each => each.Text.EndsWith("congratulations")); blessings++)
        {
            WaitForHelp(city, life);
            int before = Door(city).BlocksLeft;
            bool isLeveled = Door(city).Stage <= 1;
            life.Gods.Act(Gods.Ptah, Deed.GreatBlessing);
            if (city.Gods.StepsOfHelp == 0) StartAnyway(city, life);
            if (isLeveled) Assert.InRange(city.Gods.StepsOfHelp, 1, parts * 2);
            WaitForHelp(city, life);
            Assert.True(Door(city).BlocksLeft <= before);
        }
        Assert.Contains(_news, each => each.Text.EndsWith("congratulations"));
        Assert.Equal(0, Door(city).BlocksLeft);
    }

    // From three quarters on the gods leave the rest to the people, so the end is started by hand.
    private static void StartAnyway(SavedCity city, CityLife life) => city.Gods.StepsOfHelp = 5;

    [Fact]
    public void TheyOnlyHelpWhoWantsIt()
    {
        var (city, life) = Site(18, 22, 14);
        life.GodsMayBuild = false;
        for (int i = 0; i < 20; i++) life.Gods.Act(Gods.Seth, Deed.GreatBlessing);
        Assert.Equal(0, city.Gods.StepsOfHelp);
        Assert.Empty(_news);

        life.GodsMayBuild = true;
        Help(city, life, Deed.SmallBlessing);
        Assert.Equal(("pyramid_minor_speedup_announcement", "pyramid_speedup_Ptah"), (_news[^1].Text, _news[^1].Reason));
    }

    [Fact]
    public void ThePeopleStandAsideMeanwhile()
    {
        var (city, life) = Site(18, 22, 14);
        var peasant = city.FigureStore.New()!.Value;
        (peasant.Type, peasant.Home, peasant.Action) = (Farming.Peasant, Door(city).Id, Monuments.ToSite);
        Help(city, life, Deed.GreatBlessing);
        Assert.DoesNotContain(city.Figures(), f => f.Type == Farming.Peasant);
    }

    [Fact]
    public void ASnapshotDoesNotFollowTheCity()
    {
        var (city, life) = Site(18, 22, 14);
        var file = city.Snapshot();
        var (before, day) = (city.Gods.StepsOfHelp, SavedCity.From(file)!.CurrentDay);
        for (int i = 0; i < 3 * CityClock.StepsPerDay; i++) life.Advance();
        city.Gods.StepsOfHelp = 7;
        var kept = SavedCity.From(file)!;
        Assert.Equal((before, day, city.File.Mission), (kept.Gods.StepsOfHelp, kept.CurrentDay, kept.File.Mission));
        Assert.NotEqual(day, city.CurrentDay);
        Assert.Equal(Door(city).Id, Door(kept).Id);
    }

    [Theory]
    [InlineData(349, PopupKind.Flood, 217)]
    [InlineData(101, PopupKind.Population, 230)]
    [InlineData(314, PopupKind.Compliance, 233)]
    [InlineData(139, PopupKind.Festivals, 232)]
    [InlineData(331, PopupKind.SmallBlessings, 231)]
    [InlineData(277, PopupKind.Prices, 223)]
    [InlineData(274, PopupKind.Trade, 227)]
    [InlineData(268, PopupKind.Wages, 225)]
    [InlineData(326, PopupKind.Disease, 244)]
    [InlineData(328, PopupKind.Malaria, 245)]
    [InlineData(136, PopupKind.Employees, 269)]
    public void SomeMessagesHaveABanner(int message, PopupKind kind, int line) => Assert.Equal(new Banner(kind, line), Banner.For(message));

    [Fact]
    public void TheOthersAlwaysOpen()
    {
        Assert.All(new[] { 0, 99, 110, 111, 295, 309, 320, 327, 341 }, message => Assert.Null(Banner.For(message)));
        EventNews News(string title) => new(title, string.Empty, string.Empty, default, default, 0, GiftAnswer.None);
        Assert.Equal(new Banner(PopupKind.Kingdom, 229), Banner.For(News("rating_change_title_I")));
        Assert.Null(Banner.For(News("rating_change_title_D")));
        Assert.Equal(new Banner(PopupKind.Prices, 224), Banner.For(News("price_change_title_D")));
    }
}
