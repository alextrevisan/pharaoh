using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class FleetTests
{
    private const int Size = 40, Border = (CityMap.GridSize - Size) / 2, North = 20, South = 30, StepsPerDay = CityClock.StepsPerDay;
    private static readonly (int X, int Y) FromRiver = (30, 25), LandingPlace = (12, 21), FirstRoad = (38, 10), SecondRoad = (3, 10);

    private readonly SavedCity _city = NewCity();
    private readonly CityLife _life;
    private readonly List<EventNews> _news = [];

    public FleetTests()
    {
        _life = new CityLife(_city, BuildingModels.Parse("10,Hut,{,0,0,0,0,0,0,0,0,0,0,}\n"), seed: 1);
        _life.Told += _news.Add;
        _city.Ratings.Kingdom = 50;
    }

    /// <summary>A river from side to side, with two places for armies by land and the first of those by the river.</summary>
    private static SavedCity NewCity()
    {
        var file = SaveFile.Create();
        file.Mission = SaveFile.NoMission;
        void Set(int at, int value) => BitConverter.TryWriteBytes(file[75].AsSpan(at), (short)value);
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        BitConverter.TryWriteBytes(file[75], (short)-100);
        BitConverter.TryWriteBytes(file[37], -100);
        foreach (var (at, value) in new[] { (908, 0), (910, 10), (912, Size - 1), (914, 10), (948, Size - 1), (950, 25), (952, 0), (954, 25) }) Set(at, value);
        for (int i = 0; i < 16; i++)
        {
            var at = i switch { 0 => FirstRoad, 1 => SecondRoad, 8 => FromRiver, _ => (X: -1, Y: -1) };
            Set(744 + i * 2, at.X);
            Set(776 + i * 2, at.Y);
        }
        for (int i = 0; i < 3; i++)
        {
            BitConverter.TryWriteBytes(file[75].AsSpan(1260 + i * 4), i == 0 ? LandingPlace.X : -1);
            BitConverter.TryWriteBytes(file[75].AsSpan(1272 + i * 4), i == 0 ? LandingPlace.Y : -1);
        }
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int cell = (y + Border) * CityMap.GridSize + x + Border;
                bool isWater = y is >= North and <= South;
                BitConverter.TryWriteBytes(file[7].AsSpan(cell * 4), 14253 + (isWater ? 100 : 321));
                file[8][cell] = CityMap.SingleCell;
                BitConverter.TryWriteBytes(file[10].AsSpan(cell * 4), (int)(isWater ? Terrain.Water : 0));
            }
        return SavedCity.From(file)!;
    }

    /// <summary>An army that arrives in the second month.</summary>
    private void Plan(ArmyKind army, int amount, int route, int warships = 0)
    {
        var each   = _city.Events.Add(-1)!.Value;
        var record = _city.File[136].AsSpan(4 + each.Number * 124, 124);
        record.Clear();
        (record[2], record[3], record[54]) = ((byte)EventKind.Invasion, 1, (byte)warships);
        foreach (int at in new[] { 6, 8, 10, 14, 16, 18, 22, 24, 26, 30, 32, 34, 36, 52 }) BitConverter.TryWriteBytes(record[at..], (short)-1);
        BitConverter.TryWriteBytes(record[4..], (short)army);
        BitConverter.TryWriteBytes(record[12..], (short)amount);
        BitConverter.TryWriteBytes(record[28..], (short)route);
        BitConverter.TryWriteBytes(record[40..], (int)EventTrigger.Once);
    }

    private Figure[] Of(params int[] types) => _city.Figures().Where(f => types.Contains(f.Type)).ToArray();
    private Figure[] Soldiers => _city.Figures().Where(f => Fighters.IsEnemy(f.Type)).ToArray();

    private bool Until(Func<bool> isDone, int days = 40)
    {
        for (int step = 0; step < days * StepsPerDay; step++)
        {
            if (isDone()) return true;
            _life.Advance();
        }
        return isDone();
    }

    [Theory]
    [InlineData(1, 38)]
    [InlineData(2, 3)]
    [InlineData(3, 38)] // there is no third place
    public void RoutesOfArmiesByLandCountFromOne(int route, int column)
    {
        Plan(ArmyKind.Foreign, 10, route);
        Assert.True(Until(() => Soldiers.Length > 0));
        Assert.Equal((column, 10), Soldiers[0].Source);
    }

    [Fact]
    public void TransportsLandTheirSoldiersAndLeave()
    {
        Plan(ArmyKind.Foreign, 20, 9);
        Assert.True(Until(() => Of(Fleets.Transport).Length > 0));
        Assert.Equal([16, 4], Of(Fleets.Transport).Select(ship => ship.Troops.People));
        Assert.Empty(Soldiers);

        Assert.True(Until(() => Soldiers.Length == 20));
        Assert.All(Soldiers, soldier => Assert.True(soldier.Source.Y < North && Combat.Distance(soldier.Source, LandingPlace) <= 3));
        Assert.Equal(2, _news.Count(news => news.ToString().Contains("disembarked")));
        Assert.True(Until(() => Of(Fleets.Transport).Length == 0));
    }

    [Fact]
    public void ShipsStayInTheWater()
    {
        Plan(ArmyKind.Egyptian, 16, 9, warships: 2);
        Assert.True(Until(() => Of(Fleets.EgyptianTransport, Fleets.EgyptianWarship).Length == 3));
        for (int step = 0; step < 30 * StepsPerDay; step++)
        {
            _life.Advance();
            Assert.All(Of(Fleets.EgyptianTransport, Fleets.EgyptianWarship), ship => Assert.InRange(ship.At.Y, North, South));
        }
    }

    [Fact]
    public void WarshipsLeaveAfterFourMonths()
    {
        Plan(ArmyKind.Foreign, 0, 9, warships: 1);
        Assert.True(Until(() => Of(Fleets.Warship).Length == 1));
        Assert.False(Until(() => Of(Fleets.Warship).Length == 0, days: 3 * CityClock.DaysPerMonth));
        Assert.True(Until(() => Of(Fleets.Warship).Length == 0));
    }

    [Fact]
    public void WarshipsRamTheFishingBoats()
    {
        Plan(ArmyKind.Foreign, 0, 9, warships: 1);
        Assert.True(Until(() => Of(Fleets.Warship).Length == 1));
        var boat = _city.FigureStore.New()!.Value;
        (boat.Type, boat.Life) = (Fishing.Boat, 50);
        _city.FigureStore.Move(boat, (20, 28));
        boat.Fine = (20 * Figure.CellLength, 28 * Figure.CellLength);
        var building = _city.BuildingStore.New()!.Value;
        building.Create(BuildingCatalog.FishingWharf, 20, 18, 2, _city.Map);
        (boat.Building, boat.Action, building.Ship) = (building.Id, Fishing.Moored, boat.Id);
        int id = boat.Id;
        Assert.True(Until(() => !_city.Figure(id).InUse || _city.Figure(id).Life <= 0));
    }

    [Fact]
    public void ShipsWithoutLifeSinkWithTheirSoldiers()
    {
        Plan(ArmyKind.Foreign, 16, 9);
        Assert.True(Until(() => Of(Fleets.Transport) is [{ IsHidden: false }]));
        var ship = Of(Fleets.Transport)[0];
        ship.Life = 0;
        _life.Advance();
        Assert.Equal(Fleets.Sinking, ship.Action);
        Assert.True(Until(() => Of(Fleets.Transport).Length == 0, days: 4));
        Assert.Empty(Soldiers);
    }
}
