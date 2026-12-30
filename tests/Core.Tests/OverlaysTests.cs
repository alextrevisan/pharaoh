using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class OverlaysTests
{
    private const int Size = 40, Road = 1022, Grass = 321, Column = 1541;

    private static readonly BuildingModels Models = BuildingModels.Parse(
        "114,Potter,{,30,1,1,-1,1,12,20,0,0,25,}\n167,Firehouse,{,30,1,1,-1,1,6,20,0,0,25,}\n92,Well,{,5,1,1,-1,1,0,0,0,0,0,}\n31,Booth,{,50,1,1,-1,1,8,20,0,0,25,}\n"
        + "House 1 - Small Hut,{,-99,99,0,0,0,0,0,0,0,0,0,0,0,0,0,30,25,5,5,1,50,40,2.5,,}\n");

    private readonly SavedCity _city;
    private readonly CityLife _life;

    /// <summary>A road along row 10 and, from column 20 on, land without water under it.</summary>
    public OverlaysTests()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        BitConverter.TryWriteBytes(file[37], -100);
        int border = (CityMap.GridSize - Size) / 2;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int cell = (y + border) * CityMap.GridSize + x + border;
                BitConverter.TryWriteBytes(file[7].AsSpan(cell * 4), 14253 + (y == 10 ? Road : Grass));
                file[8][cell] = CityMap.SingleCell;
                BitConverter.TryWriteBytes(file[10].AsSpan(cell * 4), (int)(y == 10 ? Terrain.Road : x < 20 ? Terrain.Groundwater : 0));
            }
        _city = SavedCity.From(file)!;
        _life = new CityLife(_city, Models, seed: 1);
    }

    private Building Add(int type, int x, int y, int size = 1, int people = 0)
    {
        var building = _city.BuildingStore.New()!.Value;
        building.Create(type, x, y, size, _city.Map);
        building.Population = people;
        for (int i = 0; i < size * size; i++)
        {
            var at = (X: x + i % size, Y: y + i / size);
            _city.BuildingStore.SetAt(at.X, at.Y, building.Id);
            var cell = _city.Map.CellAt(at.X, at.Y);
            _city.Map.SetCell(at.X, at.Y, cell with { Terrain = cell.Terrain | Terrain.Building, Edge = CityMap.EdgeOf(i % size, i / size, size) });
        }
        return building;
    }

    private Building House(int x, int y = 11, int people = 5) => Add(Building.FirstHouse, x, y, people: people);
    private IReadOnlyList<Pile> MarksAt(int x, int y) => _life.View.VisiblePiles().Where(each => each.At == (x, y)).SelectMany(each => each.Piles).ToArray();
    private int? GroundAt(int x, int y) => _life.View.ImageAt(x, y) is { Archive: "Pharaoh_Terrain" } image ? image.Index : null;

    [Fact]
    public void TheBuildingsOfTheOverlayStayAndTheOthersAreFlat()
    {
        Add(BuildingCatalog.Firehouse, 5, 11);
        Add(BuildingCatalog.Potter, 8, 11, 2);
        House(12);
        var changed = _life.View.Choose(Overlay.Fire);
        Assert.Equal(_city.Map.ImageAt(5, 11), _life.View.ImageAt(5, 11));
        Assert.Equal([581, 582, 583, 584], new[] { (8, 11), (8, 12), (9, 11), (9, 12) }.Select(at => GroundAt(at.Item1, at.Item2)!.Value));
        Assert.Equal(585, GroundAt(12, 11));
        Assert.Equal((Road, Grass), (GroundAt(5, 10), GroundAt(5, 9)));
        Assert.Equal([(8, 11), (9, 11), (12, 11), (8, 12), (9, 12)], changed);

        Assert.Equal(changed, _life.View.Choose(Overlay.Normal));
        Assert.Empty(_life.View.VisiblePiles());
    }

    [Theory]
    [InlineData(0, Column, 0)]
    [InlineData(250, Column, 2)]
    [InlineData(500, Column + 3, 5)]
    [InlineData(700, Column + 6, 7)]
    [InlineData(1000, Column + 9, 10)]
    public void TheColumnsGrowAndGetRedderWithTheRisk(int risk, int first, int height)
    {
        Add(BuildingCatalog.Firehouse, 5, 11).FireRisk = 900;
        Add(BuildingCatalog.Potter, 8, 11, 2).FireRisk = risk;
        _life.View.Choose(Overlay.Fire);
        Assert.Empty(MarksAt(5, 11)); // the building itself is there
        var column = MarksAt(8, 12);
        Assert.Equal(new Pile(first + 2, 9, -8), column[0]);
        Assert.Equal(height == 0 ? 1 : height + 1, column.Count);
        if (height > 0) Assert.Equal(new Pile(first, 5, 15 - 10 * height, IsFromBottom: true), column[1]);
        Assert.All(column.Skip(2), piece => Assert.Equal((first + 1, 17), (piece.Image, piece.X)));
    }

    [Fact]
    public void OnlyHousesHaveColumnsOfServices()
    {
        var house = House(5);
        house.Jugglers = 96;
        Add(BuildingCatalog.Potter, 8, 11);
        _life.View.Choose(Overlay.Jugglers);
        Assert.Equal(10, MarksAt(5, 11).Count);
        Assert.Empty(MarksAt(8, 11));
        Assert.Equal([76], _life.View.TipAt(5, 11)!.Value.Lines);
        house.Jugglers = 19;
        Assert.Equal([78], _life.View.TipAt(5, 11)!.Value.Lines);
        house.Jugglers = 0;
        Assert.Equal([75], _life.View.TipAt(5, 11)!.Value.Lines);
        Assert.Null(_life.View.TipAt(8, 11));
    }

    [Fact]
    public void TheWaterOverlayColorsTheLand()
    {
        Add(BuildingCatalog.Well, 5, 12);
        var (served, unserved) = (House(6), House(12));
        served.Water = 40;
        _life.View.Choose(Overlay.Water);
        Assert.Equal((645, 646, 647), (GroundAt(25, 5), GroundAt(15, 5), GroundAt(7, 14)));
        Assert.Equal((585, 649), (GroundAt(6, 11), GroundAt(12, 11)));
        Assert.Equal(Road, GroundAt(5, 10));
        Assert.Equal(_city.Map.ImageAt(5, 12), _life.View.ImageAt(5, 12));
        Assert.Equal((Column + 12 + 2, Column + 12), (MarksAt(6, 11)[0].Image, MarksAt(6, 11)[1].Image));
        Assert.Equal([1, 3, 10, 2], new[] { (15, 5), (7, 14), (6, 11), (12, 11) }.Select(at => _life.View.TipAt(at.Item1, at.Item2)!.Value.Lines.Single()));
        Assert.Null(_life.View.TipAt(25, 5));

        unserved.Water = 90;
        Assert.Equal([(12, 11)], _life.View.TakeOverlayChanges());
    }

    [Fact]
    public void TheProblemsOverlayHasAnIconForEachOne()
    {
        var workshop = Add(BuildingCatalog.Potter, 8, 11, 2);
        (workshop.ShareOfHouses, workshop.Workers, workshop.FireRisk) = (10, 4, 850);
        var fine = House(5);
        House(6, people: 0);
        _life.View.Choose(Overlay.Problems);
        Assert.Equal([new Pile(2664, 47, 13), new Pile(2671, 47, -1), new Pile(2673, 47, -15)], MarksAt(8, 12)); // fire, clay and workers
        Assert.Equal([142, 144, 151, 153], _life.View.TipAt(9, 11)!.Value.Lines);
        Assert.Equal([141, 146], _life.View.TipAt(6, 11)!.Value.Lines);
        Assert.Null(_life.View.TipAt(5, 11));
        Assert.Equal((585, _city.Map.ImageAt(6, 11)), (GroundAt(5, 11), _life.View.ImageAt(6, 11)));
        fine.DiseaseRisk = 900;
        Assert.Equal([(5, 11)], _life.View.TakeOverlayChanges());
    }

    [Fact]
    public void ThePeopleWhoHaveNothingToDoWithItAreHidden()
    {
        foreach (int type in new[] { 10, 8 })
        {
            var figure = _city.FigureStore.New()!.Value;
            (figure.Type, figure.Action, figure.Image) = (type, FigureAction.Waiting, 5000);
            _city.FigureStore.Move(figure, (5, 10));
        }
        Assert.Equal(2, _life.View.VisibleFigures().Count());
        _life.View.Choose(Overlay.Fire);
        Assert.Single(_life.View.VisibleFigures());
        _life.View.Choose(Overlay.Desirability);
        Assert.Empty(_life.View.VisibleFigures());
        _life.View.Choose(Overlay.HiddenCliffs);
        Assert.Equal(2, _life.View.VisibleFigures().Count());
    }

    [Fact]
    public void HiddenCliffsAreFlatAndOtherRocksAreNot()
    {
        _city.Map.SetCell(5, 5, _city.Map.CellAt(5, 5) with { Terrain = Terrain.Rock | Terrain.Cliff });
        _city.Map.SetCell(6, 5, _city.Map.CellAt(6, 5) with { Terrain = Terrain.Rock });
        Assert.Equal([(5, 5)], _life.View.Choose(Overlay.HiddenCliffs));
        Assert.Equal((645, Grass), (GroundAt(5, 5), GroundAt(6, 5)));
    }

    [Fact]
    public void EveryOverlayOfTheMenuCanBeShown()
    {
        House(5);
        Add(BuildingCatalog.Potter, 8, 11, 2);
        foreach (var overlay in OverlayMenu.Entries.SelectMany(entry => entry.Items.Count > 0 ? entry.Items : [(Overlay)entry.Name]))
        {
            _life.View.Choose(overlay);
            Assert.All(_life.View.VisiblePiles().SelectMany(each => each.Piles), piece => Assert.True(piece.Image > 0));
            _ = (_life.View.VisibleFigures().Count(), _life.View.TipAt(5, 11), _life.View.TipAt(8, 11), _life.View.MovingImages().Count());
        }
    }
}
