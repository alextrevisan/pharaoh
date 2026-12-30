using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class PopulationTests
{
    private static readonly BuildingModels Models = BuildingModels.Parse(string.Concat(
        Enumerable.Range(1, 20).Select(level => $"House {level} - Test,{{,-99,99,0,0,0,0,0,0,0,0,0,0,0,0,0,30,25,5,5,1,50,40,2.5,,}}\n"))
        + "71,Granary,{,250,-8,1,2,4,12,0,0,0,0,}\n");

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private int _next = 1;

    public PopulationTests()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), 60);
        BitConverter.TryWriteBytes(file[37], -100);
        _city = SavedCity.From(file)!;
        _city.Population = 1000;
        _city.People[PeopleFact.Flow] = 100;
        _life = new CityLife(_city, Models, seed: 1);
    }

    private Building Add(int type, int workers)
    {
        var building = _city.BuildingStore.New()!.Value;
        building.Create(type, _next += 2, 5, 1, _city.Map);
        building.Workers = workers;
        return building;
    }

    private Building AddHouse(int level, int people)
    {
        var house = Add(Building.FirstHouse, workers: 0);
        HouseGrowth.SetLevel(house, level);
        house.Population = people;
        return house;
    }

    [Fact]
    public void TheHistoryKeepsTheLastMonths()
    {
        for (int month = 1; month <= 30; month++)
        {
            _city.Population = month;
            Population.TurnMonth(_city);
        }
        Assert.Equal(30, _city.People.MonthsRecorded);
        Assert.Equal(Enumerable.Range(11, 20), _city.People.History(20));
        Assert.Equal(Enumerable.Range(1, 30).Concat(new int[10]), _city.People.History(40));
    }

    [Fact]
    public void TheHistoryStartsAgainWhenItIsFull()
    {
        for (int month = 1; month <= 2405; month++)
        {
            _city.Population = month;
            Population.TurnMonth(_city);
        }
        Assert.Equal(Enumerable.Range(2386, 20), _city.People.History(20));
    }

    [Fact]
    public void PeopleAreCountedByTheLevelOfTheirHouses()
    {
        AddHouse(0, 7);
        AddHouse(3, 20);
        AddHouse(3, 15);
        Assert.Equal((20, 7, 35), (_life.Records.PeopleByLevel.Count, _life.Records.PeopleByLevel[0], _life.Records.PeopleByLevel[3]));
    }

    [Fact]
    public void AGranaryNeedsHalfOfItsWorkersToCount()
    {
        Add(BuildingCatalog.Granary, workers: 5).AddToGranary(1, 5000);
        Assert.Equal((0, 0, 14), (_life.Records.Population.Granaries, _life.Records.Population.MonthsOfFood, _life.Records.Population.Stock));
        Add(BuildingCatalog.Granary, workers: 6).AddToGranary(1, 600);
        Assert.Equal((1, 2, 12), (_life.Records.Population.Granaries, _life.Records.Population.MonthsOfFood, _life.Records.Population.Stock)); // 250 a month
    }

    [Theory]
    [InlineData(249, 13)]
    [InlineData(125, 15)]
    [InlineData(0, 14)]
    public void LessThanAMonthOfFoodHasItsOwnWords(int food, int line)
    {
        Add(BuildingCatalog.Granary, workers: 12).AddToGranary(1, food);
        Assert.Equal((0, line), (_life.Records.Population.MonthsOfFood, _life.Records.Population.Stock));
    }

    [Fact]
    public void WhatTheLodgesSentLastMonthFeedsPeople()
    {
        Add(BuildingCatalog.HuntingLodge, workers: 6);
        _city.CountFoodSent(BuildingCatalog.HuntingLodge, 300);
        Assert.Equal(0, _life.Records.Population.Fed);
        Population.TurnMonth(_city);
        Assert.Equal((1200, 50), (_life.Records.Population.Fed, _life.Records.Population.Balance)); // a fifth more than the people eat, and more people come
        Population.TurnMonth(_city);
        Assert.Equal((0, 38), (_life.Records.Population.Fed, _life.Records.Population.Balance));
    }

    [Fact]
    public void TellsWhyPeopleDoNotCome()
    {
        Assert.Equal((25, 20), (_life.Records.Population.Migration, _life.Records.Population.Reason)); // no room
        _city.People.SetHousing(100, 40);
        _city.People[PeopleFact.Flow] = 100;
        Assert.Null(_life.Records.Population.Reason);
        (_city.People[PeopleFact.Flow], _city.People[PeopleFact.Complaint]) = (50, (int)Complaint.Taxes);
        Assert.Equal((26, 24), (_life.Records.Population.Migration, _life.Records.Population.Reason));
    }

    private void AddEnemy()
    {
        var enemy = _city.FigureStore.New()!.Value;
        enemy.Type = Fighters.Bedouin;
    }

    [Fact]
    public void WarKeepsPeopleAway()
    {
        for (int i = 0; i < 4; i++)
        {
            Assert.False(_life.Records.Population.IsAtWar);
            AddEnemy();
        }
        Assert.True(_life.Records.Population is { IsAtWar: true, Migration: 26, Reason: null });
    }

    [Theory]
    [InlineData(3, 100)]
    [InlineData(4, 0)]
    public void ImmigrantsWaitForTheWarToEnd(int enemies, int flow)
    {
        for (int i = 0; i < enemies; i++) AddEnemy();
        _city.People[PeopleFact.Mood] = 90;
        var scene = new CityScene(_city, Models, new Random(1));
        new Immigration(scene, new Walking(scene), new HouseGrowth(scene)).UpdateHouses();
        Assert.Equal(flow, _city.People[PeopleFact.Flow]);
    }
}
