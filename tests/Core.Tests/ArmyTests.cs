using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class ArmyTests
{
    private const int Size = 40, Road = 1022, Sand = 321, Academy = 94;
    private const int StepsPerMonth = CityClock.StepsPerDay * CityClock.DaysPerMonth;

    private static readonly BuildingModels Models = BuildingModels.Parse(
        "44,Archers,{,1000,-20,2,2,6,0,0,0,0,0,}\n45,Infantry,{,1000,-20,2,2,6,0,0,0,0,0,}\n40,Charioteers,{,1000,-20,2,2,6,0,0,0,0,0,}\n"
        + "95,Recruiter,{,150,-6,1,1,3,10,20,5,0,0,}\n94,Academy,{,1000,-3,1,1,3,20,20,5,0,0,}\n112,Bowyer,{,120,-3,1,1,3,12,20,0,0,0,}\n"
        + "217,Copper Mine,{,150,-12,2,2,6,10,0,10,0,0,}\n162,Gemstone Mine,{,400,-12,2,2,6,8,0,10,0,0,}\n113,Jeweler,{,90,-2,1,1,2,12,20,0,0,0,}\n");

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly Construction _construction;
    private readonly List<int> _warnings = [];

    /// <summary>An empty city with a road along row 10.</summary>
    public ArmyTests()
    {
        var file = SaveFile.Create();
        file.Mission = SaveFile.NoMission;
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        BitConverter.TryWriteBytes(file[75], (short)-100);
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
        _city.Funds = 30000;
        _life = new CityLife(_city, Models, seed: 1);
        _life.Warned += _warnings.Add;
        _construction = new Construction(_city.Map, Models, _city) { Rules = new TestRules { HasAllForts = () => _life.Site.HasAllForts } };
        _construction.Settled += _life.Site.OnBuilt;
    }

    private BuildResult Build(int fort, int x, int y)
    {
        _construction.Preview(BuildTool.For(BuildingCatalog.Find(fort)!), (x, y), (x, y));
        return _construction.Commit();
    }

    private Building Add(int type, int x, int size, int workers)
    {
        var building = _city.BuildingStore.New()!.Value;
        building.Create(type, x, 11, size, _city.Map);
        for (int i = 0; i < size * size; i++)
        {
            var at = (X: x + i % size, Y: 11 + i / size);
            _city.BuildingStore.SetAt(at.X, at.Y, building.Id);
            _city.Map.SetCell(at.X, at.Y, _city.Map.CellAt(at.X, at.Y) with { Terrain = Terrain.Building });
        }
        (building.Road, building.EntryDistance, building.Workers) = ((x, 10), 1, workers);
        return building;
    }

    /// <summary>Time passes, with the same workers in the buildings, since nobody lives here, and without fires.</summary>
    private void Pass(int steps, params (Building Building, int Workers)[] staff)
    {
        for (int i = 0; i < steps; i++)
        {
            foreach (var (each, workers) in staff)
            {
                var building = each;
                (building.Workers, building.EntryDistance, building.Road) = (workers, 1, (building.X, 10));
                (building.FireRisk, building.DamageRisk) = (0, 0);
            }
            _life.Advance();
        }
    }

    private Figure[] Soldiers() => _city.Figures().Where(f => Army.IsSoldier(f.Type)).ToArray();

    [Fact]
    public void FortComesWithItsGroundAndItsCompany()
    {
        Assert.Equal(BuildResult.Done, Build(Forts.Archers, 5, 20));

        var fort    = Assert.Single(_city.Buildings(), b => b.Type == Forts.Fort);
        var ground  = Assert.Single(_city.Buildings(), b => b.Type == Forts.Ground);
        var company = Assert.Single(_city.OwnCompanies());
        Assert.Equal((5, 20, 3), (fort.X, fort.Y, fort.Size));
        Assert.Equal((8, 19, 4), (ground.X, ground.Y, ground.Size));
        Assert.Equal((ground.Id, fort.Id), (fort.Next, ground.Previous));
        Assert.Equal((Army.Archer, fort.Id, (8, 19)), (company.SoldierType, company.Fort, company.Home));
        Assert.Equal(ground.Id, _city.BuildingAt(11, 22));
        Assert.Equal(Army.Standard, _city.Figure(company.Standard).Type);
        Assert.Equal((13304, 13276), (_city.Figure(company.Standard).Image, _city.Figure(company.Standard).CartImage)); // half the morale, archers
        Assert.Equal(29000, _city.Funds);
        Assert.Equal([40], _warnings); // nobody to train the soldiers
        Assert.Equal([1, 0, 0, 0], _city.File[26]);
    }

    [Fact]
    public void TheBestSoldiersOfTheMissionBeforeComeBackToANewFort()
    {
        BitConverter.TryWriteBytes(_city.File[75].AsSpan(908), (short)2); // where people come in
        BitConverter.TryWriteBytes(_city.File[75].AsSpan(910), (short)10);
        foreach (int flag in new[] { 6, 37, 38, 39 }) _city.File[75][1032 + flag * 2] = 1; // work camps and the forts
        var city = SavedCity.From(_city.File)!;
        city.Await([new Veterans(Army.Infantryman, 4, 30, 7), new Veterans(Army.Archer, 0, 60, 16), new Veterans(Army.Charioteer, 7, 100, 1)]);
        Assert.True(city.HasNewVeterans);
        Assert.Equal([new Veterans(Army.Infantryman, 4, 30, 7), new Veterans(Army.Archer, 0, 60, 16), new Veterans(Army.Charioteer, 7, 100, 1)], city.Veterans.All);

        // They go on waiting in a saved game.
        string path = Path.GetTempFileName();
        city.Save(path);
        city = SavedCity.Load(path)!;
        File.Delete(path);
        city.Await([.. city.Veterans.All]);
        var life = new CityLife(city, Models, seed: 1);
        var news = new List<string>();
        life.Told += each => news.Add(each.Reason);
        var construction = new Construction(city.Map, Models, city);
        construction.Settled += life.Site.OnBuilt;
        void Put(BuildTool tool, int x, int y)
        {
            construction.Preview(tool, (x, y), (x, y));
            Assert.Equal(BuildResult.Done, construction.Commit());
        }

        life.Advance();
        life.Advance();
        Assert.Equal(["troopcarryover_all_three"], news);

        var archers = BuildTool.For(BuildingCatalog.Find(Forts.Archers)!);
        Put(archers, 5, 20);
        var company = city.OwnCompanies().Single();
        Assert.Equal((0, 60, 16, Army.Archer), (company.Name, company.Experience, company.Count, company.SoldierType));
        for (int i = 0; i < StepsPerMonth * 2; i++) life.Advance();
        var soldiers = city.Figures().Where(f => f.Type == Army.Archer).ToArray();
        Assert.Equal(16, soldiers.Length);
        Assert.All(soldiers, soldier => Assert.True(soldier.At is { X: >= 8 and < 12, Y: >= 19 and < 23 }));

        // Only the first fort of a kind has them, unless it is gone.
        Put(archers, 25, 20);
        Assert.Equal([1, 16], city.OwnCompanies().Select(each => Math.Max(1, each.Count)).Order());
        Assert.Equal([0, 1], city.OwnCompanies().Select(each => each.Name).Order()); // the others wait with theirs
        Put(BuildTool.Clear, 5, 20);
        Assert.NotNull(city.Veterans[Army.Archer]);
        Assert.Empty(city.Figures().Where(f => f.Type == Army.Archer));
    }

    [Theory]
    [InlineData(Forts.Infantry, Formation.Column, OrderPointer.Column, OrderPointer.Sword)]
    [InlineData(Forts.Archers, Formation.Nearby, OrderPointer.Nearby, OrderPointer.Bow)]
    [InlineData(Forts.Archers, Formation.MopUp, OrderPointer.March, OrderPointer.Bow)]
    [InlineData(Forts.Charioteers, Formation.LooseRow, OrderPointer.LooseRow, OrderPointer.Bow)]
    [InlineData(Forts.Charioteers, Formation.Charge, OrderPointer.Chariot, OrderPointer.Chariot)]
    public void ThePointerShowsHowTheCompanyWillStandOrItsWeapon(int fort, Formation formation, OrderPointer overGround, OrderPointer overEnemy)
    {
        Build(fort, 5, 20);
        var record = _city.OwnCompanies().Single();
        record.Formation = formation;
        var company = _life.Records.Companies.Single();
        Assert.Equal(overGround, _life.View.PointerFor(company, 30, 30));
        var enemy = _city.FigureStore.New()!.Value;
        enemy.Type = Fighters.Bedouin;
        _city.FigureStore.Move(enemy, (30, 30));
        Assert.Equal(overEnemy, _life.View.PointerFor(company, 30, 30));
    }

    [Fact]
    public void AClickOnItsFortCallsTheCompanyBackAndItMayReturnToWhereItWas()
    {
        Add(BuildingCatalog.Recruiter, 20, 3, 10);
        Build(Forts.Archers, 5, 20);
        var record = _city.OwnCompanies().Single();
        record.Enlist(_city.FigureStore.New()!.Value, 1);
        record.Morale = 100;
        var company = _life.Records.Companies.Single();
        Assert.False(company.CanGoBack);
        Assert.True(company.Send(30, 30));
        Assert.False(company.CanGoBack);
        Assert.True(company.Send(6, 21)); // the fort
        Assert.True(company.IsHome && company.CanGoBack);
        Assert.False(company.Send(9, 20)); // its ground: it is there
        Assert.True(company.GoBack());
        Assert.Equal((30, 30), company.Place);
        Assert.False(company.GoBack());
    }

    [Fact]
    public void TheMostExperiencedCompanyOfEachKindGoesOn()
    {
        foreach (var (name, type, experience, count) in new[] { (0, Army.Archer, 10, 3), (1, Army.Archer, 40, 2), (2, Army.Archer, 40, 5), (3, Army.Infantryman, 5, 0) })
        {
            var company = _city.NewCompany()!.Value;
            company.Create(name, type, 0, (5, 5));
            company.Experience = experience;
            for (int i = 0; i < count; i++) company.Enlist(_city.FigureStore.New()!.Value, 1);
        }
        Assert.Equal([new Veterans(Army.Archer, 2, 40, 5)], Veterans.Of(_city.OwnCompanies()));
    }

    [Fact]
    public void RecruiterFillsTheFortWithArchers()
    {
        var recruiter = Add(BuildingCatalog.Recruiter, 20, 3, 10);
        Build(Forts.Archers, 5, 20);

        Pass(13 * StepsPerMonth, (recruiter, 10));

        var soldiers = Soldiers();
        Assert.Equal(Company.Most, soldiers.Length);
        Assert.All(soldiers, soldier => Assert.Equal(Army.Archer, soldier.Type));
        Assert.Equal(Company.Most, soldiers.Select(soldier => soldier.At).Distinct().Count());
        Assert.All(soldiers, soldier => Assert.True(soldier.At is { X: >= 8 and < 12, Y: >= 19 and < 23 }));
        var company = _city.OwnCompanies().Single();
        Assert.Equal((Company.Most, Recruit.None, 0), (company.Count, company.Wanted, company.Experience));
    }

    [Theory]
    [InlineData(10, 1)]
    [InlineData(4, 0)]
    [InlineData(0, 0)]
    public void FewerWorkersTrainMoreSlowly(int workers, int trained)
    {
        var recruiter = Add(BuildingCatalog.Recruiter, 20, 3, workers);
        Build(Forts.Archers, 5, 20);

        Pass(12 * CityClock.StepsPerDay, (recruiter, workers));

        Assert.Equal(trained, Soldiers().Length);
    }

    [Fact]
    public void EachInfantrymanTakesALoadOfWeapons()
    {
        var recruiter = Add(BuildingCatalog.Recruiter, 20, 3, 10);
        recruiter.Goods = 200;
        Build(Forts.Infantry, 5, 20);

        Pass(4 * StepsPerMonth, (recruiter, 10));

        Assert.Equal(2, Soldiers().Length);
        Assert.Equal(0, recruiter.Goods);
        Assert.Equal(2, _city.OwnCompanies().Single().Count);
    }

    [Fact]
    public void WeaponsmithSuppliesTheRecruiter()
    {
        var recruiter = Add(BuildingCatalog.Recruiter, 20, 3, 0);
        var smith     = Add(BuildingCatalog.Weaponsmith, 30, 2, 12);
        smith.Goods   = 100;

        Pass(3 * StepsPerMonth, (recruiter, 0), (smith, 12));

        Assert.Equal((100, 0), (recruiter.Goods, smith.Goods));
    }

    [Theory]
    [InlineData(BuildingCatalog.CopperMine, 10, BuildingCatalog.Weaponsmith, 12)]
    [InlineData(BuildingCatalog.GemMine, 8, BuildingCatalog.Jeweler, 12)]
    public void MineSuppliesItsWorkshop(int mineType, int miners, int shopType, int workers)
    {
        var mine = Add(mineType, 20, 2, miners);
        var shop = Add(shopType, 30, 2, 0);

        Pass(2 * StepsPerMonth, (mine, miners), (shop, 0));

        Assert.Equal(100, shop.Goods);
        Pass(3 * StepsPerMonth, (mine, 0), (shop, workers));
        Assert.Equal(0, shop.Goods);
        Assert.Equal(400, shop.Progress + 400 * (shop.Walker != 0 ? 1 : 0));
    }

    [Fact]
    public void SoldiersLearnInTheAcademyOnTheWay()
    {
        var recruiter = Add(BuildingCatalog.Recruiter, 20, 3, 10);
        var academy   = Add(Academy, 30, 4, 20);
        Build(Forts.Archers, 5, 20);

        Pass(3 * StepsPerMonth, (recruiter, 10), (academy, 20));

        Assert.NotEmpty(Soldiers());
        Assert.Equal(25, _city.OwnCompanies().Single().Experience);
        Assert.Contains(Soldiers(), soldier => soldier.At is { X: >= 8 and < 12, Y: >= 19 and < 23 });
    }

    [Theory]
    [InlineData(6, 21)]
    [InlineData(10, 21)]
    public void ClearingAnyPartRemovesTheFortAndItsSoldiers(int x, int y)
    {
        var recruiter = Add(BuildingCatalog.Recruiter, 20, 3, 10);
        Build(Forts.Archers, 5, 20);
        Pass(2 * StepsPerMonth, (recruiter, 10));
        Assert.NotEmpty(Soldiers());

        _construction.Preview(BuildTool.Clear, (x, y), (x, y));
        _construction.Commit();

        Assert.Empty(Soldiers());
        Assert.Empty(_city.OwnCompanies());
        Assert.DoesNotContain(_city.Buildings(), b => b.Type is Forts.Fort or Forts.Ground);
        Assert.DoesNotContain(_city.Figures(), f => f.Type == Army.Standard);
        Assert.Equal(0, _city.BuildingAt(5, 20) + _city.BuildingAt(11, 22));
        Assert.True(_construction.IsFree(BuildTool.Road, 10, 21));
    }

    [Fact]
    public void ACityHasSixFortsAtMost()
    {
        for (int i = 0; i < Forts.Most; i++) Assert.Equal(BuildResult.Done, Build(Forts.Archers, 1 + 8 * (i % 4), 20 + 6 * (i / 4)));

        Assert.Equal(BuildResult.TooManyForts, Build(Forts.Archers, 1, 32));
        Assert.Equal(Forts.Most, _city.OwnCompanies().Select(company => company.Name).Distinct().Count());
        _construction.Undo();
        Assert.Equal(Forts.Most - 1, _city.OwnCompanies().Count());
    }

    // ---- Battles far away

    /// <summary>A fort with 16 archers, and a request for troops that starts next month and has a battle some months later.</summary>
    private ScenarioEvent AskForTroops(int amount, int months, int monthsOfWay = 1)
    {
        var recruiter = Add(BuildingCatalog.Recruiter, 20, 3, 10);
        Build(Forts.Archers, 5, 20);
        Pass(13 * StepsPerMonth, (recruiter, 10));
        Assert.Equal(Company.Most, Soldiers().Length);

        return KingdomCalls.Add(_city, amount, months, monthsOfWay);
    }

    [Theory]
    [InlineData(1, 15)]  // almost all the strength was left over
    [InlineData(8, 14)]  // half
    [InlineData(16, 5)]  // just enough
    public void ChosenCompaniesFightFarAwayAndComeBack(int asked, int survivors)
    {
        var news     = new List<string>();
        var messages = new List<int>();
        _life.Told      += each => news.Add(each.Text);
        _life.Announced += messages.Add;
        var request = AskForTroops(asked, months: 4);
        Assert.False(_life.Commands.SendTroops());

        Pass(StepsPerMonth);
        Assert.Contains("egyptian_city_attacked_initial_announcement_C", news);
        Assert.Equal(request.Number, Assert.Single(_life.Records.Battles).Number);
        Assert.Equal(3, _life.Records.MonthsToLeave(request)); // of the four, one is of the way
        Assert.False(_life.Commands.SendTroops()); // nobody was chosen

        var company = Assert.Single(_life.Records.Companies);
        company.IsChosen = true;
        Assert.True(_life.Commands.SendTroops());
        Assert.True(company.IsAway);
        Assert.False(company.Send(20, 20));

        Pass(2 * StepsPerMonth);
        Assert.All(Soldiers(), soldier => Assert.True(soldier.IsHidden));
        Assert.Equal(TroopState.Away, request.Troops);

        Pass(2 * StepsPerMonth);
        Assert.Equal(TroopState.Winners, request.Troops);
        Assert.Equal(survivors, Soldiers().Length);

        Pass(2 * StepsPerMonth);
        Assert.Equal(TroopState.Over, request.Troops);
        Assert.Contains(287, messages);
        Assert.False(company.IsAway);
        Assert.All(Soldiers(), soldier => Assert.True(!soldier.IsHidden && soldier.At is { X: >= 8 and < 12, Y: >= 19 and < 23 }));
        Assert.Empty(_life.Records.Battles);
    }

    [Fact]
    public void SendingTheTroopsTellsNothing()
    {
        AskForTroops(8, months: 4);
        Pass(StepsPerMonth);
        var told = CityNewsTests.Listen(_life);
        Assert.False(_life.Commands.SendTroops()); // nobody was chosen
        Assert.Single(_life.Records.Companies).IsChosen = true;
        Assert.True(_life.Commands.SendTroops());
        Assert.Empty(told);
    }

    [Fact]
    public void TooFewSoldiersDie()
    {
        var request = AskForTroops(40, months: 3);
        Pass(StepsPerMonth);
        var company = Assert.Single(_life.Records.Companies);
        company.IsChosen = true;
        Assert.True(_life.Commands.SendTroops());

        Pass(3 * StepsPerMonth);

        Assert.Equal(TroopState.Over, request.Troops);
        Assert.Empty(Soldiers());
        Assert.Equal((false, false, 0), (company.IsAway, company.IsChosen, company.Count));
    }

    [Fact]
    public void SethGivesTheVictory()
    {
        var request = AskForTroops(40, months: 3);
        Pass(StepsPerMonth);
        Assert.Single(_life.Records.Companies).IsChosen = true;
        Assert.True(_life.Commands.SendTroops());
        _city.Gods.SetMonthsOf(DivineEffect.ProtectsSoldiers, 10);

        Pass(3 * StepsPerMonth);

        Assert.Equal(TroopState.Winners, request.Troops);
        Assert.Equal((Company.Most, 0), (Soldiers().Length, _city.Gods.MonthsOf(DivineEffect.ProtectsSoldiers)));
    }

    [Fact]
    public void ThoseWhoLeaveTooLateTurnBack()
    {
        var messages = new List<int>();
        _life.Announced += messages.Add;
        var request = AskForTroops(1, months: 8, monthsOfWay: 6);
        Pass(6 * StepsPerMonth);
        Assert.Single(_life.Records.Companies).IsChosen = true;
        Assert.True(_life.Commands.SendTroops());

        Pass(4 * StepsPerMonth);
        Assert.Equal(TroopState.Latecomers, request.Troops);
        Pass(4 * StepsPerMonth);

        Assert.Equal(TroopState.Over, request.Troops);
        Assert.Contains(288, messages);
        Assert.Equal(Company.Most, Soldiers().Length);
    }

    [Fact]
    public void IgnoredBattleIsRemindedTwiceAndRefused()
    {
        var news = new List<string>();
        _life.Told += each => news.Add(each.Text);
        var request = AskForTroops(1, months: 5);

        Pass(7 * StepsPerMonth);

        Assert.Equal(["egyptian_city_attacked_initial_announcement_C", "egyptian_city_attacked_first_reminder_C", "egyptian_city_attacked_last_reminder_C"], news);
        Assert.Equal((TroopState.Over, false), (request.Troops, request.IsActive));
    }
}
