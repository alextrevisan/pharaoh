using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class SuppliesTests
{
    private const int Grain = 1, Clay = 11, Pottery = 13, Barley = 14, Beer = 15, Flax = 16, Gems = 18;
    private readonly SavedCity _city;
    private readonly Construction _construction;
    private readonly Storage _storage;
    private readonly HashSet<int> _made = [];
    private readonly Supplies _supplies;

    public SuppliesTests()
    {
        (_city, _, _construction) = CityLifeTests.Village();
        var scene = new CityScene(_city, CityLifeTests.CityModels, new Random(1));
        _storage  = new Storage(scene);
        _supplies = new Supplies(scene, _storage, _made.Contains);
    }

    private int[] About(int type) => [.. _supplies.WarningsAbout(type)];

    /// <summary>Another city has it to sell, and there may be a route to it.</summary>
    private void Sell(int resource, bool isOpen = false)
    {
        (_city.File[50][0], _city.File[50][2], _city.File[50][5], _city.File[50][42 + resource]) = (1, (byte)CityKind.EgyptianTrading, (byte)(isOpen ? 1 : 0), 1);
        _city.File[114][resource * 4] = 25;
    }

    /// <summary>A building of the type by the road, without its workers or with them.</summary>
    private void Have(int type, int workers = 0)
    {
        var building = _city.NewBuilding()!.Value;
        building.Create(type, 30, 30, 1, _city.Map);
        building.Workers = (short)workers;
    }

    [Theory]
    [InlineData(BuildingCatalog.Brewery, Barley, 25, 32)]
    [InlineData(BuildingCatalog.Weaver, Flax, 26, 33)]
    [InlineData(BuildingCatalog.Potter, Clay, 27, 34)]
    [InlineData(BuildingCatalog.Jeweler, Gems, 28, 35)]
    public void WorkshopsNeedTheirMaterial(int type, int material, int needs, int build)
    {
        const int openRoute = 29, order = 30;
        Assert.Equal([needs, openRoute], About(type));
        Sell(material);
        Assert.Equal([needs, openRoute], About(type));
        Sell(material, isOpen: true);
        Assert.Equal([needs, order], About(type));
        _city.Commerce.SetOrder(material, TradeOrder.Import);
        Assert.Equal([needs], About(type));
        _made.Add(material);
        Assert.Equal([needs, build], About(type));
    }

    [Fact]
    public void OnlyMakersAtWorkCount()
    {
        _made.Add(Clay);
        Have(BuildingCatalog.ClayPit);
        Assert.Equal([27, 34], About(BuildingCatalog.Potter));
        Have(BuildingCatalog.ClayPit, workers: 5);
        Assert.Empty(About(BuildingCatalog.Potter));
    }

    [Fact]
    public void BrickworksNeedClayAndStraw()
    {
        _made.UnionWith([Clay, Grain]);
        Assert.Equal([143, 34, 81], About(BuildingCatalog.Brickworks));
        Have(BuildingCatalog.GrainFarm, workers: 5);
        Assert.Equal([27, 34], About(BuildingCatalog.Brickworks));
        Have(BuildingCatalog.ClayPit, workers: 5);
        Assert.Empty(About(BuildingCatalog.Brickworks));
    }

    [Fact]
    public void SenetHousesNeedABrewery()
    {
        _made.Add(Barley);
        Assert.Equal([135, 136], About(BuildingCatalog.SenetHouse));
        Sell(Beer);
        Assert.Equal([135, 190], About(BuildingCatalog.SenetHouse));
        Sell(Beer, isOpen: true);
        Assert.Equal([135, 189], About(BuildingCatalog.SenetHouse));
        Have(BuildingCatalog.Brewery);
        Sell(Barley, isOpen: true);
        Assert.Equal([135, 166], About(BuildingCatalog.SenetHouse)); // for the brewery
        Have(BuildingCatalog.BarleyFarm);
        Assert.Equal([135], About(BuildingCatalog.SenetHouse));
    }

    [Fact]
    public void LampMakersHearWhatToDoAboutEach()
    {
        const int oil = 31;
        _made.Add(Pottery);
        Assert.Equal([253, 257, 254], About(BuildingCatalog.LampMaker));
        Sell(oil, isOpen: true);
        Assert.Equal([253, 258, 254], About(BuildingCatalog.LampMaker));
        Have(BuildingCatalog.Potter, workers: 5);
        Assert.Equal([263, 30], About(BuildingCatalog.LampMaker));
    }

    [Fact]
    public void MonumentsNeedTheirBlocks()
    {
        _made.UnionWith([BuildingCatalog.Stone, BuildingCatalog.Limestone, BuildingCatalog.Bricks]);
        foreach (var plan in BuildingCatalog.All.Select(kind => MonumentPlan.OfType(kind.Type)).OfType<MonumentPlan>())
        {
            int[] expected = plan.Materials.Contains(BuildingCatalog.Bricks) ? plan.Materials.Count > 1 ? [157, 158, 152] : [161, 158]
                : plan.Materials.Count > 1 ? [148, 149, 152] : [155, 149];
            Assert.Equal(expected, About(plan.Type));
        }
        Have(BuildingCatalog.StoneQuarry, workers: 5);
        Assert.Contains(BuildingCatalog.All, kind => MonumentPlan.OfType(kind.Type) != null && About(kind.Type) is [156, 152]);
    }

    [Fact]
    public void VenuesNeedTheirSchools()
    {
        Assert.Equal([42, 206], About(BuildingCatalog.Booth));
        Assert.Equal([43, 206, 207], About(BuildingCatalog.Bandstand));
        Assert.Equal([44, 206, 207, 208], About(BuildingCatalog.Pavilion));
        Have(BuildingCatalog.JugglerSchool);
        Assert.Equal([42], About(BuildingCatalog.Booth)); // it has nobody yet
        Have(BuildingCatalog.JugglerSchool, workers: 5);
        Assert.Empty(About(BuildingCatalog.Booth));
    }

    [Fact]
    public void OthersNeedPeople()
    {
        Assert.Equal([17], About(BuildingCatalog.Granary));
        Assert.Equal([41], About(BuildingCatalog.Recruiter));
        Assert.Equal([40], About(Forts.Archers));
        Assert.Empty(About(BuildingCatalog.Physician));
    }

    [Fact]
    public void HousesNeedReasonsToFill()
    {
        const int flowOfFew = 50, tooFewJobs = 90, lowFood = 91, eatMore = 92, noJobs = 123;
        (_city[PeopleFact.Flow], _city[PeopleFact.Refused]) = (flowOfFew, 0);
        _city[PeopleFact.Complaint] = (int)Complaint.Jobs;
        BitConverter.TryWriteBytes(_city.File[28].AsSpan(CityPopulation), 100);
        Assert.Equal(Immigration.WhyNot(_city, flowOfFew) == noJobs ? [noJobs] : [], _supplies.WarningsAboutHouses());

        BitConverter.TryWriteBytes(_city.File[28].AsSpan(CityPopulation), 400); // a town with no food
        BitConverter.TryWriteBytes(_city.File[28].AsSpan(Unemployed), 11);
        Assert.Equal([eatMore, tooFewJobs, lowFood], _supplies.WarningsAboutHouses().Take(3));
        _city.File.Mission = 0;
        Assert.Equal([eatMore, lowFood], _supplies.WarningsAboutHouses());
    }

    private const int CityPopulation = 0xea1894 - 0xe9ce98, Unemployed = 0xea446c - 0xe9ce98;

    [Fact]
    public void TemplesDoNotStopArmies()
    {
        const int noTroops = 102;
        int temple = BuildingCatalog.FirstTemple;
        Assert.DoesNotContain(noTroops, About(temple));
        var record = _city.File[136].AsSpan(4 + _city.Events.Add(-1)!.Value.Number * 124, 124);
        record.Clear();
        record[2] = (byte)EventKind.Invasion;
        BitConverter.TryWriteBytes(record[44..], (short)24); // months from the warning to the army
        var army = _city.Events.All.Single();
        (army.Year, army.Month) = (_city.CurrentYear - _city.Scenario.StartYear, _city.CurrentMonth);
        Assert.Contains(noTroops, About(temple));
        Assert.DoesNotContain(noTroops, About(BuildingCatalog.Granary));
    }
}
