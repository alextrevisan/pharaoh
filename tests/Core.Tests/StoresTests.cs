using Pharaoh.Core.GameData;
using Xunit;

namespace Core.Tests;

/// <summary>What a loop over the buildings or the figures sees while others come and go. The simulation depends on it.</summary>
public class StoresTests
{
    private const int LastBuilding = 3999, LastFigure = 1999;

    private readonly SaveFile _file = SaveFile.Create();
    private readonly SavedCity _city;

    public StoresTests() => _city = Load();

    private SavedCity Load()
    {
        BitConverter.TryWriteBytes(_file[75].AsSpan(44), 40); // map size
        return SavedCity.From(_file)!;
    }

    private int[] Buildings => _city.Buildings().Select(b => b.Id).ToArray();
    private int[] Figures => _city.Figures().Select(f => f.Id).ToArray();

    private void Have(int count)
    {
        for (int i = 0; i < count; i++) Assert.Equal((i + 1, i + 1), (_city.BuildingStore.New()!.Value.Id, _city.FigureStore.New()!.Value.Id));
    }

    // The two ways of going through them: the loop itself, and as a sequence, which is how LINQ does.
    private List<int> SeeBuildings(bool asSequence, Action<Building> meet)
    {
        var seen = new List<int>();
        if (asSequence)
            foreach (var building in _city.Buildings().Where(_ => true)) Meet(building);
        else
            foreach (var building in _city.Buildings()) Meet(building);
        return seen;

        void Meet(Building building)
        {
            seen.Add(building.Id);
            meet(building);
        }
    }

    private List<int> SeeFigures(bool asSequence, Action<Figure> meet)
    {
        var seen = new List<int>();
        if (asSequence)
            foreach (var figure in _city.Figures().Where(_ => true)) Meet(figure);
        else
            foreach (var figure in _city.Figures()) Meet(figure);
        return seen;

        void Meet(Figure figure)
        {
            seen.Add(figure.Id);
            meet(figure);
        }
    }

    [Fact]
    public void ANewCityHasNone()
    {
        Assert.Empty(Buildings);
        Assert.Empty(Figures);
    }

    [Fact]
    public void TheyComeInOrderWithoutTheFreePlaces()
    {
        Have(6);
        foreach (int gone in new[] { 5, 1, 2 })
        {
            _city.Building(gone).Delete();
            _city.FigureStore.Delete(_city.Figure(gone));
        }
        Assert.Equal([3, 4, 6], Buildings);
        Assert.Equal([3, 4, 6], Figures);

        // The first free place is the next to be used.
        Assert.Equal((1, 1), (_city.BuildingStore.New()!.Value.Id, _city.FigureStore.New()!.Value.Id));
        Assert.Equal([1, 3, 4, 6], Buildings);
        Assert.Equal([1, 3, 4, 6], Figures);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OneCreatedAheadIsSeen(bool asSequence)
    {
        Have(3);
        // Even by the last one, when nothing else is left to see.
        Assert.Equal([1, 2, 3, 4, 5], SeeBuildings(asSequence, building => { if (building.Id is 3 or 4) _city.BuildingStore.New(); }));
        Assert.Equal([1, 2, 3, 4, 5], SeeFigures(asSequence, figure => { if (figure.Id is 3 or 4) _city.FigureStore.New(); }));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OneCreatedBehindIsNotSeen(bool asSequence)
    {
        Have(4);
        _city.Building(2).Delete();
        _city.Figure(2).Delete();
        Assert.Equal([1, 3, 4], SeeBuildings(asSequence, building => { if (building.Id == 3) Assert.Equal(2, _city.BuildingStore.New()!.Value.Id); }));
        Assert.Equal([1, 3, 4], SeeFigures(asSequence, figure => { if (figure.Id == 3) Assert.Equal(2, _city.FigureStore.New()!.Value.Id); }));
        Assert.Equal([1, 2, 3, 4], Buildings);
        Assert.Equal([1, 2, 3, 4], Figures);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OneDeletedBeforeItsTurnIsNotSeen(bool asSequence)
    {
        Have(5);
        Assert.Equal([1, 2, 4], SeeBuildings(asSequence, building => { if (building.Id == 2) foreach (int gone in new[] { 1, 3, 5 }) _city.Building(gone).Delete(); }));
        Assert.Equal([1, 2, 4], SeeFigures(asSequence, figure => { if (figure.Id == 2) foreach (int gone in new[] { 1, 3, 5 }) _city.FigureStore.Delete(_city.Figure(gone)); }));
    }

    [Fact]
    public void AllThePartsOfAMonumentAreSeen()
    {
        Have(1);
        Assert.Equal([2, 3, 4], _city.BuildingStore.New(3)!.Select(b => b.Id));
        Assert.Equal([1, 2, 3, 4], Buildings);
    }

    /// <summary>A sequence that was kept tells who there is when it is read, and not when it was asked for.</summary>
    [Fact]
    public void ASequenceIsReadAgainEachTime()
    {
        var (buildings, figures) = (_city.Buildings(), _city.Figures());
        Have(2);
        Assert.Equal((2, 2), (buildings.Count(), figures.Count()));
        _city.Building(1).Delete();
        _city.Figure(1).Delete();
        Assert.Equal((1, 1), (buildings.Count(), figures.Count()));
    }

    [Fact]
    public void AfterLoadingEvenTheLastPlaceIsSeen()
    {
        foreach (int id in new[] { 7, LastBuilding }) new Building(_file[32], id).Create();
        foreach (int id in new[] { 7, LastFigure }) new Figure(_file[21], id).Create();
        var city = Load();
        Assert.Equal([7, LastBuilding], city.Buildings().Select(b => b.Id));
        Assert.Equal([7, LastFigure], city.Figures().Select(f => f.Id));
        Assert.Equal((1, 1), (city.BuildingStore.New()!.Value.Id, city.FigureStore.New()!.Value.Id));
        Assert.Equal([1, 7, LastBuilding], city.Buildings().Select(b => b.Id));
        Assert.Equal([1, 7, LastFigure], city.Figures().Select(f => f.Id));
    }

    [Fact]
    public void AFullCityHasNoRoomForAnother()
    {
        Have(LastFigure);
        while (_city.BuildingStore.New() != null) { }
        Assert.Null(_city.FigureStore.New());
        Assert.Equal(Enumerable.Range(1, LastBuilding), Buildings);
        Assert.Equal(Enumerable.Range(1, LastFigure), Figures);
    }

    /// <summary>The copy where a walk is tried has its own.</summary>
    [Fact]
    public void ADesertedCityIsApart()
    {
        Have(3);
        var deserted = _city.Deserted();
        Assert.Empty(deserted.Buildings());
        Assert.Empty(deserted.Figures());
        deserted.BuildingStore.New();
        deserted.FigureStore.New();
        Assert.Equal((1, 1), (deserted.Buildings().Count(), deserted.Figures().Count()));
        Assert.Equal([1, 2, 3], Buildings);
        Assert.Equal([1, 2, 3], Figures);
    }
}
