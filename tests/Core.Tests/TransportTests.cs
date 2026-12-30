using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

public class TransportTests
{
    private const int Size = 60, Border = (CityMap.GridSize - Size) / 2, North = 20, South = 34, Wood = 20;
    private static readonly BuildingModels Models = BuildingModels.Parse(
        "72,Storage Yard,{,50,-5,2,2,3,6,0,0,0,0,}\n74,Shipwright,{,350,-12,2,2,6,20,0,0,0,0,}\n76,Fishing Wharf,{,60,-8,2,2,4,6,0,0,0,0,}\n181,Transport Wharf,{,600,-4,1,1,4,15,0,0,0,0,}\n44,Archers,{,1000,-20,2,2,6,0,0,0,0,0,}\n");

    private readonly SavedCity _city = NewCity();
    private readonly CityLife _life;
    private readonly Construction _construction;

    public TransportTests()
    {
        _life = new CityLife(_city, Models, seed: 1);
        _construction = new Construction(_city.Map, Models, _city) { RiverEntry = _city.Scenario.RiverEntry, Rules = new TestRules { HasAllForts = () => _life.Site.HasAllForts } };
        _construction.Settled += _life.Site.OnBuilt;
        _city.Funds = 9000;
    }

    /// <summary>A river from side to side, and a road along its north shore with a branch to the wharf.</summary>
    private static SavedCity NewCity()
    {
        var file = SaveFile.Create();
        file.Mission = SaveFile.NoMission;
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        foreach (var (at, value) in new[] { (908, 0), (910, 17), (912, Size - 1), (914, 17), (948, 0), (950, 27), (952, Size - 1), (954, 27), (1042, 1), (1120, 1) })
            BitConverter.TryWriteBytes(file[75].AsSpan(at), (short)value);
        BitConverter.TryWriteBytes(file[75], (short)-100);
        BitConverter.TryWriteBytes(file[37], -100);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int cell = (y + Border) * CityMap.GridSize + x + Border;
                bool isWater = y is >= North and <= South, isRoad = y == 17 || (x, y) == (20, 18);
                BitConverter.TryWriteBytes(file[7].AsSpan(cell * 4), 14253 + (isRoad ? 1022 : isWater ? 100 : 321));
                file[8][cell] = CityMap.SingleCell;
                BitConverter.TryWriteBytes(file[10].AsSpan(cell * 4), (int)(isRoad ? Terrain.Road : isWater ? Terrain.Water : 0));
            }
        return SavedCity.From(file)!;
    }

    private BuildResult Build(int type, int x, int y)
    {
        _construction.Preview(BuildTool.For(BuildingCatalog.Find(type)!), (x, y), (x, y));
        return _construction.Commit();
    }

    private Building Shipwright => _city.Buildings().First(b => b.Type == BuildingCatalog.Shipwright);
    private Building Wharf => _city.Buildings().First(b => b.Type == BuildingCatalog.TransportWharf);
    private Figure[] Ships => _city.Figures().Where(f => f.Type == Navy.Transport).ToArray();
    private Figure Ship => Assert.Single(Ships);

    private bool Until(Func<bool> isDone, int days = 40)
    {
        for (int step = 0; step < days * SavedCity.StepsPerDay; step++)
        {
            if (isDone()) return true;
            foreach (var each in _city.Buildings().Where(b => Models[b.Type].Employees > 0))
            {
                var building = each;
                building.Workers = Models[each.Type].Employees;
            }
            _life.Advance();
        }
        return isDone();
    }

    private void Moor()
    {
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.Shipwright, 4, 18));
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.TransportWharf, 20, 19));
        var shipwright = Shipwright;
        shipwright.Goods = 200;
        Assert.True(Until(() => Ships is [var ship] && ship.Action == Navy.Evading));
    }

    private ShipOrders Orders => _life.Commands.ShipAt(Ship.At.X, Ship.At.Y)!;
    private Company Company => Assert.Single(_city.OwnCompanies());
    private Figure[] Soldiers => _city.Figures().Where(f => f.Type == Army.Archer).ToArray();

    /// <summary>A company with some archers in its fort, north of the river.</summary>
    private void Enlist(int count = 3)
    {
        Assert.Equal(BuildResult.Done, Build(Forts.Archers, 30, 5));
        var walking = new Walking(new CityScene(_city, Models, new Random(1)));
        for (int i = 0; i < count; i++)
        {
            var soldier = walking.Appear(Army.Archer, Company.Home, (FigureAction)8)!.Value;
            (soldier.Company, soldier.IsAtRest, soldier.Direction) = (Company.Id, true, 4);
        }
        Assert.True(Until(() => Company.Count == count && Soldiers.All(s => s.Action == (FigureAction)8), days: 5));
    }

    private void Board()
    {
        Moor();
        Enlist();
        Orders.Give(ShipOrder.Embark);
        Assert.Equal(ShipOrder.Embark, Orders.Current);
        Assert.True(Orders.Send(Company.Post.X, Company.Post.Y));
        Assert.True(Until(() => Ship.HasTroops, days: 30));
    }

    [Fact]
    public void TheShipComesWithWoodAndEvades()
    {
        Moor();
        Assert.Equal((100, Ship.Id), (Shipwright.Goods, Wharf.Ship));
        Assert.Equal(ShipOrder.Evade, Orders.Current);
        Assert.True(Orders.CanTake(ShipOrder.Embark));
        Assert.All(new[] { ShipOrder.Engage, ShipOrder.Seek, ShipOrder.Disembark, ShipOrder.Repair, ShipOrder.Return }, order => Assert.False(Orders.CanTake(order)));
        Assert.Contains(BuildingMenu.For(BuildingMenu.Categories - 1, _city.Permissions.Allows), entry => entry.Type == BuildingCatalog.TransportWharf);
    }

    [Fact]
    public void ACompanyGoesAboardWhenAllItsSoldiersHaveCome()
    {
        Board();
        Assert.Equal((Ship.Id, false, Ship.At), (Company.Ship, Company.IsHome, Company.Post));
        Assert.All(Soldiers, soldier => Assert.True(soldier.IsHidden));
        Assert.All(Soldiers, soldier => Assert.DoesNotContain(_city.FiguresAt(soldier.At.X, soldier.At.Y), other => other.Id == soldier.Id));
        Assert.Equal((3, SoldierKind.Archers), (Orders.Aboard!.Count, Orders.Aboard.Kind));
        Assert.False(Orders.CanTake(ShipOrder.Embark));
        // The original hides them only by taking them off the map.
        Assert.All(Soldiers, soldier => Assert.Equal(0, _city.File[21][soldier.Id * Figure.RecordSize + 101]));
    }

    [Fact]
    public void ItLeavesTheCompanyOnTheOtherShore()
    {
        Board();
        Orders.Give(ShipOrder.Disembark);
        Assert.False(Orders.Send(30, South)); // that is water
        Assert.True(Orders.Send(30, South + 8));
        Assert.True(Until(() => !Ship.HasTroops, days: 30));
        Assert.Null(Orders.Aboard);
        Assert.Equal((0, (30, South + 8)), (Company.Ship, Company.Post));
        Assert.True(Until(() => Soldiers.All(s => s.Action == (FigureAction)12 && s.At.Y > South + 4), days: 10));
        Assert.All(Soldiers, soldier => Assert.False(soldier.IsHidden));
        Assert.All(Soldiers, soldier => Assert.Contains(_city.FiguresAt(soldier.At.X, soldier.At.Y), other => other.Id == soldier.Id));
    }

    [Fact]
    public void ACompanyThatIsCalledBackComesByShip()
    {
        Board();
        Assert.True(Orders.Aboard!.Recall());
        Assert.Equal(ShipOrder.Disembark, Orders.Current);
        Assert.True(Until(() => Company.IsHome && Soldiers.All(s => s.Action == (FigureAction)8), days: 40));
        Assert.Equal(3, Company.Count);
    }

    [Fact]
    public void TheSoldiersAboardSinkWithTheShip()
    {
        Board();
        var ship = Ship;
        ship.Life = 0;
        Assert.True(Until(() => Ships.Length == 0, days: 10));
        Assert.Empty(Soldiers);
        Assert.Equal((0, 0, Company.Home), (Company.Ship, Company.Count, Company.Post));
    }

    [Fact]
    public void ItGetsAwayFromAnEnemyShip()
    {
        Moor();
        var enemy = new Walking(new CityScene(_city, Models, new Random(1))).Appear(Fleets.Warship, (Ship.At.X - 6, Ship.At.Y), Fleets.Waiting)!.Value;
        enemy.Oppose();
        (enemy.Life, enemy.Wait, enemy.MonthHere) = (100, 30000, (byte)_city.CurrentMonth);
        int before = Combat.Distance(Ship.At, enemy.At);
        Assert.True(Until(() => Combat.Distance(Ship.At, _city.Figure(enemy.Id).At) >= before + 5, days: 10));
        Assert.Equal(ShipOrder.Evade, Orders.Current);
    }

    [Fact]
    public void ADisbandedCompanyLeavesTheShipEmpty()
    {
        Board();
        var fort = _city.Buildings().First(b => b.Type == Forts.Fort);
        _construction.Preview(BuildTool.Clear, (fort.X, fort.Y), (fort.X, fort.Y));
        _construction.Commit();
        Assert.True(Until(() => !Ship.HasTroops && Soldiers.Length == 0, days: 2));
        Assert.True(Orders.CanTake(ShipOrder.Embark));
    }

    // ---- In the service of the kingdom

    private int Call(int amount, bool isBySea)
    {
        int number = KingdomCalls.Add(_city, amount, months: 4, isBySea: isBySea).Number;
        Assert.True(Until(() => _life.Records.Battles.Any(each => each.Number == number)));
        Assert.Single(_life.Records.Companies).IsChosen = true;
        return number;
    }

    [Fact]
    public void ACompanyAboardServesTheKingdomBySea()
    {
        Board();
        int number = Call(amount: 1, isBySea: true);
        Assert.True(_life.Commands.SendTroops());
        Assert.Equal(number, Company.Battle);
        Assert.True(Until(() => Ship.IsHidden));
        Assert.True(_city.Figure(Company.Standard).IsHidden);
        Assert.True(Until(() => _city.Events[number].Troops == TroopState.Over, days: 150));
        Assert.True(Until(() => !Ship.HasTroops && Company.IsHome && Soldiers.All(s => s.Action == (FigureAction)8), days: 60));
        Assert.Equal((0, -1, 3), (Company.Ship, Company.Battle, Company.Count));
        Assert.False(_city.Figure(Company.Standard).IsHidden);
    }

    [Fact]
    public void ACompanyThatDiesFarAwayTakesItsShipAlong()
    {
        Board();
        int number = Call(amount: 5000, isBySea: true);
        Assert.True(_life.Commands.SendTroops());
        Assert.True(Until(() => _city.Events[number].Troops == TroopState.Over, days: 150));
        Assert.Empty(Ships);
        Assert.Empty(Soldiers);
        Assert.Equal((0, 0, -1), (Company.Ship, Company.Count, Company.Battle));
    }

    [Fact]
    public void OnlyThoseWhoTravelInTheRightWayGo()
    {
        Moor();
        Enlist();
        Call(amount: 1, isBySea: true);
        Assert.False(_life.Commands.SendTroops()); // it is on land
        Orders.Give(ShipOrder.Embark);
        Assert.True(Orders.Send(Company.Post.X, Company.Post.Y));
        Assert.True(Until(() => Ship.HasTroops, days: 30));
        Assert.True(_life.Commands.SendTroops());
    }

    [Fact]
    public void ACompanyAboardDoesNotGoToABattleOnLand()
    {
        Board();
        Call(amount: 1, isBySea: false);
        Assert.False(_life.Commands.SendTroops());
        Assert.False(Company.IsAway);
    }
}
