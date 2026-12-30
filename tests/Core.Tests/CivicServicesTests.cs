using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class CivicServicesTests
{
    private const int Size = 40, Road = 1022, Sand = 321, Dancer = 17, Librarian = 30, Embalmer = 34;

    private static readonly BuildingModels Models = BuildingModels.Parse(
        "31,Booth,{,30,2,1,-1,2,8,0,0,0,0,}\n30,Bandstand,{,150,4,1,-1,4,12,0,0,0,0,}\n33,Stage,{,500,6,1,-1,6,20,0,0,0,0,}\n"
        + "32,Senet,{,1500,-6,1,2,3,25,0,0,20,0,}\n35,Dance School,{,150,-3,1,1,3,10,0,0,0,0,}\n36,Juggler School,{,60,-3,1,1,3,5,0,0,0,0,}\n"
        + "226,Zoo,{,2000,-6,1,2,3,30,5,5,20,0,}\n34,Conservatory,{,100,-3,1,1,3,8,0,0,0,0,}\n47,Mortuary,{,100,-3,2,1,2,8,0,0,20,0,}\n49,Dentist,{,50,2,1,-1,2,2,0,0,0,0,}\n"
        + "81,Architect,{,30,0,0,0,0,5,0,0,0,50,}\n72,Yard,{,70,-5,2,2,3,6,0,0,0,0,}\n53,Library,{,450,8,2,-2,6,30,0,0,20,0,}\n51,Scribal School,{,200,4,1,-1,4,10,0,0,10,0,}\n195,Reeds,{,30,-2,1,1,2,8,0,0,0,0,}\n");

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly Construction _construction;

    /// <summary>An empty city with a road along row 10 and another one down column 10.</summary>
    public CivicServicesTests()
    {
        var file = SaveFile.Create();
        file.Mission = SaveFile.NoMission;
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        BitConverter.TryWriteBytes(file[75], (short)-100);
        BitConverter.TryWriteBytes(file[75].AsSpan(910), (short)10);
        BitConverter.TryWriteBytes(file[37], -100);
        int border = (CityMap.GridSize - Size) / 2;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int cell = (y + border) * CityMap.GridSize + x + border;
                bool isRoad = x == 10 || y == 10;
                BitConverter.TryWriteBytes(file[7].AsSpan(cell * 4), 14253 + (isRoad ? Road : Sand));
                file[8][cell] = CityMap.SingleCell;
                BitConverter.TryWriteBytes(file[10].AsSpan(cell * 4), (int)(isRoad ? Terrain.Road : Terrain.Groundwater));
            }
        _city = SavedCity.From(file)!;
        _city.Funds = 30000;
        _life = new CityLife(_city, Models, seed: 1);
        _construction = new Construction(_city.Map, Models, _city) { Rules = new TestRules { IsOccupied = _life.Site.IsOccupied, HasBuilding = _life.Site.HasBuilding } };
        _construction.Settled += _life.Site.OnBuilt;
    }

    private BuildResult Build(int type, int x, int y)
    {
        _construction.Preview(BuildTool.For(BuildingCatalog.Find(type)!), (x, y), (x, y));
        return _construction.Commit();
    }

    private Building Only(int type) => _city.Buildings().Single(b => b.Type == type);

    /// <summary>Days go by, and every workplace has this percentage of its workers.</summary>
    private void Days(int days, Action? each = null, int staff = 100)
    {
        for (int i = 0; i < days * SavedCity.StepsPerDay; i++)
        {
            foreach (var building in _city.Buildings().Where(b => b.InUse && (!Venues.Has(b.Type) || b.IsFirstStage)))
            {
                var workplace = building;
                (workplace.Workers, workplace.FireRisk, workplace.DamageRisk) = (Models[building.Type].Employees * staff / 100, 0, 0);
            }
            _life.Advance();
            each?.Invoke();
        }
    }

    private bool Walks(int figure) => _city.Figures().Any(f => f.Type == figure);

    // The two pavilions of a city of the original, by where their roads cross.
    [Theory]
    [InlineData(2, new[] { 1, 0, 3, 3, 3, 0, 3, 1 })]
    [InlineData(1, new[] { 1, 2, 3, 0, 3, 2, 3, 3 })]
    public void ThePavilionPutsItsStagesWhereTheRoadsLeaveRoom(int row, int[] expected)
    {
        var pieces = Venues.Plan(BuildingCatalog.Pavilion, (x, y) => x == 0 || y == row)!;
        Assert.Equal(expected, pieces.Where(piece => piece.Stage != 0).SelectMany(piece => new[] { piece.X, piece.Y }));
        Assert.Equal([1099, 1094, 1096, 1095], pieces.Where(piece => piece.Stage != 0).Select(piece => piece.Image.Index));
        Assert.Equal(2, pieces.Count(piece => (piece.Terrain & Terrain.Garden) != 0));
        Assert.Equal(2389 + row * 4 + 3, pieces.Single(piece => (piece.X, piece.Y) == (3, row)).Image.Index);
    }

    [Theory]
    [InlineData(BuildingCatalog.Booth, 0, 0, true)]
    [InlineData(BuildingCatalog.Booth, 1, 1, true)]
    [InlineData(BuildingCatalog.Bandstand, 1, 0, true)]
    [InlineData(BuildingCatalog.Bandstand, 0, 1, true)]
    [InlineData(BuildingCatalog.Bandstand, 0, 0, false)]
    [InlineData(BuildingCatalog.Bandstand, 1, 1, false)]
    [InlineData(BuildingCatalog.Pavilion, 1, 2, true)]
    [InlineData(BuildingCatalog.Pavilion, 0, 0, false)]
    public void VenuesTakeOnlySomeCrossings(int type, int column, int row, bool isFine) =>
        Assert.Equal(isFine, Venues.Plan(type, (x, y) => x == column || y == row) != null);

    [Fact]
    public void TheBandLiesDownWhereTheRoadsAskForIt()
    {
        var stages = Venues.Plan(BuildingCatalog.Bandstand, (x, y) => x == 0 || y == 1)!.Where(piece => piece.Stage != 0);
        Assert.Equal([(1, 0, 1097), (2, 0, 1098), (2, 2, 1094)], stages.Select(piece => (piece.X, piece.Y, piece.Image.Index)));
    }

    /// <summary>The original draws them again from this when it loads the city.</summary>
    [Theory]
    [InlineData(BuildingCatalog.Booth, 10, 10)]
    [InlineData(BuildingCatalog.Booth, 9, 9)]
    [InlineData(BuildingCatalog.FestivalSquare, 8, 8)]
    public void TheBoothAndTheSquareKnowWhereTheyAre(int type, int x, int y)
    {
        Assert.Equal(BuildResult.Done, Build(type, x, y));
        var stage = Assert.Single(_city.Buildings());
        Assert.Equal((_city.Map.GridCell(x, y), true), (stage.VenueCell, stage.IsMainStage));

        // Cities saved before they were noted get them on the way in.
        (stage.VenueCell, stage.IsMainStage) = (0, false);
        _ = new CityLife(_city, Models, seed: 1);
        Assert.Equal((_city.Map.GridCell(x, y), true), (stage.VenueCell, stage.IsMainStage));
    }

    [Fact]
    public void ThePavilionIsBuiltAndGoesAwayWhole()
    {
        Assert.Equal(BuildResult.WrongSite, Build(BuildingCatalog.Pavilion, 20, 9));
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.Pavilion, 10, 9));
        var stages = _city.Buildings().ToArray();
        Assert.Equal([BuildingCatalog.Pavilion, BuildingCatalog.Booth, BuildingCatalog.Bandstand, BuildingCatalog.Bandstand], stages.Select(b => b.Type));
        Assert.Equal([true, false, false, false], stages.Select(b => b.IsFirstStage));
        Assert.Equal((11, 11, 2), (stages[0].X, stages[0].Y, stages[0].Size));
        Assert.Equal(stages[0].Id, _city.BuildingAt(12, 12));
        Assert.Equal(stages[0].Id, _city.BuildingAt(10, 9));
        Assert.Equal([true, false, false, false], stages.Select(b => b.IsMainStage));
        Assert.All(stages, stage => Assert.Equal(_city.Map.GridCell(10, 9), stage.VenueCell));
        _construction.Preview(BuildTool.Clear, (12, 12), (12, 12));
        Assert.Equal(BuildResult.Done, _construction.Commit());
        Assert.Empty(_city.Buildings());
        for (int i = 0; i < 16; i++)
        {
            var (x, y) = (10 + i % 4, 9 + i / 4);
            Assert.Equal(0, _city.BuildingAt(x, y));
            Assert.Equal(x == 10 || y == 10 ? Terrain.Road : Terrain.Groundwater, _city.Map.TerrainAt(x, y));
        }
    }

    [Fact]
    public void ThePavilionHasAWalkerForEachOfItsShows()
    {
        Build(BuildingCatalog.Pavilion, 10, 9);
        Build(BuildingCatalog.DanceSchool, 20, 11);
        Build(BuildingCatalog.JugglerSchool, 25, 11);
        Build(BuildingCatalog.Conservatory, 28, 11);
        var kinds = new HashSet<int>();
        int most = 0;
        Days(60, () =>
        {
            var fromStage = _city.Figures().Where(f => f.Type is 15 or 16 or Dancer && _city.Building(f.Building).Type == BuildingCatalog.Pavilion).Select(f => f.Type).ToArray();
            kinds.UnionWith(fromStage);
            most = Math.Max(most, fromStage.Length);
        });
        Assert.Equal([15, 16, Dancer], kinds.Order());
        Assert.Equal(3, most);
        Assert.True(Only(BuildingCatalog.Pavilion).DaysOfDance > 0);
        var report = _life.Records.ReportOn(13, 9)!; // over the stage of the musicians
        Assert.Contains(report.Text, line => line.Parts.Contains(new GameTextLine(74, 3)));
    }

    /// <summary>The far side of a yard is only spaces, but the risk is of the yard.</summary>
    [Fact]
    public void ARoundLowersTheRiskOfTheFirstPartForEachCellNearby()
    {
        Build(BuildingCatalog.StorageYard, 20, 7); // its first cell is out of reach from the road
        Build(BuildingCatalog.Architect, 11, 11);
        Building Yard() => _city.Buildings().Single(b => b.Type == BuildingCatalog.StorageYard);
        int least = 1000;
        for (int i = 0; i < 60 * SavedCity.StepsPerDay && least == 1000; i++)
        {
            foreach (var building in _city.Buildings())
            {
                var workplace = building;
                (workplace.Workers, workplace.FireRisk) = (Models[building.Type].Employees, 0);
                if (building.Type == BuildingCatalog.StorageYard) workplace.DamageRisk = 900;
            }
            _life.Advance();
            if (Yard().DamageRisk < 900) least = Yard().DamageRisk;
        }
        Assert.InRange(least, 900 - 6 * 50, 850); // six cells at most, and fifty for each
        Assert.Equal(0, (900 - least) % 50);
        Assert.All(_city.Buildings().Where(b => b.Previous != 0), part => Assert.Equal((0, 0), (part.FireRisk, part.DamageRisk)));
    }

    /// <summary>The number of who dies is used again by someone else, and the building must not wait for them.</summary>
    [Fact]
    public void SomeoneElseTakesThePlaceOfWhoDiesInTheStreet()
    {
        Build(BuildingCatalog.Architect, 20, 11);
        Figure[] Architects() => _city.Figures().Where(f => f.Type == 8).ToArray();
        for (int i = 0; i < 40 && Architects().Length == 0; i++) Days(1);
        var architect = Assert.Single(Architects());
        int number = architect.Id;
        _city.DeleteFigure(architect);
        var other = _city.NewFigure()!.Value;
        Assert.Equal(number, other.Id);
        other.Type = 255; // nobody that moves
        for (int i = 0; i < 40 && Architects().Length == 0; i++) Days(1);
        Assert.Single(Architects());
    }

    /// <summary>Saves of the original have people at the door of their buildings.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhoeverIsAtTheDoorLeavesOrGoesIn(bool isGoingIn)
    {
        Build(BuildingCatalog.Architect, 20, 11);
        Figure[] Architects() => _city.Figures().Where(f => f.Type == 8).ToArray();
        for (int i = 0; i < 40 && Architects().Length == 0; i++) Days(1);
        var architect = Assert.Single(Architects());
        architect.Action      = FigureAction.Arriving;
        architect.Destination = isGoingIn ? (20, 11) : (20, 10);
        _life.Advance();
        Assert.Equal(isGoingIn, Architects().Length == 0);
        Assert.Equal(isGoingIn, Only(BuildingCatalog.Architect).Walker == 0);
        if (!isGoingIn) Assert.Equal(FigureAction.RoamingOnDuty, Architects()[0].Action);
        Days(10);
        Assert.Contains(_city.Figures(), f => f.Type == 8 && f.Action != FigureAction.Arriving);
    }

    [Fact]
    public void SchoolsDoNotWaitForTheirPerformersToArrive()
    {
        Build(BuildingCatalog.Booth, 10, 10);
        Build(BuildingCatalog.JugglerSchool, 37, 11);
        int most = 0;
        Days(30, () => most = Math.Max(most, _city.Figures().Count(f => Entertainment.IsGoing(f))));
        Assert.True(most > 1);
    }

    [Fact]
    public void TheZooNeedsMeatAndStraw()
    {
        Assert.Equal([235, 236, 80, 146], _life.Site.WarningsAbout(BuildingCatalog.Zoo));
        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.Zoo, 20, 11));
        var zoo = Only(BuildingCatalog.Zoo);
        Assert.Equal(6, zoo.Size);
        zoo.Goods = 30;
        Days(30, () => Assert.False(Walks(105)));
        zoo.OtherGoods = 50;
        bool hasLeft = false;
        Days(30, () => hasLeft |= Walks(105));
        Assert.True(hasLeft);
        Assert.Equal((10, 30), (zoo.Goods, zoo.OtherGoods));
    }

    [Theory]
    [InlineData(BuildingCatalog.Library, Librarian)]
    [InlineData(BuildingCatalog.Mortuary, Embalmer)]
    [InlineData(BuildingCatalog.SenetHouse, 18)]
    public void SomeNeedGoodsToWork(int type, int figure)
    {
        Build(type, 20, 11);
        Days(30, () => Assert.False(Walks(figure)));
        var place = Only(type);
        place.Goods = 30;
        bool hasLeft = false;
        Days(30, () => hasLeft |= Walks(figure));
        Assert.True(hasLeft);
        Assert.Equal(10, Only(type).Goods); // one left, and there is not enough for another
    }

    [Theory]
    [InlineData(100, 4)]
    [InlineData(50, 16)]
    public void FewerDentistsLeaveLessOften(int staff, int day)
    {
        Build(BuildingCatalog.Dentist, 20, 11);
        Days(1, staff: staff); // the building finds its road
        Only(BuildingCatalog.Dentist).DaysSinceWalker = 0;
        int left = 0;
        for (int i = 1; left == 0 && i < 40; i++)
        {
            Days(1, staff: staff);
            if (Walks(31)) left = i;
        }
        Assert.Equal(day, left);
    }

    [Fact]
    public void AHouseWithAllTheServicesIsWellTaughtAndHealthy()
    {
        var house = _city.NewBuilding()!.Value;
        house.Create(BuildingCatalog.Dentist, 20, 11, 1, _city.Map);
        (house.School, house.Library, house.Physician, house.Mortuary) = (5, 1, 5, 5);
        house.ForgetServices();
        Assert.Equal((1, 2), (house.Education, house.Health)); // the library has just been forgotten
    }
}
