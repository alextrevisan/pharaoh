using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

public class NavyTests
{
    private const int Size = 60, Border = (CityMap.GridSize - Size) / 2, North = 20, South = 34, Wood = 20;
    private static readonly BuildingModels Models = BuildingModels.Parse(
        "72,Storage Yard,{,50,-5,2,2,3,6,0,0,0,0,}\n74,Shipwright,{,350,-12,2,2,6,20,0,0,0,0,}\n76,Fishing Wharf,{,60,-8,2,2,4,6,0,0,0,0,}\n182,Warship Wharf,{,600,-4,1,1,4,15,0,0,0,0,}\n");

    private readonly SavedCity _city = NewCity();
    private readonly CityLife _life;
    private readonly Construction _construction;

    public NavyTests()
    {
        _life = new CityLife(_city, Models, seed: 1);
        _construction = new Construction(_city.Map, Models, _city) { RiverEntry = _city.Scenario.RiverEntry, Rules = new TestRules { HasAllWarshipWharves = () => _life.Site.HasAllWarshipWharves } };
        _construction.Settled += _life.Site.OnBuilt;
        _city.Funds = 9000;
    }

    /// <summary>A river from side to side, and a road along its north shore.</summary>
    private static SavedCity NewCity()
    {
        var file = SaveFile.Create();
        file.Mission = SaveFile.NoMission;
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        foreach (var (at, value) in new[] { (908, 0), (910, 17), (912, Size - 1), (914, 17), (948, 0), (950, 27), (952, Size - 1), (954, 27), (1042, 1), (1118, 1) })
            BitConverter.TryWriteBytes(file[75].AsSpan(at), (short)value);
        BitConverter.TryWriteBytes(file[75], (short)-100);
        BitConverter.TryWriteBytes(file[37], -100);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int cell = (y + Border) * CityMap.GridSize + x + Border;
                bool isWater = y is >= North and <= South, isRoad = y == 17;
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
    private Building Wharf => _city.Buildings().First(b => b.Type == BuildingCatalog.WarshipWharf);
    private Figure[] Ships => _city.Figures().Where(f => f.Type == Navy.Warship).ToArray();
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

    private void BuildPort(int wood = 200)
    {
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.Shipwright, 4, 18));
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.WarshipWharf, 20, 18));
        var shipwright = Shipwright;
        shipwright.Goods = wood;
    }

    private ShipOrders Moored()
    {
        BuildPort();
        Assert.True(Until(() => Ships is [var ship] && ship.Action == Navy.Engaging));
        var (x, y) = Ship.At;
        return _life.Commands.ShipAt(x, y)!;
    }

    private Figure Enemy(int type, int x, int y, int life = 100)
    {
        var enemy = new Walking(new CityScene(_city, Models, new Random(1))).Appear(type, (x, y), Fleets.Waiting)!.Value;
        enemy.Oppose();
        (enemy.Life, enemy.Wait, enemy.MonthHere) = (life, 30000, (byte)_city.CurrentMonth);
        return enemy;
    }

    [Fact]
    public void TheWharfGoesOnTheShoreWithImagesOfItsOwn()
    {
        BuildPort();
        Assert.Equal((3, 2), ((int)Wharf.Size, Wharf.Side));
        Assert.Equal(new GameImage("Pharaoh_Terrain", 840), _city.Map.ImageAt(20, 18));
        Assert.True(_city.Permissions.Allows(BuildingCatalog.WarshipWharf));
        Assert.False(_city.Permissions.Allows(BuildingCatalog.TransportWharf));
        Assert.Contains(BuildingMenu.For(BuildingMenu.Categories - 1, _city.Permissions.Allows), entry => entry.Type == BuildingCatalog.WarshipWharf);
    }

    [Fact]
    public void ThereIsAPlaceForSixWarships()
    {
        for (int i = 0; i < 6; i++) Assert.Equal(BuildResult.Done, Build(BuildingCatalog.WarshipWharf, 4 + 5 * i, 18));
        Assert.Equal(BuildResult.TooManyWarshipWharves, Build(BuildingCatalog.WarshipWharf, 40, 18));
    }

    [Fact]
    public void TheShipwrightBuildsAWarshipWithWood()
    {
        BuildPort(wood: 90);
        Assert.False(Until(() => Shipwright.Order != 0 || Ships.Length > 0, days: 30));
        var shipwright = Shipwright;
        shipwright.Goods = 150;
        Assert.True(Until(() => Ships.Length == 1));
        Assert.Equal((50, 0, Ship.Id), (Shipwright.Goods, Shipwright.Order, Wharf.OrderedBoat));
        Assert.Equal((300, 100, 20, Wharf.Id), (Ship.Life, Ship.Attack, Ship.WeakAttack, Ship.Building));
        Assert.True(Until(() => Ship.Action == Navy.Engaging));
        Assert.Equal(Ship.Id, Wharf.Ship);
        Assert.InRange(Ship.Image, 7913, 7920);
        Assert.False(Until(() => Ships.Length > 1, days: 30));
    }

    /// <summary>The boat is seen while someone works on it.</summary>
    [Fact]
    public void TheBoatIsOnTheSlipWhileItIsBuilt()
    {
        BuildPort();
        IEnumerable<ShoreWork> OnSlip() => _life.View.MovingImages().Where(each => _city.BuildingAt(each.At.X, each.At.Y) == Shipwright.Id).Select(each => each.OnShore!.Value);
        Assert.Empty(OnSlip());
        Assert.True(Until(() => Shipwright.Order != 0));
        Assert.Equal(new ShoreWork(2538, 1, 12, 85, 20), OnSlip().Single());
        var shipwright = Shipwright;
        shipwright.Goods = 0;
        Assert.Empty(OnSlip());
        shipwright.Order = Shipwrights.ToBuild | Fishing.Boat;
        Assert.Equal(2741, OnSlip().Single().First);
    }

    [Fact]
    public void FishingBoatsComeFirstAndTakeNoWood()
    {
        BuildPort();
        _construction.Preview(BuildTool.Road, (12, 18), (12, 18));
        Assert.Equal(BuildResult.Done, _construction.Commit());
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.FishingWharf, 12, 19));
        Assert.True(Until(() => _city.Figures().Any(f => f.Type == Fishing.Boat)));
        Assert.Empty(Ships);
        Assert.Equal(200, Shipwright.Goods);
        Assert.True(Until(() => Ships.Length == 1));
    }

    [Fact]
    public void YardsSendWoodToTheShipwright()
    {
        BuildPort(wood: 0);
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.StorageYard, 10, 14));
        var yard = _city.Buildings().First(b => b.Type == BuildingCatalog.StorageYard);
        new Storage(new CityScene(_city, Models, new Random(1))).Add(yard, Wood, 400);
        Assert.True(Until(() => Ships.Length == 1, days: 80));
    }

    [Fact]
    public void AShipWithoutItsWharfSinks()
    {
        Moored();
        _construction.Preview(BuildTool.Clear, (20, 18), (20, 18));
        _construction.Commit();
        Assert.True(Until(() => Ships.Length == 0, days: 5));
    }

    [Fact]
    public void ItGoesWhereItIsToldAndStaysThere()
    {
        var orders = Moored();
        Assert.True(orders.IsWarship);
        Assert.Equal((0, ShipOrder.Engage), (orders.Hull, orders.Current));
        Assert.False(orders.CanTake(ShipOrder.Repair) || orders.CanTake(ShipOrder.Return));
        orders.Give(ShipOrder.Hold);
        Assert.True(orders.Send(40, 28));
        Assert.True(Until(() => Ship.At == (40, 28), days: 10));
        Assert.Equal(0, Wharf.Ship);
        Enemy(Fleets.Warship, 40, 31);
        Assert.False(Until(() => Ship.At != (40, 28), days: 5));

        orders.Give(ShipOrder.Return);
        Assert.True(Until(() => Wharf.Ship == Ship.Id, days: 10));
        Assert.True(Until(() => orders.Current == ShipOrder.Engage, days: 2));
    }

    [Fact]
    public void AClickOnLandSendsItToTheClosestWater()
    {
        var orders = Moored();
        Assert.True(orders.Send(45, 38));
        Assert.True(Until(() => Ship.At is { Y: > 30, X: > 38 } && Ship.Route == 0, days: 12));
    }

    [Fact]
    public void ItOnlyLeavesTheWharfForEnemiesNearby()
    {
        Moored();
        var place = Ship.At;
        var far = Enemy(Fleets.Transport, 50, 30);
        Assert.False(Until(() => Ship.At != place, days: 5));
        Assert.Equal(100, far.Life);
        int near = Enemy(Fleets.Transport, place.X + 5, place.Y + 3).Id;
        Assert.True(Until(() => !_city.Figure(near).InUse, days: 20));
        Assert.True(Until(() => Ship.At == place && Ship.Route == 0, days: 20));
    }

    [Fact]
    public void ItSeeksTheTransportsWithSoldiersFirst()
    {
        var orders = Moored();
        var loaded = Enemy(Fleets.Transport, 45, 28);
        loaded.HasTroops = true;
        int id = loaded.Id;
        Enemy(Fleets.Warship, 40, 28, life: 5000);
        orders.Give(ShipOrder.Seek);
        Assert.True(Until(() => Ship.Prey == id, days: 2));
        Assert.True(Until(() => !_city.Figure(id).InUse || _city.Figure(id).Life <= 0, days: 20));
        Assert.Equal(ShipOrder.Seek, orders.Current);
    }

    [Fact]
    public void ItShootsAtSoldiersOnLand()
    {
        Moored();
        var scene    = new CityScene(_city, Models, new Random(1));
        var walking  = new Walking(scene);
        var invasion = new Invasions(scene, walking, new Combat(scene, walking, FigureModels.Default), new Fires(scene, walking));
        invasion.Land(ArmyKind.Foreign, 16, (Ship.At.X + 4, 15), 0, 0);
        Assert.True(Until(() => _city.Figures().Any(f => f.Type == Fighters.Arrow), days: 6));
    }

    /// <summary>The images of a ship that moves and of one that stands still are not in the same place, so it cannot change at every step.</summary>
    [Fact]
    public void AShipBesideItsPreyStandsStill()
    {
        Moored();
        var (x, y) = Ship.At;
        Enemy(Fleets.Transport, x + 4, y, life: 5000);
        Assert.True(Until(() => _life.Records.Warships.Any() && Combat.Distance(Ship.At, (x + 4, y)) == 0, days: 6));
        var images = new List<int>();
        for (int i = 0; i < 60; i++)
        {
            _life.Advance();
            images.Add(Ship.Image);
        }
        Assert.InRange(images.Zip(images.Skip(1)).Count(pair => pair.First != pair.Second), 0, 6);
    }

    private void Hunter(int x, int y)
    {
        var enemy = Enemy(Fleets.Warship, x, y, life: 5000);
        (enemy.Action, enemy.Wait, enemy.IsHidden) = (Fleets.Hunting, 0, false);
    }

    [Fact]
    public void EnemyWarshipsThrowSpearsAtTheBoats()
    {
        var orders = Moored();
        orders.Give(ShipOrder.Hold);
        Hunter(Ship.At.X + 6, Ship.At.Y);
        int life = Ship.Life;
        Assert.True(Until(() => _city.Figures().Any(f => f.Type == Fighters.Spear), days: 6));
        Assert.True(Until(() => Ship.Life < life, days: 6));
    }

    [Fact]
    public void AMerchantShipThatIsHitSinks()
    {
        Moored();
        var merchant = _city.NewFigure()!.Value;
        (merchant.Type, merchant.Action) = (Pharaoh.Core.Simulation.Ships.Ship, Pharaoh.Core.Simulation.Ships.Moored);
        _city.MoveFigure(merchant, (40, 28));
        merchant.Fine = (40 * Figure.CellLength + 7, 28 * Figure.CellLength + 7);
        int id = merchant.Id;
        Hunter(44, 28);
        Assert.True(Until(() => _city.Figure(id).Action == Combat.Dying, days: 6));
        Assert.True(Until(() => !_city.Figure(id).InUse, days: 6));
    }

    [Fact]
    public void ABadlyHurtShipGoesToBeRepairedByItself()
    {
        var orders = Moored();
        var ship = Ship;
        ship.Life = 40;
        Assert.True(Until(() => Ship.Action == Navy.InRepair, days: 10));
        Assert.False(orders.CanTake(ShipOrder.Hold));
        Assert.Equal((5, ShipOrder.Repair), (orders.Hull, orders.Current));
        int wood = Shipwright.Goods;
        Assert.True(Until(() => Ship.Life == 300, days: 30));
        Assert.Equal(wood - 26, Shipwright.Goods);
        Assert.True(Until(() => Wharf.Ship == Ship.Id, days: 10));
    }

    [Fact]
    public void EnemyWarshipsGoAfterOurs()
    {
        var orders = Moored();
        orders.Give(ShipOrder.Hold);
        var enemy = Enemy(Fleets.Warship, 40, 28, life: 5000);
        enemy.Wait = 1;
        Assert.True(Until(() => Ship.Life < 300, days: 40));
    }

    [Fact]
    public void TheShipsWaitForTheirRepairsInOrder()
    {
        var queue = _city.RepairQueue(0);
        queue.Start();
        foreach (int ship in new[] { 7, 8, 9 }) queue.Add(ship);
        Assert.Equal([3, 20, 1, 3, 1, 0, 7, 8, 9], Enumerable.Range(0, 9).Select(i => BitConverter.ToInt32(_city.File[140], i * 4)));
        queue.Remove(8);
        Assert.Equal((2, 7, 9, 0), (queue.Length, queue.Take(), queue.Take(), queue.Length));
        for (int i = 0; i < 20; i++) Assert.True(queue.Add(i));
        Assert.False(queue.Add(20));
    }

    [Fact]
    public void AShipThatIsNotTooHurtMayLeaveTheShipwright()
    {
        var orders = Moored();
        var ship = Ship;
        ship.Life = 200;
        orders.Give(ShipOrder.Repair);
        Assert.True(Until(() => Ship.Action == Navy.InRepair, days: 10));
        orders.Give(ShipOrder.Return);
        Assert.Equal(0, _city.RepairQueue(Shipwright.RepairQueue - 1).Length);
        Assert.True(Until(() => Wharf.Ship == Ship.Id, days: 10));
    }

    // ---- In the service of the kingdom

    private const int StepsPerMonth = 16 * SavedCity.StepsPerDay;

    private ShipOrders Called(int amount, bool isBySea, out ScenarioEvent request)
    {
        Moored();
        var ship = Assert.Single(_life.Records.Warships);
        request  = KingdomCalls.Add(_city, amount, months: 4, isBySea: isBySea);
        int number = request.Number;
        Assert.True(Until(() => _life.Records.Battles.Any(each => each.Number == number)));
        return ship;
    }

    [Fact]
    public void AChosenWarshipFightsFarAwayAndComesBack()
    {
        var ship = Called(amount: 1, isBySea: true, out var request);
        int life = Ship.Life, number = request.Number;
        Assert.Equal((true, false), (_life.Records.AreTroopsNeeded(isBySea: true), _life.Records.AreTroopsNeeded(isBySea: false)));
        Assert.False(_life.Commands.SendTroops()); // none was chosen
        ship.IsChosen = true;
        Assert.True(_life.Commands.SendTroops());
        Assert.Equal((true, number), (ship.IsAway, Ship.Event));
        Assert.False(ship.CanTake(ShipOrder.Return));
        Assert.False(_life.Commands.SendTroops());

        Assert.True(Until(() => Ship.IsHidden));
        Assert.Equal((Navy.Abroad, _city.Scenario.RiverEntry), (Ship.Action, Ship.At));
        Assert.Equal(0, Wharf.Ship);

        Assert.True(Until(() => _city.Events[number].Troops == TroopState.Winners, days: 100));
        Assert.InRange(Ship.Life, 1, life - 1);
        Assert.True(Until(() => !Ship.IsHidden, days: 60));
        Assert.Equal((false, -1), (ship.IsChosen, Ship.Event));
        Assert.True(Until(() => Ship.Action == Navy.Engaging));
        Assert.Equal((false, Ship.Id), (ship.IsAway, Wharf.Ship));
    }

    [Fact]
    public void AWarshipThatIsTooWeakSinksFarAway()
    {
        var ship = Called(amount: 5000, isBySea: true, out var request);
        int number = request.Number;
        ship.IsChosen = true;
        Assert.True(_life.Commands.SendTroops());
        Assert.True(Until(() => _city.Events[number].Troops == TroopState.Over, days: 100));
        Assert.Empty(Ships);
        Assert.Equal((0, 0), ((int)Wharf.OrderedBoat, (int)Wharf.Ship));
        // The wharf can have another one.
        var shipwright = Shipwright;
        shipwright.Goods = 200;
        Assert.True(Until(() => Ships.Length == 1));
    }

    [Fact]
    public void WarshipsDoNotGoToBattlesOnLand()
    {
        var ship = Called(amount: 1, isBySea: false, out _);
        ship.IsChosen = true;
        Assert.False(_life.Commands.SendTroops());
        Assert.False(ship.IsAway);
    }

    [Fact]
    public void AWarshipAwayIsStillAwayInASavedGame()
    {
        var ship = Called(amount: 1, isBySea: true, out _);
        ship.IsChosen = true;
        Assert.True(_life.Commands.SendTroops());
        Assert.True(Until(() => Ship.IsHidden));
        _ = new CityLife(_city, Models, seed: 2);
        Assert.Equal((17 + 1, true), (_city.File[21][Ship.Id * Figure.RecordSize + 56], Ship.IsForEvent));
    }
}
