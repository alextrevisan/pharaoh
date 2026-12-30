using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

public class EarthquakesTests
{
    private const int Strength = 2;
    private readonly SavedCity _city;
    private readonly CityScene _scene;
    private readonly Earthquakes _quakes;
    private readonly List<(int X, int Y)> _opened = [];

    public EarthquakesTests()
    {
        var file = CityLifeTests.Village().City.File;
        BitConverter.TryWriteBytes(file[75].AsSpan(904), (short)25);
        BitConverter.TryWriteBytes(file[75].AsSpan(906), (short)26);
        _city   = SavedCity.From(file)!;
        _scene  = new CityScene(_city, CityLifeTests.CityModels, new Random(1));
        _quakes = new Earthquakes(_scene, new Fires(_scene, null!));
        _quakes.Opened += _opened.Add;
    }

    private ScenarioEvent Add(int month)
    {
        var quake  = _city.Events.Add(-1)!.Value;
        var record = _city.File[136].AsSpan(4 + quake.Number * 124, 124);
        (record[2], record[3]) = ((byte)EventKind.Earthquake, (byte)month);
        BitConverter.TryWriteBytes(record[12..], (short)Strength);
        BitConverter.TryWriteBytes(record[20..], (short)(_city.CurrentYear - _city.Scenario.StartYear));
        BitConverter.TryWriteBytes(record[40..], (int)EventTrigger.Once);
        return quake;
    }

    private void Steps(int count) { for (int i = 0; i < count; i++) _quakes.Advance(); }

    [Fact]
    public void ItWaitsForItsMonth()
    {
        Add(_city.CurrentMonth + 1);
        Steps(100);
        Assert.Empty(_opened);
    }

    [Fact]
    public void TheCrackGrowsFromTheMarkedPlaceForAWhile()
    {
        var quake = Add(_city.CurrentMonth);
        int news  = 0;
        _quakes.Began += (_, place) => { news++; Assert.Equal((25, 26), place); };
        Steps(1000);
        Assert.Equal(1, news);
        Assert.False(quake.IsActive);
        Assert.Equal((25, 26), _opened[0]);
        Assert.InRange(_opened.Count, 10, Strength * 25 + 1);
        Assert.All(_opened, at => Assert.True(Rifts.Has(_city.Map, at) && !Paths.CanWalk(_city.Map, at.X, at.Y)));
        Assert.All(_opened.Skip(1), at => Assert.NotEmpty(Rifts.Beside(_city.Map, at)));
    }

    [Fact]
    public void BuildingsFallButMonumentsDoNot()
    {
        var house = _city.BuildingStore.New()!.Value;
        house.Create(BuildingCatalog.Well, 25, 26, 1, _city.Map);
        _city.BuildingStore.SetAt(25, 26, house.Id);
        _quakes.IsOfMonument = (x, y) => x > 25;
        Add(_city.CurrentMonth);
        Steps(1000);
        Assert.False(_city.Building(house.Id).InUse);
        Assert.DoesNotContain(_opened, at => at.X > 25);
    }
}
