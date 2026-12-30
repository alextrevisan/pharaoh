using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class WallsTests
{
    private const int Size = 40, Road = 1022, Sand = 321;
    private const int StepsPerMonth = SavedCity.StepsPerDay * SavedCity.DaysPerMonth;

    private static readonly BuildingModels Models = BuildingModels.Parse(
        "169,Wall,{,35,0,0,0,0,0,0,0,0,0,}\n173,Tower,{,350,-6,1,1,6,6,0,0,0,0,}\n202,Gatehouse,{,400,-4,1,1,4,0,0,0,0,0,}\n"
        + "95,Recruiter,{,150,-6,1,1,3,10,0,0,0,0,}\n");

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly Construction _construction;
    private CityMap Map => _city.Map;

    /// <summary>An empty city with a road along row 10.</summary>
    public WallsTests()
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
        _construction = new Construction(Map, Models, _city) { Rules = new TestRules { IsOccupied = _life.Site.IsOccupied } };
        _construction.Settled += _life.Site.OnBuilt;
    }

    private BuildResult Build(int type, (int X, int Y) from, (int X, int Y) to, bool isTurned = false)
    {
        var tool = BuildTool.For(BuildingCatalog.Find(type)!);
        _construction.Preview(isTurned ? tool.Turned() : tool, from, to);
        return _construction.Commit();
    }

    private void Clear(int x, int y)
    {
        _construction.Preview(BuildTool.Clear, (x, y), (x, y));
        _construction.Commit();
    }

    private int Image(int x, int y) => Map.ImageAt(x, y)!.Value.Index;
    private bool Has(int x, int y, Terrain what) => (Map.TerrainAt(x, y) & what) == what;
    private Figure[] Guards() => _city.Figures().Where(f => f.Type == Sentries.Sentry).ToArray();

    private Building AddRecruiter(int x)
    {
        var building = _city.NewBuilding()!.Value;
        building.Create(BuildingCatalog.Recruiter, x, 7, 3, Map);
        foreach (var at in CityScene.SquareFrom(building))
        {
            _city.SetBuildingAt(at.X, at.Y, building.Id);
            Map.SetCell(at.X, at.Y, Map.CellAt(at.X, at.Y) with { Terrain = Terrain.Building });
        }
        return building;
    }

    /// <summary>Time passes, and those buildings always have all their workers.</summary>
    private void Pass(int steps, params Building[] staffed)
    {
        for (int i = 0; i < steps; i++)
        {
            foreach (var each in staffed)
            {
                var building = each;
                (building.Workers, building.EntryDistance, building.Road) = (Models[building.Type].Employees, 1, (building.X, 10));
                (building.FireRisk, building.DamageRisk) = (0, 0);
            }
            _life.Advance();
        }
    }

    [Fact]
    public void WallsAreStripsOfTwoCellsAtMost()
    {
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.Wall, (5, 20), (12, 26)));

        Assert.Equal(30000 - 8 * 2 * 35, _city.Funds);
        Assert.True(Has(5, 20, Terrain.Wall) && Has(12, 21, Terrain.Wall));
        Assert.False(Has(5, 22, Terrain.Wall));
        Assert.DoesNotContain(_city.Buildings(), b => b.InUse);
    }

    [Fact]
    public void WallsLookAtTheirNeighbors()
    {
        Build(BuildingCatalog.Wall, (5, 20), (5, 20));
        Assert.Equal(2367, Image(5, 20));

        Build(BuildingCatalog.Wall, (6, 20), (6, 20));
        Assert.Equal((2346, 2356), (Image(5, 20), Image(6, 20)));

        Clear(6, 20);
        Assert.Equal(2367, Image(5, 20));
        Assert.False(Has(6, 20, Terrain.Wall));

    }

    [Fact]
    public void PeopleGoAroundWallsAndThroughGatehouses()
    {
        Build(BuildingCatalog.Wall, (0, 20), (19, 20));
        Build(BuildingCatalog.Wall, (25, 20), (39, 20));
        Assert.NotNull(Paths.Find(Map, (10, 15), (10, 30)));

        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.Gatehouse, (20, 20), (20, 20), isTurned: true));
        var path = Paths.Find(Map, (10, 15), (10, 30));
        Assert.NotNull(path);
        Clear(21, 20);
        Build(BuildingCatalog.Wall, (20, 20), (24, 20));
        Assert.Null(Paths.Find(Map, (10, 15), (10, 30)));
    }

    [Theory]
    [InlineData(false, 11, 8, 2337, 2335)]
    [InlineData(true, 8, 11, 2336, 2334)]
    public void GatehouseIsTwoTowersAndAPassage(bool isTurned, int x, int y, int back, int front)
    {
        _construction.Patron = 1;
        if (isTurned) (x, y) = (8, 20);
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.Gatehouse, (x, y), (x, y), isTurned));

        var gate = Assert.Single(_city.Buildings(), b => b.Type == BuildingCatalog.Gatehouse);
        Assert.Equal((x, y, isTurned ? 1 : 0), (gate.X, gate.Y, gate.Side));
        var (first, second) = isTurned ? ((x + 2, y), (x + 2, y + 1)) : ((x, y + 2), (x + 1, y + 2));
        Assert.Equal((back, front), (Image(first.Item1, first.Item2), Image(second.Item1, second.Item2)));
        Assert.True(Has(first.Item1, first.Item2, Terrain.Building | Terrain.Gate | Terrain.Road));
        Assert.Equal(isTurned ? 2324 : 2325, Image(x, y));
        Assert.Equal(10, CityScene.SquareFrom(gate).Count(at => _city.BuildingAt(at.X, at.Y) == gate.Id));

        Clear(first.Item1, first.Item2);
        Assert.DoesNotContain(_city.Buildings(), b => b.Type == BuildingCatalog.Gatehouse);
        Assert.All(Gatehouse.CellsOf(isTurned), cell => Assert.False(Has(x + cell.X, y + cell.Y, Terrain.Gate)));
    }

    [Fact]
    public void OnlyThePassageOfAGatehouseGoesOverARoad()
    {
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.Gatehouse, (11, 8), (11, 8)));
        Assert.Equal(BuildResult.Blocked, Build(BuildingCatalog.Gatehouse, (20, 9), (20, 9)));
    }

    [Fact]
    public void TowersGoOverThickWalls()
    {
        Assert.Equal(BuildResult.WrongSite, Build(BuildingCatalog.Tower, (5, 11), (5, 11)));
        Build(BuildingCatalog.Wall, (5, 11), (6, 12));
        Assert.Equal(BuildResult.NoWall, Build(BuildingCatalog.Tower, (5, 11), (5, 11)));
        Build(BuildingCatalog.Wall, (15, 11), (20, 12));
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.Tower, (15, 11), (15, 11)));

        Assert.False(Has(15, 11, Terrain.Wall));
        Assert.True(Has(15, 11, Terrain.Building | Terrain.Gate));
        Assert.Equal(2, _city.Buildings().Count(b => b.Type == BuildingCatalog.Tower));

        _construction.Undo();
        Assert.True(Has(15, 11, Terrain.Wall));
        Assert.Single(_city.Buildings(), b => b.Type == BuildingCatalog.Tower);
    }

    [Fact]
    public void RecruiterSendsAGuardWhoWalksOverTheWall()
    {
        Build(BuildingCatalog.Wall, (15, 11), (26, 12));
        Build(BuildingCatalog.Tower, (15, 11), (15, 11));
        var tower     = _city.Buildings().Single(b => b.Type == BuildingCatalog.Tower);
        var recruiter = AddRecruiter(5);

        Assert.Contains(_life.Records.ReportOn(15, 11).Text, line => line.Parts.Contains(new GameTextLine(170, 2)));
        Pass(StepsPerMonth, tower, recruiter);
        Assert.Contains(_life.Records.ReportOn(15, 11).Text, line => line.Parts.Contains(new GameTextLine(170, 3)));
        var guard = Assert.Single(Guards());
        Assert.Equal((tower.Id, guard.Id), (guard.Building, tower.Walker));

        bool wasOver = false, wasInside = false;
        for (int i = 0; i < StepsPerMonth; i++)
        {
            Pass(1, tower, recruiter);
            if (Guards() is not [var now]) continue;
            wasOver   |= now is { IsHidden: false, Height: 18 } && Has(now.At.X, now.At.Y, Terrain.Wall);
            wasInside |= now.IsHidden && now.At == (tower.X, tower.Y);
        }
        Assert.True(wasOver && wasInside);
        Assert.Single(Guards());
    }

    [Fact]
    public void GuardIsGoneWithItsTower()
    {
        Build(BuildingCatalog.Wall, (15, 11), (26, 12));
        Build(BuildingCatalog.Tower, (15, 11), (15, 11));
        var tower = _city.Buildings().Single(b => b.Type == BuildingCatalog.Tower);
        Pass(StepsPerMonth, tower, AddRecruiter(5));
        Assert.Single(Guards());

        Clear(15, 11);
        Pass(2);
        Assert.Empty(Guards());
    }

    [Fact]
    public void GuardShootsAtEnemiesFromTheWall()
    {
        Build(BuildingCatalog.Wall, (15, 11), (26, 12));
        Build(BuildingCatalog.Tower, (15, 11), (15, 11));
        var tower     = _city.Buildings().Single(b => b.Type == BuildingCatalog.Tower);
        var recruiter = AddRecruiter(5);
        Pass(StepsPerMonth, tower, recruiter);
        var company = _city.NewCompany(Company.FirstEnemy)!.Value;
        company.Attack(Fighters.EgyptianInfantryman, (24, 18), 0, 0, 0, 1, 0);
        var enemy = new Walking(new CityScene(_city, Models, new Random(1))).Appear(Fighters.EgyptianInfantryman, (24, 18), (FigureAction)9)!.Value;
        enemy.Oppose();
        (enemy.Company, enemy.Wait) = (company.Id, 5000);

        bool wasShot = false;
        for (int i = 0; i < StepsPerMonth && !wasShot; i++)
        {
            Pass(1, tower, recruiter);
            wasShot = _city.Figures().Any(f => f.Type == Fighters.Arrow);
        }
        Assert.True(wasShot);
    }

    [Fact]
    public void WhatIsLeftOfAWallIsRubble()
    {
        Build(BuildingCatalog.Wall, (15, 20), (17, 20));
        var scene = new CityScene(_city, Models, new Random(1));
        new Fires(scene, new Walking(scene)).Ruin((16, 20));

        Assert.True(Has(16, 20, Terrain.Rubble) && !Has(16, 20, Terrain.Wall));
        Assert.Equal((2367, 2367), (Image(15, 20), Image(17, 20)));
    }
}
