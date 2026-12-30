using System;
using System.IO;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

/// <summary>Who may use a storage yard or granary. Those who trade are with the tests of trade.</summary>
public class StoreUsersTests
{
    private const int Reeds = 22;

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly Construction _construction;
    private readonly CityScene _scene;
    private readonly Storage _storage;

    public StoreUsersTests()
    {
        (_city, _life, _construction) = CityLifeTests.MarshVillage();
        _scene   = new CityScene(_city, CityLifeTests.CityModels, new Random(1)) { StoresChooseUsers = true };
        _storage = new Storage(_scene);
        _life.StoresChooseUsers = true;
    }

    private Building Have(int type, int y)
    {
        Assert.Equal(BuildResult.Done, CityLifeTests.Place(_construction, type, 21, y));
        var building = _city.Buildings().Single(b => b.Type == type && b.Y == y);
        for (int i = 0; i < SavedCity.StepsPerDay; i++) _life.Advance(); // it finds its road
        building.Workers = CityLifeTests.CityModels[type].Employees;
        return building;
    }

    private Building YardWith(int y, int resource, int amount)
    {
        var yard = Have(BuildingCatalog.StorageYard, y);
        _city.OrdersOf(yard)![resource] = StorageOrder.Accept;
        Assert.Equal(amount, _storage.Add(yard, resource, amount));
        return yard;
    }

    private void Bar(Building store, StoreUsers users) => _city.OrdersOf(store)!.Barred = users;
    private int Sent => _city.Figures().Count(f => f.Type == Industry.YardMan);
    private void Send(Building store) => new Industry(_scene, new Walking(_scene), _storage).Send(store);

    [Theory]
    [InlineData(BuildingCatalog.PapyrusMaker, Reeds, StoreUsers.Workshops)]
    [InlineData(BuildingCatalog.Recruiter, BuildingCatalog.Weapons, StoreUsers.Recruiters)]
    public void AYardOnlySuppliesThoseItServes(int type, int material, StoreUsers user)
    {
        var workshop = Have(type, 17);
        var yard     = YardWith(12, material, 400);
        (workshop.EntryDistance, workshop.Road) = (yard.EntryDistance, (20, 18)); // the test does not know every building
        Bar(yard, user);
        Send(yard);
        Assert.Equal(0, Sent);
        Bar(yard, ~user);
        Send(yard);
        Assert.Equal(1, Sent);
    }

    [Fact]
    public void AnotherStoreGetsNothingFromAClosedOne()
    {
        var yard = YardWith(12, Reeds, 400);
        var other = Have(BuildingCatalog.StorageYard, 17);
        _city.OrdersOf(other)![Reeds] = StorageOrder.Get;
        Bar(yard, StoreUsers.Stores);
        Send(other);
        Assert.Equal(0, Sent);
        Bar(yard, StoreUsers.Workshops);
        Send(other);
        Assert.Equal(1, Sent);
    }

    [Theory]
    [InlineData(StoreUsers.Bazaars, true, 0)]
    [InlineData(StoreUsers.Bazaars, false, 1)] // the player does not want to choose
    [InlineData(StoreUsers.Stores, true, 1)]
    public void BuyersOnlyGoWhereTheyMay(StoreUsers barred, bool isChosen, int buyers)
    {
        var yard   = YardWith(12, Building.Pottery, 800);
        var bazaar = Have(BuildingCatalog.Bazaar, 17);
        Bar(yard, barred);
        _scene.StoresChooseUsers = isChosen;
        bazaar.SetDemand(Building.Pottery, 100);
        var food = new Food(_scene, new Walking(_scene), _storage);
        for (int i = 0; i < 8 && _city.Figures().All(f => f.Type != Food.Buyer); i++)
        {
            food.Send(bazaar);
            for (int step = 0; step < SavedCity.StepsPerDay; step++) _life.Advance();
            bazaar.Workers = CityLifeTests.CityModels[BuildingCatalog.Bazaar].Employees;
            _life.StoresChooseUsers = isChosen;
        }
        Assert.Equal(buyers, Math.Min(1, _city.Figures().Count(f => f.Type == Food.Buyer)));
    }

    [Theory]
    [InlineData(StoreUsers.Tombs)]
    [InlineData(StoreUsers.Festivals)]
    [InlineData(StoreUsers.Requests)]
    [InlineData(StoreUsers.Monuments)]
    public void WhatIsTakenAtOnceComesFromTheOpenYards(StoreUsers user)
    {
        var closed = YardWith(12, Building.Beer, 400);
        var open   = YardWith(17, Building.Beer, 300);
        Bar(closed, user);
        Assert.Equal((300, 700), (_storage.StockFor(user, Building.Beer), _storage.StockOf(Building.Beer)));
        Assert.Equal(300, _storage.TakeFromYards(user, Building.Beer, 500));
        Assert.Equal((400, 0), (_storage.StockOf(closed, Building.Beer), _storage.StockOf(open, Building.Beer)));
    }

    [Fact]
    public void SledsLoadInTheOpenYards()
    {
        var yard  = YardWith(12, BuildingCatalog.Granite, 800);
        var sleds = new Sleds(_scene, new Walking(_scene), _storage);
        Bar(yard, StoreUsers.Monuments);
        Assert.Null(sleds.YardFor((0, 0), BuildingCatalog.Granite));
        Bar(yard, StoreUsers.None);
        Assert.Equal(yard.Id, sleds.YardFor((0, 0), BuildingCatalog.Granite)?.Id);
    }

    [Fact]
    public void ItGoesWithTheOrdersAndTheSavedGame()
    {
        var (yard, other) = (YardWith(12, Reeds, 100), Have(BuildingCatalog.StorageYard, 17));
        Assert.Equal(StoreUsers.None, _city.OrdersOf(other)!.Barred);
        Bar(yard, StoreUsers.Bazaars | StoreUsers.Requests);
        _city.OrdersOf(other)!.Paste(_city.OrdersOf(yard)!.Copy());
        Assert.Equal(StoreUsers.Bazaars | StoreUsers.Requests, _city.OrdersOf(other)!.Barred);

        string path = Path.GetTempFileName();
        try
        {
            _city.Save(path);
            var loaded = SavedCity.Load(path)!;
            Assert.Equal(StoreUsers.Bazaars | StoreUsers.Requests, loaded.OrdersOf(loaded.Building(yard.Id))!.Barred);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void OnlyBazaarsAndOtherStoresUseAGranary()
    {
        Have(BuildingCatalog.Granary, 12);
        Assert.Equal([StoreUsers.Bazaars, StoreUsers.Stores], _life.Commands.InstructionsAt(21, 12)!.Users);
        Have(BuildingCatalog.StorageYard, 17);
        Assert.Equal(10, _life.Commands.InstructionsAt(21, 17)!.Users.Count);
    }
}
