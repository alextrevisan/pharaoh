using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class InvasionTests
{
    private const int Size = 40, Road = 1022, Sand = 321, Event = 0;
    private const int StepsPerMonth = CityClock.StepsPerDay * CityClock.DaysPerMonth;

    private static readonly BuildingModels Models = BuildingModels.Parse(
        "44,Archers,{,1000,-20,2,2,6,0,0,0,0,0,}\n45,Infantry,{,1000,-20,2,2,6,0,0,0,0,0,}\n");

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly Construction _construction;
    private readonly List<EventNews> _news = [];
    private readonly List<int> _warnings = [];
    private readonly List<int> _messages = [];

    /// <summary>An empty city with a road along row 10, where armies arrive at the end of it.</summary>
    public InvasionTests()
    {
        var file = SaveFile.Create();
        file.Mission = SaveFile.NoMission;
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        BitConverter.TryWriteBytes(file[75], (short)-100);
        BitConverter.TryWriteBytes(file[37], -100);
        for (int point = 0; point < 16; point++)
        {
            BitConverter.TryWriteBytes(file[75].AsSpan(744 + point * 2), (short)(point == 0 ? 38 : -1));
            BitConverter.TryWriteBytes(file[75].AsSpan(776 + point * 2), (short)(point == 0 ? 10 : -1));
        }
        BitConverter.TryWriteBytes(file[75].AsSpan(912), (short)39);
        BitConverter.TryWriteBytes(file[75].AsSpan(914), (short)10);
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
        _city.Funds = 30000;
        _city.Ratings.Kingdom = 50;
        _life = new CityLife(_city, Models, seed: 1);
        _life.Told      += _news.Add;
        _life.Warned    += _warnings.Add;
        _life.Announced += _messages.Add;
        _construction = new Construction(_city.Map, Models, _city);
        _construction.Settled += _life.Site.OnBuilt;
    }

    private int Plan(ArmyKind army, int amount, int months, EventTrigger trigger = EventTrigger.Once)
    {
        var each = _city.Events.Add(-1)!.Value;
        var record = _city.File[136].AsSpan(4 + each.Number * 124, 124);
        record.Clear();
        record[2] = (byte)EventKind.Invasion;
        record[3] = 1; // in the second month
        BitConverter.TryWriteBytes(record[4..], (short)army);
        BitConverter.TryWriteBytes(record[12..], (short)amount);
        foreach (int at in new[] { 6, 8, 10, 14, 16, 18, 22, 24, 26, 30, 32, 34 }) BitConverter.TryWriteBytes(record[at..], (short)-1);
        BitConverter.TryWriteBytes(record[36..], (short)-1);
        BitConverter.TryWriteBytes(record[40..], (int)trigger);
        BitConverter.TryWriteBytes(record[44..], (short)months);
        BitConverter.TryWriteBytes(record[52..], (short)-1);
        BitConverter.TryWriteBytes(record[56..], (short)2); // the best buildings
        return each.Number;
    }

    private Building Add(int type, int x, int y, int size)
    {
        var building = _city.BuildingStore.New()!.Value;
        building.Create(type, x, y, size, _city.Map);
        for (int i = 0; i < size * size; i++)
        {
            var at = (X: x + i % size, Y: y + i / size);
            _city.BuildingStore.SetAt(at.X, at.Y, building.Id);
            _city.Map.SetCell(at.X, at.Y, _city.Map.CellAt(at.X, at.Y) with { Terrain = Terrain.Building });
        }
        return building;
    }

    private void Pass(int steps)
    {
        for (int i = 0; i < steps; i++)
        {
            foreach (var each in _city.Buildings())
            {
                var building = each;
                (building.FireRisk, building.DamageRisk) = (0, 0);
            }
            _life.Advance();
        }
    }

    private Figure[] Enemies() => _city.Figures().Where(f => Fighters.IsEnemy(f.Type)).ToArray();

    /// <summary>A fort at (5, 20) with all its soldiers in it.</summary>
    private CompanyOrders Garrison(int fort, int soldier)
    {
        _construction.Preview(BuildTool.For(BuildingCatalog.Find(fort)!), (5, 20), (5, 20));
        Assert.Equal(BuildResult.Done, _construction.Commit());
        var company = _city.OwnCompanies().Last();
        for (int i = 0; i < Company.Most; i++)
        {
            var figure = _city.FigureStore.New()!.Value;
            var at     = (8 + i % 4, 19 + i / 4);
            (figure.Type, figure.Company, figure.IsAtRest, figure.Action) = (soldier, company.Id, true, (FigureAction)9);
            _city.FigureStore.Move(figure, at);
            figure.Fine     = (at.Item1 * Figure.CellLength, at.Item2 * Figure.CellLength);
            figure.Progress = Figure.CellLength;
        }
        Pass(2 * CityClock.StepsPerDay);
        return _life.Commands.CompanyAt(6, 21)!;
    }

    [Fact]
    public void ArmyIsAnnouncedAndThenArrives()
    {
        Plan(ArmyKind.Bedouin, 20, 7);

        Pass(StepsPerMonth);
        Assert.Equal(["bedouin_attacks_you_initial_announcement"], _news.Select(news => news.Text));
        Assert.Equal(7, _news[0].Facts.Months);
        Pass(6 * StepsPerMonth);
        Assert.Equal(["bedouin_attacks_you_6month_warning", "bedouin_attacks_you_1month_warning"], _news.Skip(1).Select(news => news.Text));
        Assert.Empty(Enemies());
        Assert.False(_life.IsUnderAttack);

        Pass(StepsPerMonth);
        Assert.Equal("bedouin_attacks_you_city_attacked_alert", _news[^1].Text);
        Assert.Equal([false, false, false, true], _news.Select(news => news.TellsAttack));
        Assert.Equal(16, Enemies().Length); // 80% on the normal level
        Assert.True(_life.IsUnderAttack);
        Assert.All(_city.AllCompanies(), company => Assert.False(company.IsOurs));
    }

    [Fact]
    public void ArmyTearsDownWhatItCameFor()
    {
        var best  = Add(29, 8, 11, 2);
        var other = Add(10, 14, 11, 1);
        Plan(ArmyKind.Bedouin, 10, 0);

        Pass(3 * StepsPerMonth);

        Assert.False(_city.Buildings().Any(b => b.Id == best.Id && b.Type == 29));
        Assert.Contains(Enumerable.Range(8, 2), x => (_city.Map.TerrainAt(x, 11) & Terrain.Rubble) != 0);
        _ = other;
    }

    private void PassUntilTheyCome()
    {
        for (int day = 0; day < 3 * CityClock.DaysPerMonth && Enemies().Length == 0; day++) Pass(CityClock.StepsPerDay);
        Assert.NotEmpty(Enemies());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // the time that is left is kept with the game
    public void AnArmyWaitsWhereItCameInBeforeItAttacks(bool isLoaded)
    {
        Add(29, 8, 11, 2);
        Plan(ArmyKind.Bedouin, 10, 0);
        PassUntilTheyCome();

        const int near = 12;
        for (int day = 0; day < CityClock.DaysPerMonth - 2; day++)
        {
            Pass(CityClock.StepsPerDay);
            Assert.All(Enemies(), enemy => Assert.True(Combat.Distance(enemy.At, (38, 10)) <= near, $"day {day}: {enemy.At}"));
        }

        if (isLoaded)
        {
            using var saved = new MemoryStream();
            _city.File.Write(saved);
            saved.Position = 0;
            var city = SavedCity.From(SaveFile.Read(saved)!)!;
            Assert.NotEmpty(city.AllCompanies());
            Assert.All(city.AllCompanies(), company => Assert.InRange(company.Age, CityClock.DaysPerMonth, 32));
            return;
        }
        Pass(CityClock.DaysPerMonth * CityClock.StepsPerDay);
        Assert.Contains(Enemies(), enemy => Combat.Distance(enemy.At, (38, 10)) > near);
    }

    [Fact]
    public void AnArmyThatWaitsGoesAfterThoseWhoShootAtIt()
    {
        Garrison(Forts.Infantry, Army.Infantryman);
        Plan(ArmyKind.Bedouin, 10, 0);
        PassUntilTheyCome();
        Pass(2 * CityClock.StepsPerDay);
        var own   = _city.OwnCompanies().Single();
        var enemy = _city.AllCompanies().First(company => !company.IsOurs);
        Assert.NotEqual(own.Post, enemy.Goal);

        (enemy.MissileAlert, enemy.ShotBy) = (6, own.Id);
        Pass(CityClock.StepsPerDay);

        Assert.Equal(own.Post, enemy.Goal);
    }

    [Fact]
    public void ArmyWithNothingToDoLeaves()
    {
        Plan(ArmyKind.Bedouin, 10, 0);

        Pass(StepsPerMonth + 10);
        Assert.NotEmpty(Enemies());
        Pass(4 * StepsPerMonth);

        Assert.Empty(Enemies());
        Assert.False(_life.IsUnderAttack);
        Assert.Empty(_city.AllCompanies());
    }

    [Theory]
    [InlineData(Forts.Infantry, Army.Infantryman)]
    [InlineData(Forts.Archers, Army.Archer)]
    public void CompanyDefendsTheCity(int fort, int soldier)
    {
        Add(29, 8, 11, 2);
        var company = Garrison(fort, soldier);
        Assert.Equal(Company.Most, company.Count);
        Plan(ArmyKind.Bedouin, 6, 0);
        company.Form(Formation.Nearby);
        Assert.True(company.Send(14, 14));

        Pass(3 * StepsPerMonth);

        Assert.Empty(Enemies());
        Assert.Contains(_city.Buildings(), b => b.Type == 29);
        Assert.True(company.Exists);
        Assert.True(company.Experience > 0);
        Assert.True(company.Count > 0);
    }

    [Theory]
    [InlineData(Forts.Infantry, Army.Infantryman, Formation.Nearby)]
    [InlineData(Forts.Infantry, Army.Infantryman, Formation.MopUp)]
    [InlineData(Forts.Charioteers, Army.Charioteer, Formation.MopUp)]
    public void ThoseWhoFightSpreadOverTheirEnemies(int fort, int soldier, Formation order)
    {
        Add(29, 8, 11, 2);
        var company = Garrison(fort, soldier);
        Plan(ArmyKind.Bedouin, 50, 0);
        company.Form(order);
        Assert.True(company.Send(18, 14));

        var (spread, fights) = (0.0, 0);
        for (int i = 0; i < 3 * StepsPerMonth; i++)
        {
            Pass(1);
            var people = _city.Figures().Where(f => !f.IsHidden && f.Action != Combat.Dying && (Army.IsSoldier(f.Type) || Fighters.IsEnemy(f.Type))).ToArray();
            foreach (var chasers in people.Where(f => f.Quarry != 0 && f.Type != Army.Charioteer).GroupBy(f => f.Quarry)) Assert.InRange(chasers.Count(), 1, 2);
            var ours = people.Where(f => Army.IsSoldier(f.Type)).ToArray();
            if (ours.Length < 4 || !ours.Any(f => f.Action == Combat.Fighting)) continue;
            spread += (double)ours.Select(f => f.At).Distinct().Count() / ours.Length;
            fights++;
        }

        Assert.True(fights > 0);
        Assert.InRange(spread / fights, 0.5, 1); // it was 0.29 when all of them went after the same one
    }

    [Theory]
    [InlineData(4, 9)]  // around it
    [InlineData(14, 5)] // through it
    public void AnArmyGoesThroughABuildingOnlyIfTheWayAroundIsLong(int length, int steps)
    {
        // A wall of buildings along column 20, from row 20 on each side.
        bool IsBuilding(int x, int y) => x == 20 && Math.Abs(y - 20) <= length;
        var way = Paths.FindCheapest(_city.Map, (18, 20), (23, 20), (x, y) => IsBuilding(x, y) ? 11 : 1);
        Assert.NotNull(way);
        var at     = (X: 18, Y: 20);
        bool isThrough = false;
        foreach (byte side in way)
        {
            at = (at.X + Paths.Directions[side].X, at.Y + Paths.Directions[side].Y);
            isThrough |= IsBuilding(at.X, at.Y);
        }
        Assert.Equal((23, 20), at);
        Assert.Equal(length > 10, isThrough);
        Assert.InRange(way.Length, 5, steps + 5);
    }

    [Fact]
    public void OnlyChariotsChargeAndThenTheyRest()
    {
        var archers = Garrison(Forts.Archers, Army.Archer);
        archers.Form(Formation.LooseRow);
        archers.Form(Formation.Charge);
        Assert.Equal(Formation.LooseRow, archers.Order);
        Assert.DoesNotContain(Formation.Charge, archers.Orders);
    }

    [Fact]
    public void ChariotsThatChargeArriveBeforeAndGoOnAgainstWhoIsNear()
    {
        var company = Garrison(Forts.Charioteers, Army.Charioteer);
        company.Form(Formation.Column);
        int usual = StepsTo(29, 21);
        Assert.True(company.Recall());
        Pass(3 * StepsPerMonth);

        company.Form(Formation.Charge);
        Assert.Equal(Formation.Charge, company.Order);
        Assert.InRange(StepsTo(29, 21), 1, usual - 1);
        Assert.Equal(Formation.Nearby, company.Order);

        company.Form(Formation.Charge);
        Assert.Equal(Formation.Nearby, company.Order); // the horses rest
        Pass(200);
        Assert.True(company.CanTake(Formation.Charge));

        // Until the first one gets there.
        int StepsTo(int x, int y)
        {
            Assert.True(company.Send(x, y));
            for (int steps = 1; steps < 2000; steps++)
            {
                Pass(1);
                if (_city.Figures().Any(figure => figure.Type == Army.Charioteer && figure.Action == (FigureAction)12)) return steps;
            }
            return 2000;
        }
    }

    [Fact]
    public void ALineOfInfantryIsStrongAgainstWhoComesFromItsFront()
    {
        var company = Garrison(Forts.Infantry, Army.Infantryman);
        company.Form(Formation.Row);
        Assert.True(company.Send(22, 12));
        Pass(StepsPerMonth / 2);
        var record = _city.OwnCompanies().Single();
        Assert.True(record.IsStill);
        Assert.Equal(2, record.Front); // it went east
        record.Experience = 100; // it does not help against blows

        Plan(ArmyKind.Bedouin, 2, 0);
        Pass(3 * StepsPerMonth);

        Assert.Empty(Enemies());
        var hurt = _city.Figures().Where(f => f.Type == Army.Infantryman && f.Damage > 0).ToArray();
        Assert.NotEmpty(hurt);
        Assert.All(hurt, f => Assert.Equal(0, f.Damage % 8)); // 12 against an armor of 2, and 4 more in line
    }

    [Fact]
    public void ACompanyThatLosesHeartRunsBackToItsFort()
    {
        var company = Garrison(Forts.Archers, Army.Archer);
        Assert.True(company.Send(14, 14));
        Pass(CityClock.StepsPerDay);
        var record = _city.OwnCompanies().Single();
        record.Morale = 20;
        Pass(4 * CityClock.StepsPerDay);

        Assert.True(record.IsFleeing);
        Assert.True(company.IsHome);
        Assert.False(company.Send(14, 14));
        Pass(5 * StepsPerMonth);
        Assert.False(record.IsFleeing);
        Assert.True(company.Send(14, 14));
    }

    [Theory]
    [InlineData(Fighters.Bedouin, 80)]
    [InlineData(Fighters.ForeignInfantryman, 70)]
    [InlineData(Fighters.EgyptianArcher, 70)]
    public void EachArmyHasItsHighestMorale(int type, int most)
    {
        var company = _city.NewCompany(Company.FirstEnemy)!.Value;
        company.Attack(type, (38, 10), 6, 0, 0, 1, 0);
        Assert.Equal(100, company.Morale);
        company.Morale -= 5;
        Assert.Equal(most, company.Morale);
    }

    [Fact]
    public void SoldiersGoWhereTheyAreSentAndComeBack()
    {
        var company = Garrison(Forts.Infantry, Army.Infantryman);
        company.Form(Formation.Row);

        Assert.True(company.Send(25, 25));
        Assert.False(company.IsHome);
        Pass(StepsPerMonth);
        var soldiers = _city.Figures().Where(f => f.Type == Army.Infantryman).ToArray();
        Assert.Equal(Company.Most, soldiers.Select(f => f.At).Distinct().Count());
        Assert.All(soldiers, f => Assert.True(f.At is { X: 25 or 26, Y: >= 21 and <= 28 }));
        Assert.Equal((25, 25), _city.Figures().Single(f => f.Type == Army.Standard).At);

        Assert.True(company.Recall());
        Pass(StepsPerMonth);
        Assert.True(company.IsHome);
        Assert.All(_city.Figures().Where(f => f.Type == Army.Infantryman), f => Assert.True(f.At is { X: >= 8 and < 12, Y: >= 19 and < 23 }));
    }

    [Fact]
    public void CompanyDoesNotGoWhereThereIsNoWay()
    {
        var company = Garrison(Forts.Infantry, Army.Infantryman);
        for (int x = 0; x < Size; x++) _city.Map.SetCell(x, 30, _city.Map.CellAt(x, 30) with { Terrain = Terrain.Water });

        Assert.False(company.Send(20, 35));

        Assert.Contains(211, _warnings);
        Assert.True(company.IsHome);
    }

    [Fact]
    public void PharaohSendsHisArmyWhenTheKingdomHasNoRespectLeft()
    {
        int number = Plan(ArmyKind.Egyptian, 10, 12, EventTrigger.KingdomFavor);

        Pass(StepsPerMonth);
        Assert.Empty(_news);
        _city.Ratings.Kingdom = 0;
        Pass(StepsPerMonth);
        Assert.Equal("eg_city_attacks_you_initial_announcement", Assert.Single(_news).Text);
        Assert.Equal("eg_city_attacks_you_because_of_low_favor", _news[0].Reason);
        Assert.True((_city.Events[number].Trigger & EventTrigger.Spent) != 0);

        _city.Ratings.Kingdom = 40;
        Pass(StepsPerMonth);
        Assert.Contains(120, _messages);
        Pass(13 * StepsPerMonth);
        Assert.Empty(Enemies());
    }

    [Fact]
    public void ReadsTheNumbersOfTheFighters()
    {
        var models = FigureModels.Parse("11,archer,{,2,80,4,0,1,5,10,100,6,0,0,}\nALL ENEMIES\n11,Hittite Archers,Missile,{,3,90,3,0,0,4,14,80,9,20,0,0,0,0,}\n");

        Assert.Equal(new FigureModel(FigureSide.Soldier, 80, 4, 0, 1, 5, 10, 100, 12, 0), models[Army.Archer]);
        Assert.Equal(new FigureModel(FigureSide.Enemy, 90, 3, 0, 0, 4, 14, 80, 18, 20), models.For(Fighters.ForeignArcher, 2));
    }
}
