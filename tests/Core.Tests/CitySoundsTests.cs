using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

public class CitySoundsTests
{
    private const string Tunes = """
        ; a comment
        first.mp3 M 2 20 0 299
        AMBIENT
        second.mp3 M 2 20 0 299
        town.mp3 M 2 5 300 100000
        calm.mp3 A 2 20 0 100000
        other.mp3 M 0 20 0 100000
        AMBIENT
        """;

    /// <summary>The files asked for by a city where each one lasts a moment, once per second.</summary>
    private static List<string?> Play(CityMusic music, int population, int seconds) =>
        Enumerable.Range(0, seconds).Select(second => music.Next(second, population)).ToList();

    [Fact]
    public void TheTunesOfTheMissionTakeTurnsWithQuietAndSilence()
    {
        var played = Play(new CityMusic(Tunes, 2, _ => 0), 100, 60);
        Assert.Equal(["first.mp3", "calm.mp3", "second.mp3", "first.mp3"], played.Where(each => each != null).Take(4).Select(Path.GetFileName));
        Assert.Equal("Audio/Music/first.mp3", played[0]);
        Assert.True(played.IndexOf("Audio/Music/second.mp3") > 20); // seconds of silence
    }

    [Fact]
    public void TheTunesGrowWithTheCity()
    {
        var music = new CityMusic(Tunes, 2, _ => 0);
        Assert.Equal("Audio/Music/first.mp3", music.Next(0, 100));
        Assert.Contains("Audio/Music/town.mp3", Play(music, 300, 60));
        Assert.DoesNotContain("Audio/Music/second.mp3", Play(music, 300, 60));
    }

    [Fact]
    public void TunesInAnyOrderStillSuitTheCityAndDoNotComeTwiceInARow()
    {
        var played = Play(new CityMusic(Tunes, 2, new Random(1).Next) { IsShuffled = true }, 100, 600).Where(each => each != null && !each.EndsWith("calm.mp3")).ToArray();
        Assert.Equal(["Audio/Music/first.mp3", "Audio/Music/second.mp3"], played.Distinct().Order());
        Assert.All(played.Zip(played.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
    }

    [Fact]
    public void AMapOutOfTheCampaignHasTheTunesOfTheFirstMission()
        => Assert.Equal("Audio/Music/other.mp3", new CityMusic(Tunes, SaveFile.NoMission).Next(0, 0));

    [Fact]
    public void WithoutTheFileThereIsNoMusic() => Assert.Null(new CityMusic("", 0).Next(0, 0));

    [Fact]
    public void TheBattleHasItsMusicOncePerInvasion()
    {
        var music = new CityMusic(Tunes, 2);
        Assert.Equal([null, "Audio/Music/Battle.mp3", null, null, "Audio/Music/Battle.mp3"], new[] { false, true, true, false, true }.Select(music.Alarm));
    }

    [Theory]
    [InlineData(222, 0, "cartpusher_e01")]
    [InlineData(207, 9, "scribe_g10")]
    [InlineData(207, 10, "scribe_e01")]
    [InlineData(230, 0, "priest_osiris_g01")]
    [InlineData(244, 17, "police_e08")]
    [InlineData(241, 1, "apothecary_e02")]
    [InlineData(309, 9, "zookeeper_e10")]
    public void EachLineHasItsVoice(int section, int line, string file)
        => Assert.Equal($"Audio/Voice/Walker/{file}.wav", CitySounds.VoiceOf(new GameTextLine(section, line)));

    [Fact]
    public void WhatTheOverseersSayIsNotAVoice() => Assert.Null(CitySounds.VoiceOf(new GameTextLine(28, 1)));

    [Theory]
    [InlineData(103, 2, "liondie")]
    [InlineData(82, 1, "crocatk")]
    [InlineData(103, 1, "lion_r")]
    [InlineData(102, 0, "asp_r")]
    [InlineData(11, 1, "arch_atk")]
    [InlineData(13, 2, "chariot_die")]
    [InlineData(4, 2, "die1")]
    [InlineData(77, 2, "ship_die")]
    public void PeopleAndAnimalsAreHeard(int type, int cry, string file)
        => Assert.Equal($"Audio/Wavs/{file}.wav", CitySounds.Of(type, (Cry)cry, _ => 0));

    [Fact]
    public void PeopleDoNotAnswerWithNoises() => Assert.Null(CitySounds.Of(4, Cry.Click, _ => 0));

    [Fact]
    public void PlacesHaveTheirNoiseAndAnotherWhenAsked()
    {
        Assert.Equal(["tem_ra_l"], CitySounds.AmbientOf(66));
        Assert.Equal("tem_ra_r", CitySounds.AskedOf(66));
        Assert.Equal(["well"], CitySounds.AmbientOf(BuildingCatalog.WaterSupply));
        Assert.Equal("cistern_r", CitySounds.AskedOf(BuildingCatalog.WaterSupply));
        Assert.Equal("market_r", CitySounds.AskedOf(BuildingCatalog.Bazaar));
        Assert.Empty(CitySounds.AmbientOf(183));
        Assert.Null(CitySounds.AskedOf(12));
    }

    [Fact]
    public void AVillageSoundsLikeHousesAndItsFieldsDoNot()
    {
        var (city, life, construction) = CityLifeTests.Village();
        Assert.Equal("Audio/Ambient/MEADOW.mp3", life.View.BackgroundAt(30, 30));
        foreach (int y in new[] { 11, 13, 15 }) foreach (int x in new[] { 21, 23, 25 }) CityLifeTests.Place(construction, BuildingCatalog.Bazaar, x, y);
        Assert.Equal("Audio/Ambient/HOUSING1.mp3", life.View.BackgroundAt(24, 14));
        Assert.Equal("Audio/Wavs/market.wav", life.View.SpotSoundAt(21, 11));
        Assert.Equal("Audio/Wavs/market_r.wav", life.View.AskedSoundAt(21, 11));
        Assert.Null(life.View.BackgroundAt(-50, -50));
        Assert.False(life.IsInvaded);
    }
}
