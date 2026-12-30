using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

public class FerriesTests
{
    private const int Size = 40, Border = (CityMap.GridSize - Size) / 2, Sand = 321, Water = 100, Cost = 32, FirstBank = 20, LastBank = 29;

    private static readonly BuildingModels Models = BuildingModels.Parse("136,Ferry Landing,{,32,-5,2,2,4,5,0,0,0,0,}\n");
    private static readonly BuildTool Tool = BuildTool.For(BuildingCatalog.Find(BuildingCatalog.Ferry)!);
    // The first takes the bank and the first column of the water; the other one is turned to it.
    private static readonly (int X, int Y) West = (FirstBank - 1, 15), East = (LastBank, 15);

    private readonly SavedCity _city = NewCity();
    private readonly Construction _construction;
    private readonly CityScene _scene;
    private readonly Walking _walking;
    private readonly Ferries _ferries;
    private int _joined;

    public FerriesTests()
    {
        _city.Funds   = 1000;
        _scene        = new CityScene(_city, Models, new Random(1));
        _walking      = new Walking(_scene);
        _ferries      = new Ferries(_scene, _walking);
        _walking.Ferries = _ferries;
        _construction = new Construction(_city.Map, Models, _city) { Rules = new TestRules { LoneFerryAt = _ferries.AloneAt } };
        _construction.Settled += (cells, kind) =>
        {
            foreach (var (x, y) in cells)
            {
                int id = _city.BuildingAt(x, y);
                if (kind == null)
                {
                    if (id != 0) _city.Building(id).Delete();
                    _city.SetBuildingAt(x, y, 0);
                    continue;
                }
                if (id != 0 || !_city.Map.IsLanding(x, y)) continue;
                var corner = cells.Where(at => _city.Map.IsLanding(at.X, at.Y)).Min();
                var there  = _city.BuildingAt(corner.X, corner.Y) is > 0 and var known ? _city.Building(known) : _city.NewBuilding()!.Value;
                if (there.Type == 0) there.Create(kind.Type, corner.X, corner.Y, kind.Size, _city.Map);
                _city.SetBuildingAt(x, y, there.Id);
            }
            _ferries.Update();
        };
        _construction.FerriesJoined += (one, other) =>
        {
            _joined++;
            _ferries.Join(one, other);
        };
    }

    private static int Cell(int x, int y) => (y + Border) * CityMap.GridSize + x + Border;

    /// <summary>A river 10 cells wide from north to south.</summary>
    private static SavedCity NewCity()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                bool isWater = x is >= FirstBank and <= LastBank;
                BitConverter.TryWriteBytes(file[7].AsSpan(Cell(x, y) * 4), 14253 + (isWater ? Water : Sand));
                file[8][Cell(x, y)] = CityMap.SingleCell;
                BitConverter.TryWriteBytes(file[10].AsSpan(Cell(x, y) * 4), (int)(isWater ? Terrain.Water : 0));
            }
        return SavedCity.From(file)!;
    }

    private BuildResult Build((int X, int Y) at, BuildTool? tool = null)
    {
        _construction.Preview(tool ?? Tool, at, at);
        return _construction.Commit();
    }

    private Building At((int X, int Y) at) => _city.Building(_city.BuildingAt(at.X, at.Y));

    private void Road(int from, int to)
    {
        _construction.Preview(BuildTool.Road, (from, 15), (to, 15));
        _construction.Commit();
    }

    /// <summary>Both landings with a road to them and, if asked for, with workers.</summary>
    private void BuildBoth(int workers)
    {
        Road(10, West.X - 1);
        Road(East.X + 2, 36);
        Assert.Equal(BuildResult.NeedsOtherBank, Build(West));
        Assert.Contains(Build(East), new[] { BuildResult.Done, BuildResult.NoRoad });
        foreach (var at in new[] { West, East })
        {
            var landing = At(at);
            landing.Road    = at == West ? (West.X - 1, 15) : (East.X + 2, 15);
            landing.Workers = workers;
            landing.EntryDistance = 1;
        }
        _ferries.Update();
    }

    private (int X, int Y)[] Lane() =>
        (from x in Enumerable.Range(0, Size) from y in Enumerable.Range(0, Size) where _city.Map.IsFerryLane(x, y) select (x, y)).ToArray();

    private void Pass(int steps)
    {
        for (int i = 0; i < steps; i++)
        {
            if (i % 51 == 0) _ferries.Work();
            foreach (var each in _city.Figures().ToArray())
            {
                var figure = each;
                if (_ferries.Holds(figure)) continue;
                if (figure.Type == Ferries.Boat) _ferries.Move(figure);
                else _walking.Walk(figure);
            }
        }
    }

    private Figure Send(int type)
    {
        var figure = _walking.Appear(type, (12, 15), FigureAction.Roaming)!.Value;
        Assert.True(_walking.Head(figure, (35, 15)));
        return figure;
    }

    [Fact]
    public void TheSecondLandingPaysAndJoinsThem()
    {
        Assert.Equal(BuildResult.NeedsOtherBank, Build(West));
        Assert.Equal(1000, _city.Funds);
        Assert.Contains(East, _construction.OtherBanks);

        Build(East);

        Assert.Equal(1000 - Cost, _city.Funds);
        Assert.Equal(1, _joined);
        Assert.Equal(At(East).Id, At(West).Other);
        Assert.Equal(At(West).Id, At(East).Other);
        Assert.Equal(2, Math.Abs(At(West).Side - At(East).Side));
        Assert.Empty(_construction.OtherBanks);
    }

    [Fact]
    public void ThatOtherBankHasToBeInFrontOfTheFirst()
    {
        Build(West);

        Assert.Equal(BuildResult.NoOtherBank, Build((East.X, 25))); // too far to the side
        Assert.Equal(BuildResult.NoOtherBank, Build((West.X, 20))); // the same bank
        Assert.Equal(BuildResult.WrongSite, Build((35, 15)));
        Assert.True(_construction.IsFerryWaiting);
        Assert.Equal(1000, _city.Funds);
    }

    [Fact]
    public void GivingUpTakesTheFirstOneAway()
    {
        var before = _city.Map.CellAt(West.X, West.Y);
        Build(West);

        _construction.Abandon();

        Assert.Equal(before, _city.Map.CellAt(West.X, West.Y));
        Assert.Equal(0, _city.BuildingAt(West.X, West.Y));
        Assert.False(_construction.IsFerryWaiting);
    }

    [Fact]
    public void UndoTakesBothAndGivesTheMoneyBack()
    {
        Build(West);
        Build(East);

        _construction.Undo();

        Assert.Equal(1000, _city.Funds);
        Assert.Equal((0, 0), (_city.BuildingAt(West.X, West.Y), _city.BuildingAt(East.X, East.Y)));
        Assert.Empty(Lane());
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(5, true)]
    public void WithoutWorkersOnlyThoseWhoMoveInMayCross(int workers, bool everybody)
    {
        BuildBoth(workers);

        Assert.NotEmpty(Lane());
        Assert.NotNull(Paths.Find(_city.Map, (12, 15), (35, 15), by: Crossing.OwnBoat));
        Assert.Equal(everybody, Paths.Find(_city.Map, (12, 15), (35, 15), by: Crossing.Ferry) != null);
        Assert.Null(Paths.Find(_city.Map, (12, 15), (35, 15)));
    }

    [Fact]
    public void ALandingThatLosesTheOtherIsAloneAndCanHaveANewOne()
    {
        BuildBoth(5);

        Build(East, BuildTool.Clear);

        Assert.Equal(-1, At(West).Other);
        Assert.Empty(Lane());
        Assert.Equal(West, _ferries.AloneAt(West.X, West.Y));

        Assert.Equal(BuildResult.NeedsOtherBank, Build(West));
        Build(East);
        Assert.Equal(At(East).Id, At(West).Other);
    }

    [Fact]
    public void TheBoatTakesPeopleAcross()
    {
        BuildBoth(5);
        var man = Send(Carts.Man);

        Pass(51 * 40);

        Assert.True(man.InUse);
        Assert.Equal((35, 15), man.At);
        Assert.Equal(FigureAction.Roaming, man.Action);
        Assert.Equal(2, _city.Figures().Count(f => f.Type == Ferries.Boat));
    }

    [Fact]
    public void WhoeverWaitsIsLetGoWhenTheWorkersLeave()
    {
        BuildBoth(5);
        var man = Send(Carts.Man);
        for (int i = 0; i < 400 && !_ferries.Holds(man); i++) _walking.Walk(man);
        Assert.True(_ferries.Holds(man));

        var landing = At(East);
        landing.Workers = 0;
        _ferries.Update();

        Assert.False(_ferries.Holds(man));
        Assert.False(man.InUse); // there is no other way to where it was going
    }

    [Fact]
    public void ThoseWhoMoveInDoNotWait()
    {
        BuildBoth(0);
        var family = Send(Figure.Immigrant);

        Pass(30 * 16);

        Assert.Equal((35, 15), family.At);
    }
}
