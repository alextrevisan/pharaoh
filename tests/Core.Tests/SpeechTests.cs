using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

/// <summary>What people say when the player asks them.</summary>
public class SpeechTests
{
    private readonly SavedCity _city;
    private readonly CityScene _scene;

    public SpeechTests()
    {
        (_city, _, _) = CityLifeTests.Village();
        _scene = new CityScene(_city, CityLifeTests.CityModels, new Random(1));
        (_city.Ratings.Health, _city.Ratings.Kingdom) = (50, 50);
        for (int god = 0; god < BuildingCatalog.Gods; god++) _city.Gods.SetDivine(Divine.Mood, god, 50);
    }

    private Figure Someone(int type, int action = 1)
    {
        var figure = _city.FigureStore.New()!.Value;
        (figure.Type, figure.Action) = (type, (FigureAction)action);
        _city.FigureStore.Move(figure, (30, 10));
        return figure;
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(7, 0)]
    [InlineData(8, 8)] // does not worry about hunger, and the city is not that bad
    [InlineData(9, 2)]
    public void WhatIsWorseComesMoreOften(int roll, int topic) =>
        Assert.Equal(topic, Speech.Choose([8, 1, 6, 0, 1, 1, 1, 1], _ => roll));

    [Fact]
    public void WithoutWorriesTheCityIsGood() => Assert.Equal(9, Speech.Choose([1, 1, 1, 0, 1, 1, 1, 1], _ => 0));

    [Fact]
    public void EachWorryComesFromTheCity()
    {
        _city.Ratings.Health = 25;
        _city.Gods.SetDivine(Divine.Mood, 3, 10);
        _city.Ratings.Kingdom = 10;
        var worries = Speech.Worries(_scene);
        Assert.Equal((6, 6, 6), (worries[0], worries[4], worries[5]));
        _city.Ratings.Health = 50;
        Assert.Equal(1, Speech.Worries(_scene)[0]);
    }

    [Fact]
    public void EachWorryIsToldOnceAndItsOverseerKnowsMore()
    {
        _city.Ratings.Health = 10;
        _city.Gods.SetDivine(Divine.Mood, 3, 10);
        var sayings = Speech.Of(_scene, Someone(15), _ => 0);
        Assert.Equal(new Saying(new GameTextLine(226, 0), Overseer.Health), sayings[0]);
        Assert.Contains(new Saying(new GameTextLine(226, 4), Overseer.Temples), sayings);
        Assert.Equal(sayings.Count, sayings.Distinct().Count());
    }

    [Fact]
    public void ThoseWhoWorkTellAboutIt()
    {
        Assert.Equal([new Saying(new GameTextLine(214, 1), Overseer.Commerce)], Speech.Of(_scene, Someone(Gathering.TreeCutter, 11), _ => 0));
        Assert.Equal([new Saying(new GameTextLine(217, 0), Overseer.Monuments)], Speech.Of(_scene, Someone(Monuments.Bricklayer, 10), _ => 0));
        Assert.Empty(Speech.Of(_scene, Someone(69), _ => 0));
    }

    [Fact]
    public void ImmigrantsSaySomethingElseEachTime()
    {
        var immigrant = Someone(Figure.Immigrant);
        Assert.Equal([1, 2, 0, 1], Enumerable.Range(0, 4).Select(_ => Speech.Of(_scene, immigrant, _ => 0)[0].Text.Line));
    }
}
