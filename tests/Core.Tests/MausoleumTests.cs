using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;
using static CityLifeTests;

public class MausoleumTests
{
    [Fact]
    public void ItIsLaidOutAsInTheOriginal()
    {
        var parts = Mausoleum.Parts;
        Assert.Equal((116, 22 * 8), (parts.Count, parts.Sum(part => part.Size * part.Size)));
        // No cell belongs to two parts.
        Assert.Equal(22 * 8, Construction.CellsOf(BuildTool.For(BuildingCatalog.Find(BuildingCatalog.Mausoleum)!), 0, 0).Distinct().Count());
        // Some rows of the table of the original.
        foreach (var (i, kind, x, y) in new[] { (3, 0, 14, 2), (18, 4, 0, 7), (19, 4, 1, 7), (30, 4, 10, 6), (39, 4, 18, 6), (45, 5, 5, 6), (67, 5, 17, 1), (79, 5, 21, 4), (83, 11, 20, 2),
            (90, 12, 21, 5), (99, 8, 15, 0), (100, 9, 2, 7), (109, 6, 20, 0), (113, 7, 21, 0), (114, 7, 19, 7) })
            Assert.Equal((i, kind, x, y), (i, (int)parts[i].Kind, parts[i].X, parts[i].Y));
        Assert.Equal([4, 18, 113, 115], Enumerable.Range(0, 116).Where(i => parts[i].IsStaked));
        // Each corner of each piece has its own four stones.
        Assert.Equal([(0, 20), (1, 43), (2, 22), (3, 45)], Enumerable.Range(0, 116).Where(i => parts[i].Piece == 0).Select(i => (parts[i].Corner, i)).Order());
        Assert.Equal(16, parts.Count(part => part.Piece != null));
        Assert.Equal(Enumerable.Range(0, 16), Enumerable.Range(0, 4).SelectMany(Mausoleum.StonesFrom).Order());
    }

    [Fact]
    public void PeasantsMasonsAndCarpentersBuildIt()
    {
        const int x = 10, y = 31, border = (CityMap.GridSize - 40) / 2;
        var start = Village().City;
        BitConverter.TryWriteBytes(start.File[75].AsSpan(1288), (short)3);
        BitConverter.TryWriteBytes(start.File[75].AsSpan(1290), (short)26);
        start.File[75][1032 + 6 * 2] = 1; // work camps, as in any mission after the first
        for (int row = y; row < 40; row++) // the road ends before it
        {
            int cell = (row + border) * CityMap.GridSize + 20 + border;
            BitConverter.TryWriteBytes(start.File[7].AsSpan(cell * 4), 14253 + 321);
            BitConverter.TryWriteBytes(start.File[10].AsSpan(cell * 4), (int)Terrain.Groundwater);
        }
        var city = SavedCity.From(start.File)!;
        var life = new CityLife(city, CityModels, seed: 1);
        var construction = new Construction(city.Map, CityModels, city) { Rules = new TestRules { IsOccupied = life.Site.IsOccupied, HasSandstoneForMausoleum = () => life.Site.HasSandstoneForMausoleum } };
        construction.Settled += life.Site.OnBuilt;
        life.Changed         += construction.Forget;
        var scene   = new CityScene(city, CityModels, new Random(1));
        var storage = new Storage(scene);
        var works   = new Mausoleums(scene, null!, storage, null!);
        var news    = new List<string>();
        life.Told += each => news.Add(each.Text);
        int type = Mausoleum.Numbered(26)!.Type;
        BuildResult Mark() => Place(construction, type, x, y);
        Building Whole() => works.All.Single();
        int Stock() => storage.StockOf(BuildingCatalog.Sandstone);
        string Look(SavedCity of) => string.Join(" ", Enumerable.Range(0, 4).Select(i => of.Map.ImageAt(x + 2 + 4 * i, y + 5)).Select(image => $"{image?.Archive}.{image?.Index}"));
        string Report() => string.Join(",", life.Records.ReportOn(x + 7, y + 3).Text[0].Parts.OfType<GameTextLine>().Select(line => line.Line));

        Assert.Equal((true, false, true, true), (life.Site.Allows(type), life.Site.Allows(Mausoleum.Numbered(25)!.Type), life.Site.Allows(BuildingCatalog.StonemasonsGuild), life.Site.Allows(BuildingCatalog.CarpentersGuild)));
        Assert.Equal(BuildResult.NoSandstoneForMausoleum, Mark());
        for (int i = 0; i < 8; i++) Place(construction, BuildingCatalog.StorageYard, 3 + i * 4 % 16, 22 + i / 4 * 4);
        foreach (var each in city.Buildings().Where(b => b.Type == BuildingCatalog.StorageSpace).Take(60))
        {
            var space = each;
            (space.Stored, space.Goods) = (BuildingCatalog.Sandstone, 400);
        }
        Assert.Equal(BuildResult.Blocked, Place(construction, type, x, y - 1)); // over the road
        Assert.Equal(BuildResult.Done, Mark());
        Assert.Equal((0, 116, 1, 4), (Stock(), city.Buildings().Count(b => b.Type == BuildingCatalog.Mausoleum), (int)Whole().MonumentSize, works.ProgressOf(Whole())));
        Assert.Equal("maus1_1a.201 maus1_1b.201 maus1_1c.201 maus1_1d.201", Look(city));
        Assert.False(life.Site.Allows(type));
        // Undoing it gives the sandstone back.
        construction.Undo();
        Assert.Equal((24000, 0, true), (Stock(), city.Buildings().Count(b => b.Type == BuildingCatalog.Mausoleum), life.Site.Allows(type)));
        Assert.Equal(BuildResult.Done, Mark());

        Assert.Equal("13", Report());
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StorageYard, 22, 7)); // the others are far from the roads
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.WorkCamp, 18, 14));
        Assert.Equal("14", Report());
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StonemasonsGuild, 18, 17));
        var (reports, looks) = (new HashSet<string>(), new HashSet<string>());
        int brought = 0, halfway = -1;
        for (int day = 0; day < 6 * 12 * 16 && !works.IsDone(Whole()); day++)
        {
            int before = Stock();
            Run();
            brought += Math.Max(0, before - Stock());
            reports.Add(Report());
            looks.UnionWith(Look(city).Split(' '));
            var ready = Whole().MausoleumWorks;
            var walls = city.Buildings().Where(b => b.Type == BuildingCatalog.Mausoleum && b.Level < 4).ToArray();
            // One thing after the other.
            if ((ready & MausoleumWorks.LowerHalf) == 0) Assert.All(walls, wall => Assert.Equal(0u, wall.Stones >> 8));
            Assert.All(walls, wall => Assert.True((ready & Mausoleum.ScaffoldOf(wall.Level)) != 0 || wall.Stones <= 255));
            if ((ready & MausoleumWorks.Walls) == 0) Assert.All(city.Buildings().Where(b => b.Type == BuildingCatalog.Mausoleum && b.Level > 3), part => Assert.InRange(part.PartStage, 0, 1));
            // The guild comes only when it is asked for.
            if (Mausoleums.NeedsScaffolds(Whole()) && !city.Buildings().Any(b => b.Type == BuildingCatalog.CarpentersGuild))
            {
                Assert.Equal("16", Report());
                Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.CarpentersGuild, 18, 6));
            }
            if (halfway < 0 && (ready & MausoleumWorks.AllScaffolds) != 0) halfway = works.ProgressOf(Whole());
        }
        Assert.True(works.IsDone(Whole()), $"{works.ProgressOf(Whole())}% {Whole().MausoleumWorks} {Report()}");
        Assert.Equal((100, 14), (works.ProgressOf(Whole()), city.Monument));
        Assert.InRange(halfway, 40, 60);
        Assert.Equal(["mausoleum_congratulations"], news);
        Assert.Superset(new HashSet<string> { "59", "60" }, reports);
        Assert.InRange(brought, 64 * 400, 68 * 400); // one load for each stone
        Assert.Equal(from piece in "abcd" from stage in "123" select $"maus1_{stage}{piece}.201", looks.Order().OrderBy(look => look[7])); // each piece by itself
        Assert.Equal("maus1_3a.201 maus1_3b.201 maus1_3c.201 maus1_3d.201", Look(city));

        string path = Path.GetTempFileName();
        city.Save(path);
        var again = SavedCity.Load(path)!;
        File.Delete(path);
        Assert.Equal(Look(city), Look(again));
        foreach (var (at, index) in new[] { ((0, 0), 200), ((4, 0), 201), ((18, 0), 202), ((21, 7), 203), ((2, 0), 204), ((2, 7), 206), ((19, 1), 213), ((19, 2), 212), ((19, 5), 208), ((19, 6), 209) })
            Assert.Equal(new GameImage("mausoleum1_extra", index), again.Map.ImageAt(x + at.Item1, y + at.Item2));

        void Run()
        {
            foreach (var each in city.Buildings().Where(b => b.Type == BuildingCatalog.StorageSpace).TakeLast(3))
            {
                var space = each;
                (space.Stored, space.Goods) = (BuildingCatalog.Sandstone, 400);
            }
            for (int i = 0; i < SavedCity.StepsPerDay; i++)
            {
                (city.Funds, city.Health) = (5000, 50);
                foreach (var each in city.Buildings())
                {
                    var building = each;
                    (building.FireRisk, building.DamageRisk) = (0, 0);
                    if (building.Type is BuildingCatalog.StonemasonsGuild or BuildingCatalog.CarpentersGuild or BuildingCatalog.WorkCamp)
                        (building.Workers, building.Goods, building.Misfortune) = (building.Type == BuildingCatalog.StonemasonsGuild ? 12 : building.Type == BuildingCatalog.WorkCamp ? 20 : 8, Math.Max(building.Goods, 100), 0);
                }
                life.Advance();
            }
        }
    }
}
