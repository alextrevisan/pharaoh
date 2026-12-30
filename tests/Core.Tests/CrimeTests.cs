using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class CrimeTests
{
    private const int Size = 40, Road = 1022, Sand = 321, Palace = 187;

    private static readonly BuildingModels Models = BuildingModels.Parse(
        "55,Police Station,{,30,-2,1,1,2,6,10,0,0,100,}\n184,Courthouse,{,150,8,2,-2,3,10,0,5,0,500,}\n"
        + "House 1 - Small Hut,{,-99,99,0,0,0,0,0,0,0,0,0,0,0,0,0,30,25,5,5,1,50,40,2.5,,}\n");

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly List<int> _warnings = [];

    /// <summary>A healthy city of 1000 people, with a road along row 10 and money to steal.</summary>
    public CrimeTests()
    {
        var file = SaveFile.Create();
        file.Mission = SaveFile.NoMission;
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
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
        (_city.Population, _city.Ratings.Health, _city.Funds) = (1000, 100, 1000);
        _life = new CityLife(_city, Models, seed: 1);
        _life.Warned += _warnings.Add;
    }

    private Building AddHouse(int x)
    {
        var house = _city.BuildingStore.New()!.Value;
        house.Create(Building.FirstHouse, x, 11, 1, _city.Map);
        house.CrimeRisk     = 0;
        house.EntryDistance = 1;
        (house.Population, house.Road) = (5, (x, 10));
        _city.BuildingStore.SetAt(x, 11, house.Id);
        return house;
    }

    private Building Add(int type, int x, int y, int size)
    {
        var building = _city.BuildingStore.New()!.Value;
        building.Create(type, x, y, size, _city.Map);
        building.Road = (x, 10);
        building.EntryDistance = 1;
        for (int row = y; row < y + size; row++)
            for (int column = x; column < x + size; column++) _city.BuildingStore.SetAt(column, row, building.Id);
        return building;
    }

    private IEnumerable<Figure> Thieves => _city.Figures().Where(f => f.Type == Crime.Thief);

    private void SendThief(Building house)
    {
        house.CrimeRisk = Building.WorstRisk;
        for (int i = 0; i < 10; i++) _life.Crime.Break();
    }

    [Fact]
    public void RiskFollowsTheMood()
    {
        var house = AddHouse(5);
        _city.People[PeopleFact.Mood] = 31;
        _life.Crime.Grow();
        Assert.Equal(9, house.CrimeRisk);
        _city.People[PeopleFact.Mood] = 100;
        _life.Crime.Grow();
        Assert.Equal(5, house.CrimeRisk);
        _life.Mood.Update();
        Assert.Equal(35, house.CrimeRisk);
        _city.Population = 250;
        _life.Mood.Update();
        Assert.Equal(0, house.CrimeRisk);
    }

    [Fact]
    public void ThiefTakesPartOfTheTreasury()
    {
        var house  = AddHouse(5);
        var palace = Add(Palace, 20, 6, 4);
        Add(BuildingCatalog.TaxCollector, 30, 8, 2);
        _life.Crime.ShareMoney();
        Assert.Equal(1000 * 50 / 52, palace.Money);
        palace.Money = 1000;

        SendThief(house);
        Assert.Equal(25, house.CrimeRisk);
        Assert.Single(Thieves);
        for (int i = 0; i < 400 && Thieves.Any(); i++)
            foreach (var thief in Thieves.ToArray()) _life.Crime.Move(thief);
        Assert.Empty(Thieves);
        Assert.Equal([100], _warnings);
        Assert.Equal(1000 - 90, _city.Funds); // 9% in the normal level
        Assert.Equal(90, _city.Accounts.ThisYear(Entry.Theft));
    }

    [Fact]
    public void ThereIsAThiefForEachFiftyPeopleAtMost()
    {
        _city.Population = 149;
        for (int x = 5; x < 10; x++)
        {
            var house = AddHouse(x);
            house.CrimeRisk = Building.WorstRisk;
        }
        for (int i = 0; i < 9; i++) _life.Crime.Break();
        Assert.Empty(Thieves);
        _life.Crime.Break();
        Assert.Equal(2, Thieves.Count());
    }

    [Fact]
    public void ConstableKillsTheThiefOnTheWay()
    {
        var house   = AddHouse(5);
        Add(Palace, 30, 6, 4);
        var station = Add(BuildingCatalog.Police, 12, 11, 1);
        (station.Workers, station.DaysSinceWalker) = (6, 5);
        _life.Crime.ShareMoney();
        SendThief(house);
        bool fought = false;
        for (int i = 0; i < 40 * CityClock.StepsPerDay && Thieves.Any(); i++)
        {
            station.Workers = 6;
            _life.Advance();
            fought |= _city.Figures().Count(Combat.IsFighting) == 2;
        }
        Assert.True(fought);
        Assert.Empty(Thieves);
        Assert.Empty(_warnings.Where(line => line == 100));
        Assert.Equal(1000, _city.Funds);
        Assert.DoesNotContain(_city.Figures(), Combat.IsFighting);
    }

    [Fact]
    public void ConstablesCalmTheHousesTheyPass()
    {
        var house = AddHouse(12);
        house.CrimeRisk = 400;
        var station = Add(BuildingCatalog.Police, 13, 11, 1);
        _city.People[PeopleFact.Mood] = 80;
        for (int i = 0; i < 6 * CityClock.StepsPerDay; i++)
        {
            station.Workers = 6;
            _life.Advance();
        }
        Assert.InRange(house.CrimeRisk, 25, 300);
    }

    [Fact]
    public void ThiefRobsTheManWithTheGold()
    {
        var thief = Appear(Crime.Thief, 7);
        thief.Action = FigureAction.Arriving;
        var man = Appear(Carts.Man, 7);
        (man.Resource, man.Amount) = (Building.Gold, 100);
        _life.Crime.Meet(thief);
        Assert.False(man.InUse);
        for (int i = 0; i <= 10; i++) _life.Crime.Move(thief);
        Assert.False(thief.InUse);
        Assert.Equal([201], _warnings);
        Assert.Equal((1000, 100), (_city.Funds, _city.Accounts.ThisYear(Entry.Theft)));
    }

    private Figure Appear(int type, int x) => new Walking(new CityScene(_city, Models, new Random(1))).Appear(type, (x, 10), FigureAction.Waiting)!.Value;

    [Fact]
    public void AWaveOfCrimeStartsInTheWorstHouses()
    {
        var calm  = AddHouse(5);
        var worse = AddHouse(9);
        AddHouse(12);
        (calm.CrimeRisk, worse.CrimeRisk) = (10, 200);
        _life.Crime.Break(1);
        Assert.Equal(worse.Id, Assert.Single(Thieves).Building);
        _life.Crime.Break(5);
        Assert.Equal([worse.Id, calm.Id], Thieves.Select(thief => thief.Building)); // nobody leaves the house with no risk
    }

    /// <summary>Enemies take part of the money of a place that they tear down.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 150)]
    [InlineData(2, 300)]
    [InlineData(4, 1000)]
    public void EnemiesTakeMoreInHarderLevels(int difficulty, int stolen)
    {
        var palace  = Add(Palace, 20, 6, 4);
        var mansion = Add(BuildingCatalog.FirstMansion, 30, 7, 3);
        _city[FamilyFact.Savings] = 1000;
        _city.ChangeDifficulty(difficulty);
        _life.Crime.ShareMoney();
        _life.Crime.Plunder(palace);
        _life.Crime.Plunder(mansion);
        Assert.Equal((1000 - stolen, stolen, 1000 - stolen), (_city.Funds, _city.Accounts.ThisYear(Entry.Theft), _city.Family.Savings));
        Assert.Equal(stolen == 0 ? [] : [198, 197], _warnings);
    }

    // ---- Tomb robbers.

    private IEnumerable<Figure> Robbers => _city.Figures().Where(f => f.Type == TombRobbers.Robber);

    [Fact]
    public void TheFirstThreeCriminalsRobTombsIfThereIsAnythingInThem()
    {
        for (int x = 5; x < 10; x++)
        {
            var house = AddHouse(x);
            house.CrimeRisk = Building.WorstRisk;
        }
        _city.Provisions.Add(Building.Beer, 1);
        for (int i = 0; i < 10; i++) _life.Crime.Break();
        Assert.Equal((3, 2), (Robbers.Count(), Thieves.Count()));
        // They give up if there is no tomb.
        for (int day = 0; day < 2; day++)
            for (int i = 0; i < CityClock.StepsPerDay; i++) _life.Advance();
        Assert.Empty(Robbers);
        Assert.Empty(_warnings.Where(line => line is >= 249 and <= 252));
    }

    [Theory]
    [InlineData(2, 44)]
    [InlineData(4, 40)]
    public void AMausoleumOfAMissionBeforeIsPlundered(int difficulty, int kingdom)
    {
        InheritMausoleum();
        _city.ChangeDifficulty(difficulty);
        _city.Ratings.Kingdom = 50;
        SendThief(AddHouse(5));
        Assert.Single(Robbers);
        Assert.Empty(Thieves);
        for (int i = 0; i < 20 * CityClock.StepsPerDay && Robbers.Any(); i++) _life.Advance();
        Assert.Empty(Robbers);
        Assert.Contains(250, _warnings);
        Assert.Equal((kingdom, 1), (_city.Ratings.Kingdom, _city.RecentRobberies));
    }

    [Fact]
    public void ACaughtTombRobberPleasesTheKingdom()
    {
        InheritMausoleum();
        _city.Ratings.Kingdom = 50;
        var station = Add(BuildingCatalog.Police, 12, 11, 1);
        (station.Workers, station.DaysSinceWalker) = (6, 5);
        SendThief(AddHouse(5));
        for (int i = 0; i < 40 * CityClock.StepsPerDay && Robbers.Any(); i++)
        {
            station.Workers = 6;
            _life.Advance();
        }
        Assert.Equal([252], _warnings.Where(line => line is >= 249 and <= 252));
        Assert.Equal((51, 0), (_city.Ratings.Kingdom, _city.RecentRobberies));
    }

    /// <summary>One part of it is enough. Its way in is by the road.</summary>
    private void InheritMausoleum()
    {
        var part = _city.BuildingStore.New()!.Value;
        part.Create(BuildingCatalog.Mausoleum, 14, 5, Mausoleum.PieceSize, _city.Map);
        part.Inherit((14, 5), isTurned: false);
    }
}
