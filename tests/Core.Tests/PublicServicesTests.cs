using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class PublicServicesTests
{
    // Levels that ask for: nothing; entertainment; a school; a dentist; a magistrate; a physician.
    private static readonly BuildingModels Models = BuildingModels.Parse(string.Concat(
        new[] { "0,0,0,0,0,0,0,0", "10,0,0,0,0,0,0,0", "0,0,0,1,0,0,0,0", "0,0,0,0,0,1,0,0", "0,0,0,0,0,0,1,0", "0,0,0,0,0,0,0,1" }
            .Select((needs, level) => $"House {level + 1} - Test,{{,-99,99,{needs},0,0,0,0,0,30,25,5,5,1,50,40,2.5,,}}\n"))
        + "71,Granary,{,250,-8,1,2,4,12,0,0,0,0,}\n");

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private int _next = 1;

    public PublicServicesTests()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), 60);
        BitConverter.TryWriteBytes(file[37], -100);
        _city = SavedCity.From(file)!;
        _city.Population = 1000;
        _life = new CityLife(_city, Models, seed: 1);
    }

    private Building Add(int type, int workers = 5)
    {
        var building = _city.BuildingStore.New()!.Value;
        building.Create(type, _next += 2, 5, 1, _city.Map);
        building.Workers = workers;
        return building;
    }

    private Building AddHouse(int level)
    {
        var house = Add(Building.FirstHouse, workers: 0);
        HouseGrowth.SetLevel(house, level);
        house.Population = 100;
        return house;
    }

    [Fact]
    public void NobodyAsksForAnythingInANewCity()
    {
        AddHouse(0);
        Assert.Equal((15, 24, 7), (_life.Records.PublicHealth.Advice, _life.Records.Learning.Advice, _life.Records.Diversions.Advice));
    }

    [Theory]
    [InlineData(1, 15, 24, 10)]
    [InlineData(2, 15, 21, 7)]
    [InlineData(3, 9, 24, 7)]
    [InlineData(4, 13, 24, 7)]
    [InlineData(5, 11, 24, 7)]
    public void WhatMostHousesLackIsTheAdvice(int level, int health, int learning, int diversions)
    {
        AddHouse(level);
        Assert.Equal((health, learning, diversions), (_life.Records.PublicHealth.Advice, _life.Records.Learning.Advice, _life.Records.Diversions.Advice));
    }

    [Fact]
    public void AHouseWithADentistMakesTheNeedOfOthersALackOfMore()
    {
        AddHouse(3);
        var served = AddHouse(3);
        served.Dentist = 50;
        Assert.Equal(10, _life.Records.PublicHealth.Advice);
    }

    [Fact]
    public void TheEmptyStagesAreBlamedForTooLittleEntertainment()
    {
        var house = AddHouse(1);
        house.Entertainment = 5;
        Assert.Equal(9, _life.Records.Diversions.Advice);
        var booth = Add(BuildingCatalog.Booth);
        Assert.Equal(11, _life.Records.Diversions.Advice);
        booth.DaysOfJugglers = 5;
        Add(BuildingCatalog.SenetHouse);
        Assert.Equal(14, _life.Records.Diversions.Advice);
    }

    [Fact]
    public void ServicesAreMeasuredByThoseWithWorkers()
    {
        Add(BuildingCatalog.Booth).DaysOfJugglers = 3;
        Add(BuildingCatalog.Booth);
        Add(BuildingCatalog.Booth, workers: 0);
        Assert.Equal(new ServiceStanding(2, 1, 800, 80), _life.Records.Diversions.Services[0]);
        Add(BuildingCatalog.Library);
        Assert.Equal(new ServiceStanding(1, 0, 800, 80), _life.Records.Learning.Services[1]);
        AddHouse(0).Physician = 50;
        Add(BuildingCatalog.Physician);
        Assert.Equal(new ServiceStanding(1, 0, 100, 10), _life.Records.PublicHealth.Services[0]);
    }

    [Fact]
    public void FoodCountsInHousesAndInGranariesWithEnoughWorkers()
    {
        AddHouse(0).AddFood(2, 10);
        Add(BuildingCatalog.Granary, workers: 5).AddToGranary(3, 400);
        Assert.Equal(1, _life.Records.PublicHealth.Foods);
        Add(BuildingCatalog.Granary, workers: 6).AddToGranary(4, 400);
        Assert.Equal(2, _life.Records.PublicHealth.Foods);
    }
}
