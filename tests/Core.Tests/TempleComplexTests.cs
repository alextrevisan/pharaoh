using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

/// <summary>The three halls of a temple complex, their yard, and the altar and the oracle that are added to it.</summary>
public class TempleComplexTests
{
    private const int Bast = BuildingCatalog.FirstComplex + 4, Cells = 13 * 7, FirstFlag = 104;

    private static readonly BuildingModels Models = BuildingModels.Parse("9,Clear,{,2,0,}\n69,Large Temple to Bast,{,2000,20,2,-4,6,50,0,10,0,0,}\n65,Large Temple to Osiris,{,2000,20,2,-4,6,50,0,10,0,0,}\n"
        + "211,Upgrade1,{,900,0,0,0,0,0,0,0,0,0,}\n212,Upgrade2,{,900,0,0,0,0,0,0,0,0,0,}\n");

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly Construction _construction;

    public TempleComplexTests()
    {
        (_city, _life, _construction) = CityLifeTests.Village();
        _construction.Models      = Models;
        _construction.Rules       = new TestRules { HasBuilding = _life.Site.HasBuilding };
        _city.Funds = 20000;
        _city.File[75][1032 + 6 * 2] = 1; // otherwise it would be the first mission
    }

    private BuildResult Place(int type, int x, int y, bool isTurned = false)
    {
        var tool = BuildTool.For(BuildingCatalog.Find(type)!);
        _construction.Preview(isTurned ? tool.Turned() : tool, (x, y), (x, y));
        return _construction.Commit();
    }

    private Building[] Halls => _city.Buildings().Where(b => b.Type == Bast).ToArray();
    private int CountOf(int id) => Enumerable.Range(0, _city.Map.Size).Sum(y => Enumerable.Range(0, _city.Map.Size).Count(x => _city.Map.Contains(x, y) && _city.BuildingAt(x, y) == id));
    private string? FileAt(int x, int y) => _city.Map.ImageAt(x, y)?.Archive;
    private int? ImageAt(int x, int y) => _city.Map.ImageAt(x, y)?.Index;

    [Theory]
    [InlineData(false, 0, 24, 21)]
    [InlineData(true, 6, 23, 24)]
    public void TheHallsAreChainedAndTheYardBelongsToTheFirst(bool isTurned, int side, int secondX, int secondY)
    {
        Assert.Equal(BuildResult.Done, Place(Bast, isTurned ? 23 : 21, 21, isTurned));
        Assert.Equal(20000 - 2000, _city.Funds);
        var halls = Halls;
        Assert.Equal([side / 2 + 0, side / 2 + 1, side / 2 + 2], halls.Select(hall => hall.Level));
        Assert.All(halls, hall => Assert.Equal((side, 3), (hall.Side, (int)hall.Size)));
        Assert.Equal((secondX, secondY), (halls[1].X, halls[1].Y));
        Assert.Equal((0, halls[1].Id, halls[0].Id, halls[2].Id, halls[1].Id, 0), (halls[0].Previous, halls[0].Next, halls[1].Previous, halls[1].Next, halls[2].Previous, halls[2].Next));
        Assert.Equal([Cells - 2 * 9, 9, 9], halls.Select(hall => CountOf(hall.Id)));
        // Where the original looks for it.
        Assert.Equal((1, 2, halls[0].Id), (BitConverter.ToInt16(_city.File[28], 0x8E50), BitConverter.ToInt16(_city.File[28], 0x8E62), BitConverter.ToInt32(_city.File[28], 0x9104)));
        Assert.Equal("Temple_bast", FileAt(isTurned ? 23 : 21, 21));
        Assert.Equal(isTurned ? 203 : 200, ImageAt(isTurned ? 23 : 21, 21));
        // As in a saved game of the original, whose complex goes to the south.
        if (isTurned) Assert.Equal([229, 222, 203, 203, 203, 222, 227], Enumerable.Range(21, 7).Select(x => ImageAt(x, 21)!.Value));
        if (isTurned) Assert.Equal([225, 232, 233, 223, 236, 237, 225], Enumerable.Range(21, 7).Select(x => ImageAt(x, 33)!.Value));
    }

    [Fact]
    public void ThereIsOnlyOneInTheCity()
    {
        Place(Bast, 21, 14);
        Assert.Equal(BuildResult.OnlyOne, Place(BuildingCatalog.FirstComplex, 21, 25));
        Assert.Equal(3, Halls.Length);
        Assert.Equal("Temple_bast", FileAt(21, 14));
    }

    [Fact]
    public void UndoingTakesAllOfIt()
    {
        Place(Bast, 21, 21);
        _construction.Undo();
        Assert.Empty(Halls);
        Assert.Equal(20000, _city.Funds);
        Assert.Equal(BuildResult.Done, Place(BuildingCatalog.FirstComplex, 21, 21));
        Assert.Equal("Temple_nile", FileAt(21, 21));
    }

    [Theory]
    [InlineData(21, 21)]
    [InlineData(33, 25)]
    public void ClearingACellTakesAllOfIt(int x, int y)
    {
        Place(Bast, 21, 21);
        _construction.Preview(BuildTool.Clear, (x, y), (x, y));
        Assert.Equal(Doubt.TempleComplex, _construction.Doubt);
        _construction.Commit();
        Assert.Empty(Halls);
        Assert.DoesNotContain(Enumerable.Range(19, 9), row => Enumerable.Range(21, 13).Any(column => _city.BuildingAt(column, row) != 0 || FileAt(column, row) == "Temple_bast"));
    }

    [Theory]
    [InlineData(TempleComplex.Altar, 1, 27, 220)]
    [InlineData(TempleComplex.Oracle, 2, 24, 218)]
    public void AnUpgradeChangesOneOfTheHallsWhereverTheMouseIs(int upgrade, int flag, int hall, int image)
    {
        Assert.Equal(BuildResult.NoComplex, Place(upgrade, 21, 21));
        Place(Bast, 21, 21);
        Assert.Equal(BuildResult.NotOnComplex, Place(upgrade, 21, 15));
        Assert.Equal(BuildResult.Done, Place(upgrade, 33, 25));
        Assert.Equal((flag, image, 20000 - 2000 - 900), (Halls[0].Altars, ImageAt(hall, 21)!.Value, _city.Funds));
        Assert.Equal(BuildResult.HasUpgrade, Place(upgrade, 21, 21));
        _construction.Undo();
        Assert.Equal(0, Halls[0].Altars);
    }

    [Fact]
    public void BothUpgradesFit()
    {
        Place(Bast, 23, 21, isTurned: true);
        Place(TempleComplex.Altar, 21, 21);
        Place(TempleComplex.Oracle, 21, 21);
        Assert.Equal((3, 219, 221), (Halls[0].Altars, ImageAt(23, 24)!.Value, ImageAt(23, 27)!.Value));
    }

    [Fact]
    public void TheScenarioTellsWhichGodsMayHaveOne()
    {
        Assert.False(_life.Site.Allows(Bast));
        _city.File[75][1032 + (FirstFlag + 4) * 2] = 1;
        Assert.True(_life.Site.Allows(Bast));
        Assert.False(_life.Site.Allows(BuildingCatalog.FirstComplex));
        Assert.False(_life.Site.Allows(TempleComplex.Altar));
        Place(Bast, 21, 21);
        Assert.False(_life.Site.Allows(Bast));
        Assert.True(_life.Site.Allows(TempleComplex.Altar));
        Place(TempleComplex.Altar, 21, 21);
        Assert.False(_life.Site.Allows(TempleComplex.Altar));
        Assert.True(_life.Site.Allows(TempleComplex.Oracle));
    }

    [Fact]
    public void ARoadBesideTheYardIsEnough()
    {
        // The road is on column 20, and the last halls are far from it.
        Place(Bast, 23, 21, isTurned: true);
        for (int i = 0; i < SavedCity.StepsPerDay * 2; i++) _life.Advance();
        Assert.True(Halls[0].HasRoad);
        Assert.Equal(20, Halls[0].Road.X);
        Assert.DoesNotContain(Halls[1..], hall => hall.HasRoad);
    }

    [Fact]
    public void ItCollapsesWhole()
    {
        Place(Bast, 21, 21);
        var hall = Halls[2];
        new Fires(new CityScene(_city, Models, new Random(1)), null!).Raze(hall);
        Assert.Empty(Halls);
        Assert.Equal(Cells, Enumerable.Range(19, 7).Sum(row => Enumerable.Range(21, 13).Count(column => (_city.Map.TerrainAt(column, row) & Terrain.Rubble) != 0)));
    }
}
