using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;
using static CityLifeTests;

public class AlexandrianMonumentTests
{
    [Fact]
    public void TheyAreLaidOutAsInTheOriginal()
    {
        var pharos    = Construction.CellsOf(BuildTool.For(BuildingCatalog.Find(228)!), 0, 0).ToArray();
        var caesareum = Construction.CellsOf(BuildTool.For(BuildingCatalog.Find(227)!), 0, 0).ToArray();
        Assert.Equal((37, 37), (pharos.Length, pharos.Distinct().Count()));
        Assert.Equal((225, 225), (caesareum.Length, caesareum.Distinct().Count()));
        Assert.Equal((9, 19), (AlexandrianMonument.Pharos.Finished, AlexandrianMonument.Caesareum.Finished));
        Assert.Equal((10, 100, 5, 100), (AlexandrianMonument.Pharos.ProgressOf(0), AlexandrianMonument.Pharos.ProgressOf(9), AlexandrianMonument.Caesareum.ProgressOf(0), AlexandrianMonument.Caesareum.ProgressOf(19)));
        var library = Construction.CellsOf(BuildTool.For(BuildingCatalog.Find(225)!), 0, 0).ToArray();
        Assert.Equal((140, 140, 25), (library.Length, library.Distinct().Count(), AlexandrianMonument.Library.Parts.Count));
        Assert.Equal((-5, 4, -7, 6), (library.Min(at => at.X), library.Max(at => at.X), library.Min(at => at.Y), library.Max(at => at.Y)));
        Assert.Equal((21, 4, 14, 100), (AlexandrianMonument.Library.Finished, AlexandrianMonument.Library.ProgressOf(1), AlexandrianMonument.Library.ProgressOf(3), AlexandrianMonument.Library.ProgressOf(21)));
        Assert.Equal([35, 29, 29, 35], new[] { 15, 16, 19, 20 }.Select(AlexandrianMonument.Library.MaterialAt));
        // Its files change at stages of their own.
        Assert.Null(AlexandrianMonument.Library.ImageAt(2, 4));
        Assert.Equal(("LibMainb1", "LibMaina1", "LibMainb5", "LibExtra", "LibExtra2"), (FileOf(2, 5), FileOf(3, 6), FileOf(2, 18), FileOf(0, 19), FileOf(0, 20)));
        Assert.Equal((24186, 24213), (AlexandrianMonument.Library.ImageAt(2, 21)!.Value.ToNumber(), AlexandrianMonument.Library.ImageAt(0, 21)!.Value.ToNumber()));
        string FileOf(int part, int stage) => AlexandrianMonument.Library.ImageAt(part, stage)!.Value.Archive;

        // All the stages share the numbers.
        Assert.Equal((24173, 24173), (AlexandrianMonument.Pharos.Rough.ToNumber(), AlexandrianMonument.Pharos.ImageAt(0, 9)!.Value.ToNumber()));
        Assert.Equal(24172, AlexandrianMonument.Caesareum.ImageAt(8, 12)!.Value.ToNumber());
        Assert.Equal(10 + 20 * 9, AlexandrianMonument.ImagesFor([28, 30]).Distinct().Count());
        Assert.Equal((BuildingCatalog.Marble, BuildingCatalog.Granite), (AlexandrianMonument.Caesareum.MaterialAt(17), AlexandrianMonument.Caesareum.MaterialAt(18)));
    }

    [Fact]
    public void EveryRouteLeadsFromOnePlaceToTheNext()
    {
        foreach (var monument in AlexandrianMonument.All)
            for (int stage = monument.FirstStage; stage < monument.Finished; stage++)
            {
                Assert.NotNull(monument.TaskFor(stage, isForCarpenter: false));
                foreach (var task in new[] { false, true }.Select(isForCarpenter => monument.TaskFor(stage, isForCarpenter)).OfType<AlexandrianMonument.Task>())
                {
                    Assert.All(task.Legs, leg => Assert.All(leg.Next, next => Assert.InRange(next, 0, task.Legs.Count - 1)));
                    for (int step = 0; step <= task.Time; step++) Assert.True(monument.PlaceIn(task, step) is { X: > -400 and < 600, Y: > -400 and < 400 }, $"{monument.Number} {stage} {step} {monument.PlaceIn(task, step)}");
                }
            }
        Assert.Equal((63, 65, CliffAct.Wait, 0), AlexandrianMonument.Pharos.WaitingPlace); // on the cell of its door
        Assert.Equal((63, 65, CliffAct.Walk, 2), AlexandrianMonument.Pharos.PlaceIn(AlexandrianMonument.Pharos.TaskFor(0, false)!, 0));
    }

    [Theory]
    [InlineData(228, 28, 10800, 0, "133,134,135,136,137,138,139,140", "lighthouse_congratulations")]
    [InlineData(227, 30, 14400, 800, "123,124,125,126,127,128,129,130,131", "caesareum_congratulations")]
    [InlineData(225, 29, 11200, 0, "114,115,116,117,118,119,120,121", "alex_library_congratulations", 3200)]
    public void MasonsBuildThemWithTheStoneThatPeasantsBring(int type, int number, int marble, int granite, string lines, string message, int copper = 0)
    {
        int x = type == 228 ? 14 : 20, y = type == 225 ? 21 : 20;
        var kind   = AlexandrianMonument.OfType(type)!;
        var start  = Village().City;
        int border = (CityMap.GridSize - 40) / 2;
        BitConverter.TryWriteBytes(start.File[75].AsSpan(1288), (short)number);
        start.File[75][1032 + 6 * 2] = 1; // it is not the first mission, which allows only what its lessons teach
        // Clear ground all around, away from the roads of the village.
        for (int row = 12; row < 34; row++)
            for (int column = 12; column < 29; column++)
                BitConverter.TryWriteBytes(start.File[10].AsSpan(((row + border) * CityMap.GridSize + column + border) * 4), 0);
        if (kind.IsOnRock)
            for (int row = y; row < y + 6; row++)
                for (int column = x; column < x + 6; column++)
                    BitConverter.TryWriteBytes(start.File[10].AsSpan(((row + border) * CityMap.GridSize + column + border) * 4), (int)Terrain.Rock);
        var city = SavedCity.From(start.File)!;
        var life = new CityLife(city, CityModels, seed: 1);
        var construction = new Construction(city.Map, CityModels, city) { Rules = new TestRules { IsOccupied = life.Site.IsOccupied, IsIndestructible = life.Site.IsIndestructible, MonumentAt = life.Site.MonumentAt } };
        construction.Settled += life.Site.OnBuilt;
        life.Changed         += construction.Forget;
        var scene = new CityScene(city, CityModels, new Random(1));
        var storage = new Storage(scene);
        var works = new AlexandrianWorks(scene, null!, null!);
        var news  = new List<string>();
        life.Told += each => news.Add(each.Text);
        Building Whole() => works.All.Single();
        string Report() => string.Join(",", life.Records.ReportOn(Whole().X, Whole().Y).Text[0].Parts.OfType<GameTextLine>().Select(line => line.Line));

        Assert.Equal((true, true, true), (life.Site.Allows(type), life.Site.Allows(BuildingCatalog.StonemasonsGuild), life.Site.Allows(BuildingCatalog.CarpentersGuild)));
        if (kind.IsOnRock) Assert.Equal(BuildResult.NotInCliff, Place(construction, type, 8, 13));
        Assert.Equal(BuildResult.Done, Place(construction, type, x, y));
        Assert.Equal((kind.Parts.Count + (kind.OwnsDoor ? 1 : 0), false), (city.Buildings().Count(b => b.Type == type), life.Site.Allows(type)));
        construction.Undo();
        Assert.Equal((0, true), (city.Buildings().Count(b => b.Type == type), life.Site.Allows(type)));
        Assert.Equal(BuildResult.Done, Place(construction, type, x, y));
        construction.Preview(BuildTool.Clear, (x, y), (x, y));
        Assert.Equal(kind.IsOnRock ? BuildResult.Indestructible : BuildResult.Done, kind.IsOnRock ? construction.Commit() : BuildResult.Done);
        construction.Cancel();

        for (int i = 0; i < SavedCity.StepsPerDay; i++) life.Advance();
        Assert.Equal("13", Report()); // they come by any ground
        int road = y + kind.Door.Y + (kind.OwnsDoor ? 1 : 0);
        construction.Preview(BuildTool.Road, (13, road), (24, road));
        Assert.Equal(BuildResult.Done, construction.Commit());
        Assert.Equal("13", Report());
        foreach (var (guild, at) in new[] { (BuildingCatalog.WorkCamp, (13, road + 1)), (BuildingCatalog.StonemasonsGuild, (15, road + 1)), (BuildingCatalog.CarpentersGuild, (17, road + 1)), (BuildingCatalog.StorageYard, (19, road + 1)) })
            Assert.Equal(BuildResult.Done, Place(construction, guild, at.Item1, at.Item2));

        var workplaces = city.Buildings().Where(b => b.Type is BuildingCatalog.StonemasonsGuild or BuildingCatalog.CarpentersGuild or BuildingCatalog.WorkCamp or BuildingCatalog.StorageYard).ToArray();
        var yard = workplaces.Single(b => b.Type == BuildingCatalog.StorageYard);
        int[] used = new int[BuildingCatalog.Marble + 1];
        var (reports, together) = (new List<string>(), 0);
        for (int day = 0; day < 4 * 12 * 16 && !AlexandrianWorks.IsDone(Whole()); day++)
        {
            for (int i = 0; i < SavedCity.StepsPerDay; i++) Step(hasStone: reports.Contains("26"));
            if (reports.LastOrDefault() != Report()) reports.Add(Report());
            together = Math.Max(together, life.View.VisibleFigures().Count(f => f.Perch != null));
            foreach (var each in city.Figures().Where(f => f.IsHidden && f.Wait > 10 && f.Target == Whole().Id).ToArray())
            {
                var worker = each;
                worker.Wait = 10;
            }
        }
        Assert.True(AlexandrianWorks.IsDone(Whole()), $"{works.ProgressOf(Whole())}% {string.Join(";", reports)}");
        Assert.Contains("26", reports); // the mason waits for marble
        Assert.Equal(lines.Split(','), reports.Where(line => lines.Split(',').Contains(line)).Distinct());
        Assert.Equal((marble, granite, copper), (used[BuildingCatalog.Marble], used[BuildingCatalog.Granite], used[BuildingCatalog.Copper]));
        Assert.Equal((1, message, 100, true), (together, Assert.Single(news), works.ProgressOf(Whole()), Whole().IsMonumentDone));
        Assert.Equal(kind.ImageAt(kind.Parts.Count - 1, kind.Finished), city.Map.ImageAt(x + kind.Parts[^1].X, y + kind.Parts[^1].Y));
        string path = Path.GetTempFileName();
        city.Save(path);
        var again = SavedCity.Load(path)!;
        File.Delete(path);
        Assert.Equal(city.Map.ImageAt(x, y), again.Map.ImageAt(x, y)); // the file comes from the stage

        void Step(bool hasStone)
        {
            (city.Funds, city.Health) = (5000, 50);
            foreach (var each in workplaces)
            {
                var building = each;
                (building.Workers, building.Misfortune, building.FireRisk, building.DamageRisk) = (CityModels[building.Type].Employees, 0, 0, 0);
                if (building.Type == BuildingCatalog.CarpentersGuild) (building.Goods, building.Progress) = (200, 400);
            }
            var materials = new[] { BuildingCatalog.Marble, BuildingCatalog.Granite, BuildingCatalog.Copper };
            foreach (int material in materials)
                if (hasStone && storage.StockOf(yard, material) < 400) storage.Add(yard, material, 800 - storage.StockOf(yard, material));
            var before = materials.Select(material => storage.StockOf(yard, material)).ToArray();
            life.Advance();
            for (int i = 0; i < materials.Length; i++) used[materials[i]] += Math.Max(0, before[i] - storage.StockOf(yard, materials[i]));
        }
    }
}
