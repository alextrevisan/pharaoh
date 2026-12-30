using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class MoodTests
{
    private const int Size = 40, Road = 1022, Sand = 321;

    private static readonly BuildingModels Models = BuildingModels.Parse(
        "House 1 - Small Hut,{,-99,99,0,0,0,0,0,0,0,0,0,0,0,0,0,30,25,5,5,1,50,40,2.5,,}\n"
        + "House 2 - Large Hut,{,-99,99,0,0,0,0,0,0,0,0,0,0,0,0,0,27,25,10,7,1,40,30,3.5,,}\n"
        + "House 3 - Small Shanty,{,-99,99,0,0,0,0,0,0,0,0,1,0,0,0,0,24,22,15,9,1,40,20,4.5,,}\n");
    private static readonly TaxTolerance Taxes = TaxTolerance.Parse(";,0%,<10%\n0%,{,0,0,0,}\n1%,{,3,1,-2,}\n");

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly List<int> _warnings = [];

    /// <summary>A city of 1000 people with just enough jobs, and a road along row 10 from the entrance to the exit.</summary>
    public MoodTests()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        BitConverter.TryWriteBytes(file[75].AsSpan(910), (short)10);
        BitConverter.TryWriteBytes(file[75].AsSpan(912), (short)(Size - 1));
        BitConverter.TryWriteBytes(file[75].AsSpan(914), (short)10);
        BitConverter.TryWriteBytes(file[37], -100);
        int border = (CityMap.GridSize - Size) / 2;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int cell = (y + border) * CityMap.GridSize + x + border;
                BitConverter.TryWriteBytes(file[7].AsSpan(cell * 4), 14253 + (y == 10 ? Road : Sand));
                file[8][cell] = CityMap.SingleCell;
                BitConverter.TryWriteBytes(file[10].AsSpan(cell * 4), (int)(y == 10 ? Terrain.Road : Terrain.Groundwater));
            }
        _city = SavedCity.From(file)!;
        _city.Population = 1000;
        _city.Ratings.Health = 100;
        _city.Workforce.Set(100, 100, 100, 93, 93); // neither too many nor too few without a job
        _life = new CityLife(_city, Models, seed: 1, taxes: Taxes);
        _life.Warned += _warnings.Add;
    }

    private Building AddHouse(int x, int level = 2, int people = 5, int spirits = 50)
    {
        var house = _city.BuildingStore.New()!.Value;
        house.Create(Building.FirstHouse + level, x, 11, 1, _city.Map);
        (house.Level, house.Population, house.Spirits) = (level, people, spirits);
        _city.BuildingStore.SetAt(x, 11, house.Id);
        return house;
    }

    [Fact]
    public void FoodMakesPeopleHappyAndHungerGetsWorse()
    {
        var (fed, varied, hungry) = (AddHouse(5), AddHouse(6), AddHouse(7));
        (fed.FoodsEaten, varied.FoodsEaten) = (1, 3);
        for (int i = 0; i < 4; i++) _life.Mood.Update();
        Assert.Equal((54, 58, 50 - 1 - 2 - 3 - 3), (fed.Spirits, varied.Spirits, hungry.Spirits));
        Assert.Equal((54 + 58 + 41) / 3, _city.People.Mood);
    }

    [Fact]
    public void JobsAndTaxesMatterToEveryone()
    {
        var house = AddHouse(5);
        house.FoodsEaten = 1;
        _city.Workforce.Set(100, 100, 100, 70, 70);
        _city.Accounts.TaxRate = 1;
        _city.Accounts.SetTaxed(5, 0, 0, 0); // all of them pay
        _life.Mood.Update();
        Assert.Equal(50 + 1 - 3 - 2, house.Spirits);
        _city.Accounts.TaxRate = 0;
        _city.Workforce.Set(100, 100, 100, 100, 100);
        _life.Mood.Update();
        Assert.Equal(46 + 1 + 1, house.Spirits);
    }

    [Fact]
    public void TheSecondAltarOfBastCheersTheCity()
    {
        AddHouse(5).FoodsEaten = 1;
        var complex = _city.BuildingStore.New()!.Value;
        complex.Create(BuildingCatalog.FirstComplex + 4, 20, 20, 3, _city.Map);
        complex.Altars = 1;
        _life.Mood.Update();
        Assert.Equal(51, _city.People.Mood);
        complex.Altars = 2;
        _life.Mood.Update();
        Assert.Equal(52 + 10, _city.People.Mood);
    }

    [Fact]
    public void HutsResentGoodHousesEveryOtherTime()
    {
        var hut = AddHouse(5, level: 0);
        AddHouse(6, level: 14).FoodsEaten = 1;
        _life.Mood.Update();
        _life.Mood.Update();
        _life.Mood.Update();
        Assert.Equal(50 - 6, hut.Spirits);
    }

    [Fact]
    public void PeopleOfSmallCitiesAreContent()
    {
        var (house, empty) = (AddHouse(5), AddHouse(6, people: 0));
        _city.Population = 199;
        _life.Mood.Update();
        Assert.Equal((70, 70, 70), (house.Spirits, empty.Spirits, _city.People.Mood));
        _city.Population = 299;
        _life.Mood.Update();
        Assert.Equal((60, 70), (house.Spirits, empty.Spirits));
    }

    [Fact]
    public void PeopleSayHowTheyFeelAndWhy()
    {
        AddHouse(5, spirits: 41);
        _city.People[PeopleFact.LastMood] = 41;
        _life.Mood.Update();
        Assert.Empty(_warnings);
        _life.Mood.Update();
        Assert.Equal([104 + 3, 115], _warnings);
    }

    private void Days(int days)
    {
        for (int i = 0; i < days * CityClock.StepsPerDay; i++) _life.Advance();
    }

    [Fact]
    public void AngryPeopleLeaveAndThePlotsStay()
    {
        for (int x = 5; x < 15; x++) AddHouse(x, spirits: 5);
        Days(3);
        Assert.Contains(_city.Figures(), figure => figure.Type == Figure.Emigrant);
        Assert.True(_city.Population < 1000);
        Days(12);
        Assert.Contains(_city.Buildings(), house => house is { Population: 0, Type: Building.FirstHouse } && _city.Map.ImageAt(house.X, house.Y) == Construction.Lot);
        Assert.Equal(1000 - _city.Population, 50 - _city.Buildings().Sum(house => house.Population));
        Assert.Contains(131, _warnings); // there is nothing to eat

        foreach (var each in _city.Buildings())
        {
            var house = each;
            house.Spirits = 45; // neither come nor leave
        }
        _city.People[PeopleFact.Mood] = 45;
        for (int i = 0; i < 16 * CityClock.StepsPerDay && _city.Figures().Any(f => f.Type == Figure.Emigrant); i++)
        {
            _city.People[PeopleFact.Mood] = 45;
            _life.Advance();
        }
        Assert.DoesNotContain(_city.Figures(), figure => figure.Type == Figure.Emigrant);
    }

    [Fact]
    public void TaxTableHasALineForEachRateAndAColumnForEachTenth()
    {
        Assert.Equal((3, 1, -2, -2), (Taxes.For(1, 0), Taxes.For(1, 9), Taxes.For(1, 10), Taxes.For(1, 100)));
        Assert.Equal(0, Taxes.For(7, 50));
        Assert.Equal("Tax_Sentiment_Model_Hard.txt", TaxTolerance.FileFor(3));
    }
}
