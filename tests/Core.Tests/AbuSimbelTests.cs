using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;
using static CityLifeTests;

public class AbuSimbelTests
{
    [Fact]
    public void ItIsLaidOutAsInTheOriginal()
    {
        var cells = Construction.CellsOf(BuildTool.For(BuildingCatalog.Find(AbuSimbel.Type)!), 0, 0).ToArray();
        Assert.Equal(14 * 9 + 2 * 36, cells.Length);
        Assert.Equal((cells.Length, 56), (cells.Distinct().Count(), AbuSimbel.Finished));
        Assert.Equal(70 + Cliffs.Images.Length, AbuSimbel.ImagesFor([37]).Count());
        Assert.Empty(AbuSimbel.ImagesFor([36]));
        Assert.Equal(24391, AbuSimbel.Rough.ToNumber());
        Assert.Equal(AbuSimbel.Rough, GameImage.FromNumber(24391));
    }

    [Fact]
    public void TheWorkersGoWhereTheyDoInTheOriginal()
    {
        Assert.Equal((512, -30, CliffAct.Walk, 5), AbuSimbel.PlaceIn(0, 0));
        Assert.Equal((272, -7, CliffAct.Build, 6), AbuSimbel.PlaceIn(0, 60));
        Assert.Equal((272, -7, CliffAct.Climb, 0), AbuSimbel.PlaceIn(1, 0)); // goes on from the first scaffold
        Assert.Equal((199, -397, CliffAct.Measure, 6), AbuSimbel.PlaceIn(12, 50 * 8));
        Assert.Equal((430, -86, CliffAct.Carve, 2), AbuSimbel.PlaceIn(43, 50)); // on the way back to the ground
        // Every scaffold goes up and comes down once, and every part ends with its last look.
        var changes = Enumerable.Range(0, AbuSimbel.Finished).Select(AbuSimbel.ScaffoldOf).OfType<(int Scaffold, bool Stands)>().ToArray();
        Assert.Equal(Enumerable.Range(0, 12), changes.Where(each => each.Stands).Select(each => each.Scaffold).Order());
        Assert.Equal((24, 24), (changes.Length, changes.Distinct().Count()));
        var steps = Enumerable.Range(0, AbuSimbel.Finished).Where(stage => AbuSimbel.ScaffoldOf(stage) == null).GroupBy(AbuSimbel.PartOf).ToDictionary(group => group.Key, group => group.Count());
        Assert.Equal((6, 6, 2, 9, 9), (steps[11], steps[12], steps[13], steps[14], steps[15]));
    }

    [Fact]
    public void CarpentersAndMasonsTakeTurnsToCutItFromTheCliff()
    {
        const int x = 8, y = 26;
        var start  = Village().City;
        int border = (CityMap.GridSize - 40) / 2;
        BitConverter.TryWriteBytes(start.File[75].AsSpan(1288), (short)37);
        start.File[75][1032 + 6 * 2] = 1; // it is not the first mission, which allows only what its lessons teach
        for (int row = y - 12; row < y + 11; row++)
            for (int column = x - 6; column < x + 4; column++)
                BitConverter.TryWriteBytes(start.File[10].AsSpan(((row + border) * CityMap.GridSize + column + border) * 4), (int)(Terrain.Rock | Terrain.Cliff));
        var city = SavedCity.From(start.File)!;
        var life = new CityLife(city, CityModels, seed: 1);
        var construction = new Construction(city.Map, CityModels, city) { Rules = new TestRules { IsOccupied = life.Site.IsOccupied } };
        construction.Settled += life.Site.OnBuilt;
        life.Changed         += construction.Forget;
        var scene = new CityScene(city, CityModels, new Random(1));
        var works = new AbuSimbelWorks(scene, null!, null!);
        var news  = new List<string>();
        life.Told += each => news.Add(each.Text);
        Building Whole() => works.All.Single();
        string Report() => string.Join(",", life.Records.ReportOn(x, y).Text[0].Parts.OfType<GameTextLine>().Select(line => line.Line));

        Assert.Equal((true, true, true), (life.Site.Allows(AbuSimbel.Type), life.Site.Allows(BuildingCatalog.StonemasonsGuild), life.Site.Allows(BuildingCatalog.CarpentersGuild)));
        Assert.Equal(BuildResult.NotInCliff, Place(construction, AbuSimbel.Type, 28, 26));
        Assert.Equal(BuildResult.Done, Place(construction, AbuSimbel.Type, x, y));
        Assert.Equal((16, 0, false), (city.Buildings().Count(b => b.Type == AbuSimbel.Type), works.ProgressOf(Whole()), life.Site.Allows(AbuSimbel.Type)));
        construction.Undo();
        Assert.Equal((0, true), (city.Buildings().Count(b => b.Type == AbuSimbel.Type), Cliffs.Has(city.Map, x, y)));
        Assert.Equal(BuildResult.Done, Place(construction, AbuSimbel.Type, x, y));

        construction.Preview(BuildTool.Road, (16, y - 1), (20, y - 1));
        Assert.Equal(BuildResult.Done, construction.Commit());
        Assert.Equal("16", Report());
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.CarpentersGuild, 18, 14));

        var (reports, workers, together) = (new HashSet<string>(), new HashSet<int>(), 0);
        for (int day = 0; day < 4 * 12 * 16 && !AbuSimbelWorks.IsDone(Whole()); day++)
        {
            Run();
            reports.Add(Report());
            // The original takes some years, so most of each piece of work is skipped here.
            foreach (var each in city.Figures().Where(f => f.IsHidden && f.Wait > 60 && f.Target == Whole().Id).ToArray())
            {
                var worker = each;
                worker.Wait = 60;
            }
            var up = life.View.VisibleFigures().Where(f => f.Perch != null).ToArray();
            together = Math.Max(together, up.Length);
            foreach (var each in up) workers.Add(city.Figure(each.Id).Type);
            Assert.Equal(works.Scaffolds().Count(), life.View.VisibleRamps().Count());
            if (reports.Contains("14") && !city.Buildings().Any(b => b.Type == BuildingCatalog.StonemasonsGuild))
            {
                Assert.Equal((12, 21), (works.Scaffolds().Count(), works.ProgressOf(Whole())));
                Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StonemasonsGuild, 18, 17));
            }
        }
        Assert.True(AbuSimbelWorks.IsDone(Whole()), $"{works.ProgressOf(Whole())}% {string.Join(";", reports)}");
        Assert.Superset(new HashSet<string> { "14", "141" }, reports);
        Assert.Equal((1, 2), (together, workers.Count)); // one at a time
        Assert.Equal(("142", 0, "abu_simbel_congratulations"), (Report(), works.Scaffolds().Count(), Assert.Single(news)));
        Assert.Equal(AbuSimbel.ImageOf(14, 9), city.Map.ImageAt(x - 2, y + 6));
        Assert.True(city.Buildings().Where(b => b.Type == AbuSimbel.Type).All(part => part.CliffStage == 56));

        void Run()
        {
            for (int i = 0; i < SavedCity.StepsPerDay; i++)
            {
                (city.Funds, city.Health) = (5000, 50);
                foreach (var each in city.Buildings())
                {
                    var building = each;
                    (building.FireRisk, building.DamageRisk) = (0, 0);
                    if (building.Type is not (BuildingCatalog.StonemasonsGuild or BuildingCatalog.CarpentersGuild)) continue;
                    (building.Workers, building.Misfortune) = (CityModels[building.Type].Employees, 0);
                    if (building.Type == BuildingCatalog.CarpentersGuild) (building.Goods, building.Progress) = (200, 400);
                }
                life.Advance();
            }
        }
    }
}
