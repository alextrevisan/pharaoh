using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

/// <summary>Which workshop gets each load.</summary>
public class IndustryTests
{
    private const int Reeds = 22, StepsToLeave = 30;
    private readonly SavedCity _city;
    private readonly Industry _industry;
    private readonly Building _gatherer, _near, _far;

    public IndustryTests()
    {
        (_city, var life, var construction) = CityLifeTests.MarshVillage();
        var scene = new CityScene(_city, CityLifeTests.CityModels, new Random(1));
        _industry = new Industry(scene, new Walking(scene), new Storage(scene));
        _gatherer = Have(BuildingCatalog.ReedGatherer, 23);
        _near     = Have(BuildingCatalog.PapyrusMaker, 16);
        _far      = Have(BuildingCatalog.PapyrusMaker, 5);
        for (int i = 0; i < SavedCity.StepsPerDay; i++) life.Advance(); // they find their road

        Building Have(int type, int y)
        {
            Assert.Equal(BuildResult.Done, CityLifeTests.Place(construction, type, 21, y));
            return _city.Buildings().Single(b => b.Type == type && b.Y == y);
        }
    }

    /// <summary>Where a load that leaves the gatherer goes.</summary>
    private int? NextTarget()
    {
        Assert.True(_industry.SendLoad(_gatherer, Carts.Load));
        var man = _city.Figures().Single(f => f.Id == _gatherer.Walker);
        for (int i = 0; i < StepsToLeave; i++) _industry.Move(man);
        return man.Target == 0 ? null : man.Target;
    }

    [Fact]
    public void TheClosestOfThoseWithTheSameGetsIt() => Assert.Equal(_near.Id, NextTarget());

    [Fact]
    public void TheOneWithLessGetsItEvenIfItIsFarther()
    {
        _near.Store(Reeds, 100);
        Assert.Equal(_far.Id, NextTarget());
    }

    /// <summary>An empty workshop may expect as many loads as it has room for, and then the others get theirs.</summary>
    [Fact]
    public void SeveralLoadsMayBeOnTheWay()
    {
        int?[] targets = [NextTarget(), NextTarget(), NextTarget(), NextTarget(), NextTarget()];
        Assert.Equal([_near.Id, _near.Id, _far.Id, _far.Id, null], targets);
    }

    [Fact]
    public void AFullWorkshopGetsNothing()
    {
        _near.Store(Reeds, 200);
        _far.Store(Reeds, 150);
        Assert.Null(NextTarget());
    }

    /// <summary>A clay pit makes a load in 25 days and a potter spends one in 34: three pits feed four potters.</summary>
    [Fact]
    public void WorkshopsTakeTwiceTheWorkOfRawMaterials()
    {
        Assert.Equal(200, Industry.ProgressFor(BuildingCatalog.ClayPit));
        Assert.Equal(400, Industry.ProgressFor(BuildingCatalog.Potter));
    }

    [Theory]
    [InlineData(BuildingCatalog.Potter, 200)]
    [InlineData(BuildingCatalog.ScribalSchool, 300)]
    [InlineData(BuildingCatalog.Library, 500)]
    public void SomeKeepMore(int type, int room) => Assert.Equal(room, BuildingCatalog.RoomForSupplies(type));
}
