using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

/// <summary>Which workshop gets each load.</summary>
public class IndustryTests
{
    private const int Reeds = 22, StepsToLeave = 30;
    private readonly SavedCity _city;
    private readonly Industry _industry;
    private readonly CityScene _scene;
    private readonly Walking _walking;
    private readonly Storage _storage;
    private readonly Building _gatherer, _near, _far;

    public IndustryTests()
    {
        (_city, var life, var construction) = CityLifeTests.MarshVillage();
        _scene    = new CityScene(_city, CityLifeTests.CityModels, new Random(1));
        (_walking, _storage) = (new Walking(_scene), new Storage(_scene));
        _industry = new Industry(_scene, _walking, _storage);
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

    /// <summary>Who finds no place tries again some time after, but the first time nobody waits.</summary>
    [Fact]
    public void TheManLeavesAtOnce()
    {
        Assert.True(_industry.SendLoad(_gatherer, Carts.Load));
        var man = _city.Figure(_gatherer.Walker);
        _industry.Move(man);
        Assert.Equal((_near.Id, false), (man.Target, man.Action == FigureAction.Waiting));
    }

    /// <summary>The man of a lodge leaves without waiting for a place, and what does not fit in one goes to another.</summary>
    [Fact]
    public void TheMeatOfALodgeGoesWhereverThereIsRoom()
    {
        const int meat = BuildingCatalog.GameMeat;
        _gatherer.Type  = BuildingCatalog.HuntingLodge;
        _gatherer.Goods = 300;
        var food = new Food(_scene, _walking, _storage, _industry);
        _gatherer.Workers = 0;
        food.Send(_gatherer);
        Assert.Equal((300, 0), (_gatherer.Goods, _gatherer.Walker));
        _gatherer.Workers = 1;
        food.Send(_gatherer);
        food.Send(_gatherer); // one man at a time
        Assert.Equal(200, _gatherer.Goods);
        var man = _city.Figure(_gatherer.Walker);
        for (int i = 0; i < 2 * StepsToLeave; i++) _industry.Move(man);
        Assert.Equal((FigureAction.Waiting, 100, _gatherer.Road), (man.Action, man.Amount, man.At));

        // Two stand-ins for stores: a granary with little room and an empty one farther.
        var (near, far) = (_near, _far);
        foreach (var each in new[] { near, far })
        {
            var granary = each;
            granary.Type    = BuildingCatalog.Granary;
            granary.Workers = CityLifeTests.CityModels[BuildingCatalog.Granary].Employees;
            granary.GranarySpace = Food.GranaryCapacity;
        }
        for (int i = 0; i < StepsToLeave; i++) _industry.Move(man);
        Assert.Equal(near.Id, man.Target);
        near.GranarySpace = 40; // others came first
        for (int i = 0; i < 1000 && man.InUse && man.Amount == 100; i++) _industry.Move(man);
        Assert.Equal((40, 60), (near.GranaryStock(meat), man.Amount));
        for (int i = 0; i < 2000 && man.InUse; i++) _industry.Move(man);
        Assert.Equal(60, far.GranaryStock(meat));
        Assert.Equal((0, false), (_gatherer.Walker, man.InUse));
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
