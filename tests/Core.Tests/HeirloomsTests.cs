using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

public class HeirloomsTests
{
    private const int Valley = 38, SecondValley = 39, ThirdValley = 40, LastValley = 44, Alexandria = 48, Pharos = 49, Actium = 51;

    private static SavedCity? Start(int mission) => Environment.GetEnvironmentVariable("PHARAOH_DIR") is { } folder ? SavedCity.StartMission(Path.Combine(folder, "mission1.pak"), mission) : null;

    /// <summary>Puts one of these in the first place that has room for it.</summary>
    private static void Build(SavedCity city, int type)
    {
        var models = new BuildingModels();
        var life   = new CityLife(city, models, seed: 1);
        var construction = new Construction(city.Map, models, city) { Rules = new TestRules { IsOccupied = life.Site.IsOccupied } };
        construction.Settled += life.Site.OnBuilt;
        var tool = BuildTool.For(BuildingCatalog.Find(type)!);
        var spot = (from y in Enumerable.Range(0, city.Map.Size) from x in Enumerable.Range(0, city.Map.Size) where construction.FreeCells(tool, x, y).All(free => free) select (x, y)).First();
        construction.Preview(tool, spot, spot);
        Assert.Equal(BuildResult.Done, construction.Commit());
        Assert.Contains(city.Buildings(), b => b.Type == type);
    }

    private static Building[] WholesOf(SavedCity city) => city.Buildings().Where(b => b.IsInherited && b.Level == 0).ToArray();
    private static int[] TypesOf(SavedCity city) => WholesOf(city).Select(b => b.Type).Order().ToArray();

    [Fact]
    public void TheTombsOfTheValleyStayUnderTheCliffsOfTheNextMissions()
    {
        if (Start(Valley) is not { } first) return;
        var heirlooms = new Heirlooms();
        Build(first, BuildingCatalog.SmallTomb);
        heirlooms.Take(first);
        var place = first.Buildings().First(b => b.Type == BuildingCatalog.SmallTomb);

        var second = Start(SecondValley)!;
        heirlooms.GiveTo(second, Heritage.Valley);
        var tomb = Assert.Single(WholesOf(second));
        Assert.Equal((BuildingCatalog.SmallTomb, place.X, place.Y, true, 400), (tomb.Type, tomb.X, tomb.Y, tomb.IsTombFinished, tomb.Lamps));
        Assert.Equal([34, 33], second.MonumentsInView.Where(number => number > 0));
        Assert.True(Cliffs.Images.Contains(second.Map.ImageAt(tomb.X, tomb.Y)!.Value));
        Assert.True(RoyalTombs.IsUnderCliff(second, tomb.X, tomb.Y + tomb.Size - 1, out var hall) && hall != null);
        // It is not one of those that this mission asks for.
        var life = new CityLife(second, new BuildingModels(), seed: 1);
        Assert.True(life.Site.Allows(BuildingCatalog.MediumTomb));
        Assert.Equal(0, second.Monument);

        Build(second, BuildingCatalog.MediumTomb);
        heirlooms.Take(second);
        var third = Start(ThirdValley)!;
        heirlooms.GiveTo(third, Heritage.Valley);
        Assert.Equal([BuildingCatalog.SmallTomb, BuildingCatalog.MediumTomb], TypesOf(third));
        Build(third, BuildingCatalog.LargeTomb);
        heirlooms.Take(third);
        var last = Start(LastValley)!;
        heirlooms.GiveTo(last, Heritage.Valley);
        Assert.Equal([BuildingCatalog.SmallTomb, BuildingCatalog.MediumTomb, BuildingCatalog.LargeTomb], TypesOf(last));
        // A mission that is not in the valley gets nothing.
        var elsewhere = Start(ThirdValley)!;
        heirlooms.GiveTo(elsewhere, Heritage.None);
        Assert.Empty(WholesOf(elsewhere));
    }

    [Fact]
    public void AlexandriaKeepsItsMonuments()
    {
        if (Start(Alexandria) is not { } first) return;
        var heirlooms = new Heirlooms();
        Build(first, BuildingCatalog.Mausoleum);
        heirlooms.Take(first);

        var second = Start(Pharos)!;
        heirlooms.GiveTo(second, Heritage.Alexandria);
        var mausoleum = Assert.Single(WholesOf(second));
        Assert.Equal((BuildingCatalog.Mausoleum, new GameImage("MausCarryover", 201)), (mausoleum.Type, second.Map.ImageAt(mausoleum.X, mausoleum.Y)!.Value));
        Assert.Equal("mausoleum0_extra", second.Map.ImageAt(mausoleum.X - 2, mausoleum.Y)!.Value.Archive);
        Build(second, BuildingCatalog.Pharos);
        Build(second, BuildingCatalog.GreatLibrary);
        heirlooms.Take(second);

        var last = Start(Actium)!;
        heirlooms.GiveTo(last, Heritage.Alexandria);
        Assert.Equal([BuildingCatalog.Mausoleum, BuildingCatalog.GreatLibrary, BuildingCatalog.Pharos], TypesOf(last));
        Assert.All(WholesOf(last).Skip(1), whole => Assert.True(AlexandrianWorks.IsDone(whole)));

        // It is the same once saved, and the mausoleum of this mission may still be built.
        string path = Path.GetTempFileName();
        last.Save(path);
        var again = SavedCity.Load(path)!;
        File.Delete(path);
        var library = WholesOf(again).Single(b => b.Type == BuildingCatalog.GreatLibrary);
        Assert.Equal(last.Map.ImageAt(library.X, library.Y), again.Map.ImageAt(library.X, library.Y));
        Assert.Equal(AlexandrianMonument.Library.ImageAt(0, AlexandrianMonument.Library.Finished), again.Map.ImageAt(library.X, library.Y));
        Assert.True(new CityLife(again, new BuildingModels(), seed: 1).Site.Allows(Mausoleum.Numbered(27)!.Type));
    }
}
