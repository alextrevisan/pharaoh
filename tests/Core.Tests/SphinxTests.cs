using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;
using static CityLifeTests;

public class SphinxTests
{
    [Fact]
    public void ThePiecesChangeOneAtATimeAsInTheOriginal()
    {
        string At(int stage) => string.Concat(Enumerable.Range(0, 3).Select(piece => Sphinx.FileAt(piece, stage)[6]));
        Assert.Equal(["111", "211", "221", "222", "322", "332", "333", "433", "443", "444", "544", "554", "555", "655", "665", "666"], Enumerable.Range(1, 16).Select(At));
        Assert.Equal(new GameImage("sphinx1a", 201), Sphinx.Rough);
        Assert.Equal(18, Sphinx.ImagesFor([4, 21]).Count());
        Assert.Empty(Sphinx.ImagesFor([4, 22]));
    }

    [Fact]
    public void SomeoneAtWorkGoesToTheEndOfHisWayAndBack()
    {
        // The second task: five places, a hundred steps in each and fifty to the next one.
        Assert.Equal((189 - 258, 123 - 142, (int?)null), Sphinx.PlaceIn(1, 0));
        Assert.Equal((189 - 248, 123 - 138), (Sphinx.PlaceIn(1, 125).X, Sphinx.PlaceIn(1, 125).Y));
        Assert.NotNull(Sphinx.PlaceIn(1, 125).Side);
        Assert.Equal((189 - 175, 123 - 191, (int?)null), Sphinx.PlaceIn(1, 600));
        Assert.Equal((189 - 197, 123 - 169, (int?)null), Sphinx.PlaceIn(1, 760));
        for (int task = 0; task < 22; task++)
            for (int step = 0; step < 3000; step += 7) Sphinx.PlaceIn(task, step);
    }

    [Fact]
    public void ASphinxIsCarvedByMasonsAndCarpenters()
    {
        const int x = 21, y = 20;
        var start = Village().City;
        BitConverter.TryWriteBytes(start.File[75].AsSpan(1288), (short)Sphinx.Number);
        start.File[75][1032 + 6 * 2] = 1; // work camps, as in any mission after the first
        var city = SavedCity.From(start.File)!;
        var life = new CityLife(city, CityModels, seed: 1);
        var construction = new Construction(city.Map, CityModels, city) { Rules = new TestRules { IsOccupied = life.Site.IsOccupied } };
        construction.Settled += life.Site.OnBuilt;
        life.Changed         += construction.Forget;
        var news = new List<string>();
        life.Told += each => news.Add(each.Text);
        Building[] Pieces() => city.Buildings().Where(b => b.Type == Sphinx.Type).ToArray();
        string Look(SavedCity of) => string.Join(" ", Enumerable.Range(0, 3).Select(i => of.Map.ImageAt(x + 6 * i, y + 5)).Select(image => $"{image?.Archive}.{image?.Index}"));
        string Report() => string.Join(",", life.Records.ReportOn(x + 7, y + 2).Text[0].Parts.OfType<GameTextLine>().Select(line => line.Line));

        Assert.Equal((true, true, true), (life.Site.Allows(Sphinx.Type), life.Site.Allows(BuildingCatalog.StonemasonsGuild), life.Site.Allows(BuildingCatalog.CarpentersGuild)));
        Assert.Equal(BuildResult.Blocked, Place(construction, Sphinx.Type, x - 1, y)); // over the road
        Assert.Equal(BuildResult.Done, Place(construction, Sphinx.Type, x, y));
        Assert.Equal((3, 1, "sphinx1a.201 sphinx1b.201 sphinx1c.201"), (Pieces().Length, city.SphinxStage, Look(city)));
        Assert.All(Enumerable.Range(0, 18 * 6), i => Assert.Equal(Pieces()[i % 18 / 6].Id, city.BuildingAt(x + i % 18, y + i / 18)));
        Assert.False(life.Site.Allows(Sphinx.Type));
        construction.Undo();
        Assert.Equal((0, 0, 0), (Pieces().Length, city.SphinxStage, city.BuildingAt(x + 7, y)));
        Assert.True(life.Site.Allows(Sphinx.Type));
        Assert.Equal(BuildResult.Done, Place(construction, Sphinx.Type, x, y));

        Assert.Equal("14", Report());
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StonemasonsGuild, 18, 17));
        Assert.Equal("16", Report());
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.CarpentersGuild, 18, 6));
        var reports = new HashSet<string>();
        int most = 0, halfway = -1, last = 1;
        for (int day = 0; day < 6 * 12 * 16 && city.SphinxStage < 16; day++)
        {
            foreach (var each in city.Buildings())
            {
                var building = each;
                (building.FireRisk, building.DamageRisk) = (0, 0);
            }
            for (int i = 0; i < SavedCity.StepsPerDay; i++)
            {
                foreach (var each in city.Buildings().Where(b => b.Type is BuildingCatalog.StonemasonsGuild or BuildingCatalog.CarpentersGuild))
                {
                    var guild = each;
                    guild.Workers = CityModels[guild.Type].Employees;
                    if (guild.Type == BuildingCatalog.CarpentersGuild) guild.Goods = 400;
                }
                life.Advance();
                Assert.InRange(city.SphinxStage, last, last + 1); // no stage is left out
                last = city.SphinxStage;
            }
            reports.Add(Report());
            most = Math.Max(most, life.View.VisibleFigures().Count(figure => figure.Perch != null));
            if (city.SphinxStage == 9) halfway = city.Monument;
        }
        Assert.Equal((16, 20, 13), (city.SphinxStage, city.Monument, halfway));
        Assert.Equal(["sphinx_congratulations"], news);
        Assert.InRange(most, 2, 3);
        Assert.Superset(new HashSet<string> { "45", "46", "47", "48" }, reports);
        Assert.Equal("sphinx6a.201 sphinx6b.201 sphinx6c.201", Look(city));

        string path = Path.GetTempFileName();
        city.Save(path);
        var again = SavedCity.Load(path)!;
        File.Delete(path);
        Assert.Equal((16, Look(city)), (again.SphinxStage, Look(again)));
    }
}
