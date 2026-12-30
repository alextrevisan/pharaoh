using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;
using static CityLifeTests;

public class MonumentsTests
{
    [Theory]
    [InlineData(18, 55, 5, 9)]
    [InlineData(19, 121, 5, 11)]
    public void PeasantsAndBricklayersBuildAMastaba(int number, int blocks, int halfway, int finished)
    {
        const int bricks = 12, east = 22, north = 14;
        var plan = MonumentPlan.Numbered(number)!;
        var (city, life, construction) = Village();
        BitConverter.TryWriteBytes(city.File[75].AsSpan(1288), (short)number);
        city.Map.Monument = "mastaba";
        BuildResult Mark() => Place(construction, plan.Type, east + plan.Handle.X, north + plan.Handle.Y);
        Building Door() => city.Buildings().First(b => b.Type == BuildingCatalog.Monument);

        Assert.Equal(BuildResult.Done, Mark());
        Assert.Equal(plan.Parts.Count, city.Buildings().Count(b => b.Type == BuildingCatalog.Monument));
        Assert.Equal((blocks, 1), (Door().BlocksLeft, city.Buildings().Count(b => b.Type == BuildingCatalog.MonumentEntry)));
        construction.Undo();
        Assert.DoesNotContain(city.Buildings(), b => b.Type is BuildingCatalog.Monument or BuildingCatalog.MonumentEntry);

        // The parts have numbers in a row, even when there are a few free ones before.
        var between = city.BuildingStore.New(3)!;
        between[0].Delete();
        Mark();
        Assert.Equal(Enumerable.Range(Door().Id, plan.Parts.Count), city.Buildings().Where(b => b.Type == BuildingCatalog.Monument).Select(b => b.Id));
        Assert.Equal(Door().Id, city.Buildings().Single(b => b.Type == BuildingCatalog.MonumentEntry).Site);
        foreach (var each in between) each.Delete();
        var news = new List<string>();
        life.Told += each => news.Add(each.Text);
        bool IsOpen() => (city.Map.TerrainAt(east + 1, north + 1) & Terrain.OpenSite) != 0;
        Assert.True(IsOpen());
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.WorkCamp, 18, 14));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.BricklayersGuild, 18, 18));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StorageYard, 17, 22));
        for (int day = 0; day < 24 * 16 && Door().Stage > 1; day++) SafeDay();
        Assert.Equal((0, 0), (Door().Stage, city.Ratings.Monument));
        Assert.False(IsOpen());
        Assert.Equal("mastaba", city.Map.ImageAt(east + 1, north + 1)!.Value.Archive);

        int brought = 0;
        bool wasStill = false, wasMoving = false, wasAbove = false;
        var storage = new Storage(new CityScene(city, CityModels, new Random(1)));
        var yard    = city.Buildings().Single(b => b.Type == BuildingCatalog.StorageYard);
        for (int day = 0; day < 12 * 12 * 16 && Door().BlocksLeft > 0; day++)
        {
            if (storage.StockOf(yard, bricks) < 400)
            {
                var space = storage.SpacesOf(yard).First();
                brought += 400 - space.Goods;
                (space.Stored, space.Goods) = (bricks, 400);
            }
            SafeDay();
            foreach (var each in city.Figures().Where(f => f.Type == Monuments.Bricklayer))
            {
                Assert.InRange(each.Image, 6099, 6458); // what comes next are the horses of the chariots
                wasStill |= each.Image is >= 6387 and < 6395;
                wasMoving |= each.Image >= 6403;
            }
            if (life.View.VisibleFigures().FirstOrDefault(f => f.Layers > 1) is { Layers: > 1 } above)
            {
                wasAbove = true;
                Assert.Contains(city.Buildings(), b => b.Type == BuildingCatalog.Monument && (b.X, b.Y + 1) == above.Blocks);
            }
            if (Door().BlocksLeft == blocks / 2 - 1) Assert.Equal(halfway, city.Ratings.Monument);
        }
        Assert.Equal((0, finished), (Door().BlocksLeft, city.Ratings.Monument));
        Assert.True(wasStill && wasMoving && wasAbove);
        Assert.True(Door().IsAnnounced);
        Assert.Equal(["mastaba_congratulations"], news);
        Assert.InRange(brought, blocks * 200, (blocks + 5) * 200 + 400);
        Assert.DoesNotContain(city.Buildings(), b => b.Type == BuildingCatalog.MonumentEntry);
        // Nobody needs a way in any more, but tomb robbers can still get to it.
        var scene = new CityScene(city, CityModels, new Random(1));
        var ways  = MonumentsOf(scene, new Walking(scene), new Storage(scene)).Pyramids.WaysTo(Paths.DistancesFrom(city.Map, (20, 10)));
        Assert.Equal(Door().Id, Assert.Single(ways).Door.Id);
        Assert.False(life.Site.Allows(plan.Type));

        // Without marshals nor architects the village would not last.
        void SafeDay()
        {
            foreach (var each in city.Buildings())
            {
                var building = each;
                (building.FireRisk, building.DamageRisk) = (0, 0);
            }
            for (int i = 0; i < CityClock.StepsPerDay; i++) life.Advance();
        }
    }

    [Fact]
    public void WhoeverWaitsOnAPartInASaveOfTheOriginalStaysThere()
    {
        const int west = 22, north = 14;
        var plan = Mastaba.Small;
        var (city, _, construction) = Village();
        BitConverter.TryWriteBytes(city.File[75].AsSpan(1288), (short)plan.Number);
        city.Map.Monument = "mastaba";
        Assert.Equal(BuildResult.Done, Place(construction, plan.Type, west + plan.Handle.X, north + plan.Handle.Y));
        var part = city.Buildings().First(b => b.Type == BuildingCatalog.Monument && b.Level == 0);
        part.Stage = (byte)GroundStage.Laying;
        var life   = new CityLife(city, CityModels, seed: 1);
        var layer  = city.FigureStore.New()!.Value;
        layer.Type = Monuments.Bricklayer;
        city.FigureStore.Move(layer, (part.X, part.Y));
        layer.Action = (FigureAction)11;
        layer.Fine = (147, 2);
        for (int step = 0; step < 100; step++) life.Advance();
        Assert.Equal((true, part.Id, (part.X * Figure.CellLength, part.Y * Figure.CellLength)), (layer.InUse, layer.Target, layer.Fine));
    }

    [Fact]
    public void TheGroundOfAMastabaIsClearedCellByCellAndPavedPartByPart()
    {
        const int west = 22, north = 14;
        var plan = Mastaba.Small;
        var (city, _, construction) = Village();
        BitConverter.TryWriteBytes(city.File[75].AsSpan(1288), (short)plan.Number);
        city.Map.Monument = "mastaba";
        var before = Images();
        Assert.Equal(BuildResult.Done, Place(construction, plan.Type, west + plan.Handle.X, north + plan.Handle.Y));

        // The ground stays as it was, between four stakes.
        var stakes = new[] { (0, 0), (3, 0), (0, 9), (3, 9) };
        Assert.All(stakes, at => Assert.Equal(plan.Stake, Images()[at]));
        Assert.All(before.Keys.Except(stakes), at => Assert.Equal(before[at], Images()[at]));

        var parts = city.Buildings().Where(b => b.Type == BuildingCatalog.Monument).OrderBy(b => b.Id).ToArray();
        var work  = new Groundwork(new CityScene(city, CityModels, new Random(1)), plan, parts);
        // From the door on, never two people in the same part.
        var taken = new HashSet<(int X, int Y)>();
        foreach (var expected in new[] { (2, 4), (2, 3), (1, 4), (1, 3), (2, 6), (1, 6) })
        {
            var next = work.NextCell(taken)!.Value;
            Assert.Equal(expected, (next.X - west, next.Y - north));
            taken.Add(next);
        }
        Work(2, 4);
        Assert.Equal([(2, 4)], Bare());
        Work(3, 0); // with its stake goes the grass around it
        Assert.Equal([(2, 0), (2, 1), (2, 4), (3, 0), (3, 1)], Bare());
        while (parts.Any(part => part.Stage < (byte)GroundStage.Cleared || part.ReadyCells != 15)) WorkOnNext();
        Assert.Equal(plan.Columns * plan.Rows, Bare().Count());

        Work(2, 4);
        Assert.Equal([366, 360, 364, 362], Paving((2, 4), (3, 4), (2, 5), (3, 5)));
        Work(2, 3);
        Work(1, 4);
        Assert.Equal([366, 360, 370], Paving((2, 2), (3, 2), (2, 4)));
        Assert.True(Groundwork.IsUnderWay(parts));
        for (int i = 3; i < plan.Parts.Count; i++) WorkOnNext();
        Assert.False(Groundwork.IsUnderWay(parts));
        Assert.Equal([366, 360, 364, 362, 361, 365], Paving((0, 0), (3, 0), (0, 9), (3, 9), (3, 5), (0, 5)));
        Assert.Equal((Terrain)0, city.Map.TerrainAt(west, north) & Terrain.OpenSite);

        Dictionary<(int X, int Y), GameImage> Images() => (from x in Enumerable.Range(0, plan.Columns) from y in Enumerable.Range(0, plan.Rows) select (X: x, Y: y))
            .ToDictionary(at => at, at => city.Map.ImageAt(west + at.X, north + at.Y)!.Value);
        IEnumerable<(int X, int Y)> Bare() => Images().Where(cell => Enumerable.Range(0, 8).Select(MonumentPlan.Dirt).Contains(cell.Value)).Select(cell => cell.Key).Order();
        IEnumerable<int> Paving(params (int X, int Y)[] cells) => cells.Select(at => Images()[at].Index);
        void Work(int x, int y) => work.Work((west + x, north + y));
        void WorkOnNext() => work.Work(work.NextCell(new HashSet<(int X, int Y)>())!.Value);
    }

    [Fact]
    public void TheMediumSteppedPyramidIsLaidOutAsInTheOriginal()
    {
        var plan = (Pyramid)MonumentPlan.Numbered(9)!;
        Assert.Equal((12, 12, 36, 336, (4, 4)), (plan.Columns, plan.Rows, plan.Parts.Count, plan.Blocks, plan.Handle));
        Assert.Equal([(4, 4), (6, 6), (2, 2), (8, 2), (2, 4), (8, 8), (0, 0), (10, 10)], new[] { 0, 3, 4, 7, 8, 15, 16, 35 }.Select(part => plan.Parts[part]));
        Assert.Equal([18, 12, 6], new[] { 3, 4, 16 }.Select(plan.HeightOf));
        Assert.Equal([Pyramid.NorthWest, Pyramid.NorthEast, Pyramid.West, Pyramid.South, Pyramid.SouthEast], new[] { 16, 21, 22, 31, 35 }.Select(plan.DirectionOf));
        Assert.Equal(21, plan.Pivot);
        // Ramps cover the part in front: the next row of parts, or the one after for the nearest corner.
        Assert.Equal([(313, 2), (321, 4)], new[] { plan.RampOf(29, 5)!.Value, plan.RampOf(35, 4)!.Value }.Select(ramp => (ramp.Image.Index, ramp.Rows)));
        Assert.Null(plan.RampOf(6, 8)); // out of sight
        // The steps that others will cover have two kinds of blocks, and the last one of a part has a side.
        Assert.Equal([296, 307, 240, 247], new[] { plan.BlocksOf(0, 1, 0), plan.BlocksOf(0, 12, 1), plan.BlocksOf(0, 18, 0), plan.BlocksOf(17, 6, 0) }.Select(image => image.Index));
    }

    [Theory]
    [InlineData(1, 192, 4)]
    [InlineData(2, 444, 10)]
    [InlineData(3, 216, 4)]
    [InlineData(4, 552, 12)]
    [InlineData(5, 1104, 26)]
    [InlineData(6, 1920, 48)]
    [InlineData(7, 3048, 80)]
    [InlineData(10, 720, 20)]
    [InlineData(11, 1320, 36)]
    [InlineData(12, 2184, 60)]
    [InlineData(13, 216, 4)]
    [InlineData(14, 552, 12)]
    [InlineData(15, 1104, 26)]
    [InlineData(16, 1920, 48)]
    [InlineData(17, 3048, 80)]
    public void PyramidsHaveTheBlocksOfTheOriginal(int number, int blocks, int points)
    {
        var plan = MonumentPlan.Numbered(number)!;
        Assert.Equal((blocks, points), (plan.Blocks, plan.Points));
        Assert.Same(plan, MonumentPlan.Of(plan.Archive, plan.Size));
        Assert.Same(plan, MonumentPlan.OfType(plan.Type));
    }

    /// <summary>The ones with a temple by their side also need a way from it to the water, that the masons make when they have no blocks to lay.</summary>
    [Fact]
    public void TheMasonsMakeTheCausewayOfALargePyramid()
    {
        const int west = 4, north = 15, row = north + 9;
        var plan = (Pyramid)MonumentPlan.Numbered(11)!;
        var (city, life, construction) = Village();
        BitConverter.TryWriteBytes(city.File[75].AsSpan(1288), (short)11);
        city.Map.Monument = plan.Archive;
        for (int y = 14; y < 40; y++) city.Map.SetCell(20, y, city.Map.CellAt(3, 20));
        construction.Forget([.. Enumerable.Range(14, 26).Select(y => (20, y))]);
        BuildResult Mark() => Place(construction, plan.Type, west + plan.Handle.X, north + plan.Handle.Y);
        var tool = BuildTool.For(BuildingCatalog.Find(plan.Type)!);

        Assert.Equal(BuildResult.NoWayToWater, Mark());
        Assert.DoesNotContain(construction.FreeCells(tool, west + plan.Handle.X, north + plan.Handle.Y), free => free);
        Assert.DoesNotContain(city.Buildings(), b => b.Type == BuildingCatalog.Monument);

        // The bank has to be in the middle of the last piece.
        void Flood(int from)
        {
            for (int y = 13; y < 40; y++)
                for (int x = 30; x < 40; x++) city.Map.SetCell(x, y, city.Map.CellAt(3, 20) with { Terrain = x >= from ? Terrain.Water : Terrain.Groundwater });
        }
        Flood(32);
        Assert.Equal(BuildResult.NoWayToWater, Mark());
        Flood(31);
        Assert.Equal(20 * 20 + 4 * 4, construction.SiteOf(tool, west + plan.Handle.X, north + plan.Handle.Y).Count());
        Assert.Equal(BuildResult.Done, Mark());
        Assert.Equal(100, city.Buildings().Count(b => b.Type == BuildingCatalog.Monument));
        Assert.Equal([Terrain.OpenSite, Terrain.OpenSite, Terrain.OpenSite | Terrain.Water, (Terrain)0],
            new[] { 24, 30, 31, 32 }.Select(x => city.Map.TerrainAt(x, row) & (Terrain.OpenSite | Terrain.Water | Terrain.Building)).Select((terrain, i) => i == 3 ? terrain & ~Terrain.Water : terrain));
        construction.Undo();
        Assert.Equal(Terrain.Water, city.Map.TerrainAt(31, row));
        Mark();

        foreach (var each in city.Buildings().Where(b => b.Type == BuildingCatalog.Monument))
        {
            var part = each;
            (part.Height, part.Stage) = (plan.HeightOf(part.Level), 1);
            if (part.Level == 0) part.BlocksLeft = 0;
        }
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StonemasonsGuild, 13, 8));
        var news = new List<string>();
        life.Told += each => news.Add(each.Text);
        var made = new List<(int Type, int X)>();
        for (int step = 0; step < 6 * 12 * 16 * CityClock.StepsPerDay && news.Count == 0; step++)
        {
            if (step % CityClock.StepsPerDay == 0)
                foreach (var each in city.Buildings())
                {
                    var building = each;
                    (building.FireRisk, building.DamageRisk) = (0, 0);
                }
            life.Advance();
            foreach (var b in city.Buildings().Where(b => Causeway.Has(b.Type) && !made.Contains((b.Type, b.X)))) made.Add((b.Type, b.X));
            if (made.Count < 4) Assert.NotEqual(38, city.Ratings.Monument);
        }
        Assert.Equal([(218, 24), (219, 26), (219, 28), (220, 30)], made);
        Assert.Equal(["stepped_pyramid_congratulations"], news);
        Assert.Equal(38, city.Ratings.Monument);
        Assert.Equal([420, 422, 422, 424], new[] { 24, 26, 28, 30 }.Select(x => city.Map.ImageAt(x, row)!.Value.Index));
        Assert.Equal(Terrain.Building | Terrain.Water, city.Map.TerrainAt(31, row));
        Assert.Equal(life.Records.ReportOn(west + 8, north + 8).Title, life.Records.ReportOn(28, row).Title);
        Assert.DoesNotContain(city.Buildings(), b => b.Type == BuildingCatalog.MonumentEntry);
    }

    [Fact]
    public void MonumentsCloseTogetherKeepTheirOwnWaysIn()
    {
        var plan = MonumentPlan.Numbered(18)!;
        var (city, life, construction) = Village();
        BitConverter.TryWriteBytes(city.File[75].AsSpan(1288), (short)plan.Number);
        BitConverter.TryWriteBytes(city.File[75].AsSpan(1290), (short)plan.Number);
        city.Map.Monument = "mastaba";
        foreach (int north in new[] { 13, 14 + plan.Rows }) // the way into the first one is beside the second too
            Assert.Equal(BuildResult.Done, Place(construction, plan.Type, 22 + plan.Handle.X, north + plan.Handle.Y));

        var monuments = MonumentsOf(new CityScene(city, CityModels, new Random(1)), null!, null!);
        var doors     = city.Buildings().Where(b => b is { Type: BuildingCatalog.Monument, Level: 0 }).ToArray();
        var entries   = city.Buildings().Where(b => b.Type == BuildingCatalog.MonumentEntry).ToArray();
        Assert.Equal((2, 2), (doors.Length, entries.Length));
        foreach (var entry in entries)
        {
            Assert.Equal(entry.Site, monuments.Pyramids.DoorOf(entry).Id);
            Assert.Contains((entry.X, entry.Y), monuments.Pyramids.CellsOf(monuments.Pyramids.DoorOf(entry)));
            Assert.NotEmpty(life.Records.ReportOn(entry.X, entry.Y).Text);
        }
    }

    /// <summary>The higher steps of a bent pyramid have half the layers, and blocks and ramps of their own.</summary>
    [Fact]
    public void BentPyramidsGetFlatter()
    {
        var plan = (Pyramid)MonumentPlan.Numbered(2)!;
        Assert.Equal([6, 3, 3], Enumerable.Range(0, 3).Select(plan.LayersOf));
        Assert.Equal([1, 6, 7, 9, 13, 15], new[] { 0, 5, 6, 8, 9, 14 }.Select(plan.NextHeight));
        Assert.Equal([15, 9, 6], new[] { 3, 4, 16 }.Select(plan.HeightOf));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9], plan.Ramps.Select(ramp => ramp.Height));
        Assert.Equal([200, 311, 335, 354, 293], new[] { plan.BlocksOf(16, 1, 0), plan.BlocksOf(4, 7, 0), plan.SmoothedOf(4, 2), plan.SmoothedOf(7, 0), plan.SmoothedOf(31, 0) }.Select(image => image.Index));
        Assert.Equal([BuildingCatalog.Stone, BuildingCatalog.Limestone, BuildingCatalog.Limestone], new[] { (0, 9), (0, 13), (16, 1) }.Select(at => plan.MaterialOf(at.Item1, at.Item2)));
        Assert.True(plan.Needs(0, 8, BuildingCatalog.Stone));
        Assert.False(plan.Needs(0, 9, BuildingCatalog.Stone));
        Assert.Equal([6, 9], MonumentPlan.LayersUnder(plan.BlocksOf(4, 7, 0)));
    }

    [Theory]
    [InlineData(8, 11, 120)]
    [InlineData(1, 13, 192)]
    [InlineData(3, 13, 216)]
    [InlineData(13, 13, 216)]
    public void PyramidsNeedTheirMaterialsAndRamps(int number, int finished, int blocks)
    {
        const int east = 22, north = 14;
        var plan = (Pyramid)MonumentPlan.Numbered(number)!;
        var (city, life, construction) = Village();
        BitConverter.TryWriteBytes(city.File[75].AsSpan(1288), (short)number);
        city.Map.Monument = plan.Archive;
        Assert.Equal(BuildResult.Done, Place(construction, plan.Type, east + plan.Handle.X, north + plan.Handle.Y));
        Building Part(int part) => city.Buildings().First(b => b.Type == BuildingCatalog.Monument && b.Level == part);
        Assert.Equal((blocks, 2, 15), (Part(0).BlocksLeft, Part(0).Stage, Part(0).ReadyCells));
        Assert.Equal(4, city.Buildings().Count(b => b is { Type: BuildingCatalog.Monument, Stage: 3, ReadyCells: 0 }));
        var news = new List<string>();
        life.Told += each => news.Add(each.Text);
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.WorkCamp, 18, 14));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StonemasonsGuild, 18, 18));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.BricklayersGuild, 13, 8));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StorageYard, 17, 22));
        var storage = new Storage(new CityScene(city, CityModels, new Random(1)));
        var yard    = city.Buildings().Single(b => b.Type == BuildingCatalog.StorageYard);

        var stages = new HashSet<int>();
        for (int day = 0; day < 40 * 12 * 16 && (Part(0).Stage != 0 || Part(0).BlocksLeft == blocks); day++)
        {
            stages.Add(Part(0).Stage);
            SafeDay();
        }
        Assert.Superset(Enumerable.Range(4, 7).ToHashSet(), stages);

        // Nobody goes over the first layer before the first ramp.
        for (int day = 0; day < 6 * 12 * 16 && Heights().Sum() < plan.Parts.Count; day++) SafeDay();
        for (int day = 0; day < 2 * 16; day++) SafeDay();
        Assert.All(city.Buildings().Where(b => b.Type == BuildingCatalog.Monument), part => Assert.Equal(1, part.Height));
        Assert.Empty(life.View.VisibleRamps());
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.CarpentersGuild, 10, 8));

        int ramps = 0;
        for (int day = 0; day < 60 * 12 * 16 && Part(0).BlocksLeft > 0; day++)
        {
            SafeDay();
            ramps = Math.Max(ramps, city.Buildings().Count(b => b.Type == BuildingCatalog.Monument && b.Ramp > 0));
            Assert.All(plan.Ramps, ramp => Assert.True(Part(ramp.Part).Ramp > 0 || Part(0).BlocksLeft == 0 || Lowest() <= ramp.Height));
        }
        Assert.Equal((0, finished), (Part(0).BlocksLeft, city.Ratings.Monument));
        Assert.Equal(plan.Ramps.Count + plan.Ramps.Count(ramp => ramp.Partner != null), ramps);
        Assert.Equal([$"{plan.Archive.ToLowerInvariant()}_congratulations"], news);
        Assert.Empty(life.View.VisibleRamps());
        Assert.DoesNotContain(city.Buildings(), b => b.Type == BuildingCatalog.MonumentEntry);
        Assert.Equal(6, CityView.LayersUnder(city, Part(0).X, Part(0).Y));

        IEnumerable<int> Heights() => city.Buildings().Where(b => b.Type == BuildingCatalog.Monument).Select(b => b.Height);
        int Lowest() => city.Buildings().Where(b => b is { Type: BuildingCatalog.Monument, Stage: 0 }).Select(b => b.Height).DefaultIfEmpty(0).Min();

        void SafeDay()
        {
            var spaces = storage.SpacesOf(yard).ToArray();
            (spaces[0].Stored, spaces[0].Goods) = (BuildingCatalog.Stone, 400);
            (spaces[1].Stored, spaces[1].Goods) = (BuildingCatalog.Wood, 400);
            (spaces[2].Stored, spaces[2].Goods) = (BuildingCatalog.Limestone, 400);
            (spaces[3].Stored, spaces[3].Goods) = (BuildingCatalog.Bricks, 400);
            foreach (var each in city.Buildings())
            {
                var building = each;
                (building.FireRisk, building.DamageRisk) = (0, 0);
            }
            for (int i = 0; i < CityClock.StepsPerDay; i++) life.Advance();
        }
    }

    [Theory]
    [InlineData(22, 6, 100, 4, 4)]
    [InlineData(23, 11, 200, 8, 6)]
    public void ObelisksTakeTheirGraniteAndAreCarvedFromAScaffold(int number, int finished, int blocks, int most, int carvings)
    {
        const int east = 22, south = 13;
        var obelisk = Obelisk.Numbered(number)!;
        var start   = Village().City;
        BitConverter.TryWriteBytes(start.File[75].AsSpan(1288), (short)3);
        BitConverter.TryWriteBytes(start.File[75].AsSpan(1290), (short)number);
        BitConverter.TryWriteBytes(start.File[75].AsSpan(1292), (short)number);
        var city = SavedCity.From(start.File)!;
        var life = new CityLife(city, CityModels, seed: 1);
        var construction = new Construction(city.Map, CityModels, city) { Rules = new TestRules { IsOccupied = life.Site.IsOccupied, WhyNoObelisk = life.Site.WhyNoObelisk } };
        construction.Settled += life.Site.OnBuilt;
        life.Changed         += construction.Forget;
        var storage = new Storage(new CityScene(city, CityModels, new Random(1)));
        var news    = new List<string>();
        life.Told += each => news.Add(each.Text);
        BuildResult Mark(int x) => Place(construction, obelisk.Type, x, south);
        bool CanBuildAnother() => new Obelisks(new CityScene(city, CityModels, new Random(1)), null!, storage).CanBuild(obelisk);
        Building Standing() => city.Buildings().First(b => b.Type == obelisk.Type);
        GameImage? Shown(int x) => city.Map.ImageAt(x, south);

        Assert.Equal(obelisk == Obelisk.Small ? BuildResult.NoGraniteForSmallObelisk : BuildResult.NoGraniteForLargeObelisk, Mark(east));
        // Each yard has room for thirty two blocks.
        for (int i = 0; i < 7; i++) Place(construction, BuildingCatalog.StorageYard, 4 + i * 4 % 16, 17 + i / 4 * 4);
        void Fill()
        {
            foreach (var each in city.Buildings().Where(b => b.Type == BuildingCatalog.StorageSpace).Take(blocks / 4))
            {
                var space = each;
                (space.Stored, space.Goods) = (BuildingCatalog.Granite, 400);
            }
        }
        Fill();
        Assert.Equal(blocks * 100, storage.StockOf(BuildingCatalog.Granite));
        Assert.Equal(BuildResult.Done, Mark(east));
        Assert.Equal((0, 33, 1), (storage.StockOf(BuildingCatalog.Granite), Standing().Stage, Standing().Level));
        Assert.Equal(obelisk.Rough, Shown(east));
        Assert.Equal(BuildResult.ObeliskUnderWay, Mark(east + 8));

        // Undoing it gives the granite back.
        construction.Undo();
        Assert.Equal(blocks * 100, storage.StockOf(BuildingCatalog.Granite));
        Assert.Equal(BuildResult.Done, Mark(east));

        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StonemasonsGuild, 18, 13));
        Run(10);
        Assert.Equal(33, Standing().Stage); // the masons wait for the scaffold
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.CarpentersGuild, 18, 6));
        int pieces = 0;
        var looks  = new HashSet<GameImage?>();
        bool wasOnScaffold = false;
        for (int day = 0; day < 2 * 12 * 16 && Standing().Stage < 100; day++)
        {
            Run(1);
            pieces = Math.Max(pieces, obelisk.ScaffoldAt(Standing().Stage).Count());
            looks.Add(Shown(east));
            wasOnScaffold |= life.View.VisibleFigures().Any(figure => figure.Perch != null);
            if (Standing().Stage == 33 && life.View.VisibleFigures().Any(figure => figure.Perch != null)) Assert.Empty(obelisk.ScaffoldAt(33));
        }
        Assert.Equal((100, finished, most), (Standing().Stage, city.Ratings.Monument, pieces));
        Assert.True(wasOnScaffold);
        Assert.Equal(carvings, looks.Count);
        Assert.Equal(["obelisk_congratulations"], news);
        Assert.Empty(obelisk.ScaffoldAt(100));
        Run(5);
        Assert.DoesNotContain(city.Figures(), f => f.IsHidden && f.Type is Monuments.Carpenter or Monuments.Stonemason);

        // The next one has its own place, and both are there when the game is loaded.
        Fill();
        Assert.True(CanBuildAnother());
        Assert.Equal(BuildResult.Done, Mark(east + 8));
        Assert.False(CanBuildAnother());
        Assert.Equal([1, 2], city.Buildings().Where(b => b.Type == obelisk.Type).Select(b => b.Level));
        string path = Path.GetTempFileName();
        city.Save(path);
        var again = SavedCity.Load(path)!;
        File.Delete(path);
        Assert.Equal((Shown(east), obelisk.Rough), (again.Map.ImageAt(east, south), again.Map.ImageAt(east + 8, south)!.Value));
        Assert.NotEqual(obelisk.Rough, Shown(east));

        void Run(int days)
        {
            for (int i = 0; i < days * CityClock.StepsPerDay; i++)
            {
                (city.Funds, city.Ratings.Health) = (5000, 50);
                foreach (var each in city.Buildings())
                {
                    var building = each;
                    (building.FireRisk, building.DamageRisk) = (0, 0);
                    if (building.Type is BuildingCatalog.StonemasonsGuild or BuildingCatalog.CarpentersGuild)
                        (building.Workers, building.Goods, building.Misfortune) = (building.Type == BuildingCatalog.StonemasonsGuild ? 12 : 8, Math.Max(building.Goods, 100), 0);
                }
                life.Advance();
            }
        }
    }

    [Fact]
    public void ASunTempleIsCarvedAndThenWalledAndPlanted()
    {
        const int x = 28, y = 21;
        var start = Village().City;
        BitConverter.TryWriteBytes(start.File[75].AsSpan(1288), (short)3);
        BitConverter.TryWriteBytes(start.File[75].AsSpan(1290), (short)SunTemple.Number);
        start.File[75][1032 + 6 * 2] = 1; // work camps, as in any mission after the first
        var city = SavedCity.From(start.File)!;
        var life = new CityLife(city, CityModels, seed: 1);
        var construction = new Construction(city.Map, CityModels, city) { Rules = new TestRules { IsOccupied = life.Site.IsOccupied, WhyNoSunTemple = life.Site.WhyNoSunTemple } };
        construction.Settled += life.Site.OnBuilt;
        life.Changed         += construction.Forget;
        var scene   = new CityScene(city, CityModels, new Random(1));
        var storage = new Storage(scene);
        var temples = new SunTemples(scene, null!, storage, null!);
        var news    = new List<string>();
        life.Told += each => news.Add(each.Text);
        BuildResult Mark() => Place(construction, SunTemple.Type, x, y);
        Building Temple() => temples.All.Single();
        Building Part(TemplePart kind) => city.Building(Temple().Id + SunTemple.Parts.Select((part, i) => (part.Kind, i)).First(part => part.Kind == kind).i);
        string Report() => string.Join(",", life.Records.ReportOn(Temple().X, Temple().Y).Text[0].Parts.OfType<GameTextLine>().Select(line => line.Line));
        int Stock() => storage.StockOf(BuildingCatalog.Sandstone);

        Assert.Equal((true, true, true), (life.Site.Allows(SunTemple.Type), life.Site.Allows(BuildingCatalog.StonemasonsGuild), life.Site.Allows(BuildingCatalog.CarpentersGuild)));
        Assert.Equal(BuildResult.NoSandstoneForSunTemple, Mark());
        for (int i = 0; i < 7; i++) Place(construction, BuildingCatalog.StorageYard, 3 + i * 4 % 16, 22 + i / 4 * 4);
        void Fill(int blocks)
        {
            foreach (var each in city.Buildings().Where(b => b.Type == BuildingCatalog.StorageSpace).Take(blocks / 4))
            {
                var space = each;
                (space.Stored, space.Goods) = (BuildingCatalog.Sandstone, 400);
            }
        }
        Fill(220);
        Assert.Equal(BuildResult.Done, Mark());
        Assert.Equal((0, 100, 5), (Stock(), city.Buildings().Count(b => b.Type == SunTemple.Type), Temple().Size));
        Assert.Equal((x - 3, y - 8, 1), (Temple().X, Temple().Y, (int)Temple().MonumentSize));
        Assert.Equal(SunTemple.Rough, city.Map.ImageAt(x - 3, y - 4));
        Assert.Equal(BuildResult.Blocked, Mark());

        // Undoing it gives the sandstone back.
        construction.Undo();
        Assert.Equal((22000, 0), (Stock(), city.Buildings().Count(b => b.Type == SunTemple.Type)));
        Assert.Equal(BuildResult.Done, Mark());
        Assert.False(life.Site.Allows(SunTemple.Type));
        Assert.Equal("13", Report());
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StorageYard, 22, 7)); // the others are far from the roads

        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.WorkCamp, 18, 14));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StonemasonsGuild, 18, 17));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.CarpentersGuild, 18, 6));
        var looks   = new HashSet<GameImage?>();
        int brought = 0, pieces = 0;
        bool wasOnScaffold = false;
        for (int day = 0; day < 5 * 12 * 16 && !temples.IsDone(Temple()); day++)
        {
            int before = Stock();
            Run();
            brought += Math.Max(0, before - Stock());
            looks.Add(city.Map.ImageAt(x - 3, y - 4));
            pieces = Math.Max(pieces, SunTemple.ScaffoldAt(Temple().PartStage).Count());
            wasOnScaffold |= life.View.VisibleFigures().Any(figure => figure.Perch != null);
            var works = Temple().TempleWorks;
            // One thing after the other.
            if ((works & TempleWorks.Obelisk) == 0) Assert.Equal(0, Part(TemplePart.Vestibule).PartStage);
            if ((works & TempleWorks.Vestibule) == 0) Assert.Equal(0, Part(TemplePart.SideWall).PartStage);
            if ((works & (TempleWorks.Walls | TempleWorks.Yard)) != (TempleWorks.Walls | TempleWorks.Yard)) Assert.Equal(0, Part(TemplePart.Foretemple).PartStage);
        }
        Assert.True(temples.IsDone(Temple()), $"{temples.ProgressOf(Temple())}% {Temple().TempleWorks} {Temple().PartStage} {Report()}");
        Assert.Equal((100, 13, 4, 3, true), (temples.ProgressOf(Temple()), city.Ratings.Monument, pieces, looks.Count, wasOnScaffold));
        Assert.Equal(["sun_temple_congratulations"], news);
        Assert.Equal("57", Report());
        Assert.InRange(brought, 40 * 400, 44 * 400); // the walls, the vestibule and three times the temple before the gate

        string path = Path.GetTempFileName();
        city.Save(path);
        var again = SavedCity.Load(path)!;
        File.Delete(path);
        foreach (var (at, image) in new[] { ((x - 3, y - 4), "SUNTEMPLE3.200"), ((x, y + 1), "sun_temple_extra.200"), ((x - 6, y - 9), "sun_temple_extra.202"), ((x - 1, y + 11), "sun_temple_extra.212") })
            Assert.Equal(image, $"{again.Map.ImageAt(at.Item1, at.Item2)!.Value.Archive}.{again.Map.ImageAt(at.Item1, at.Item2)!.Value.Index}");

        void Run()
        {
            foreach (var each in city.Buildings().Where(b => b.Type == BuildingCatalog.StorageSpace).TakeLast(3))
            {
                var space = each;
                (space.Stored, space.Goods) = (BuildingCatalog.Sandstone, 400);
            }
            for (int i = 0; i < CityClock.StepsPerDay; i++)
            {
                (city.Funds, city.Ratings.Health) = (5000, 50);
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

    [Fact]
    public void TheSunTempleIsLaidOutAsInTheOriginal()
    {
        Assert.Equal((100, 213, (6, 9)), (SunTemple.Parts.Count, SunTemple.AllStages, SunTemple.Handle));
        Assert.Equal((TemplePart.Foretemple, -1, 9, 3), SunTemple.Parts[99]);
        Assert.Equal(36, SunTemple.Parts.Count(part => SunTemple.IsWall(part.Kind)));
        // No cell belongs to two parts.
        var cells = Construction.CellsOf(BuildTool.For(BuildingCatalog.Find(SunTemple.Type)!), 20, 20).ToArray();
        Assert.Equal(SunTemple.Parts.Sum(part => part.Size * part.Size), cells.Distinct().Count());
        Assert.Contains((20, 20), cells);
    }

    [Fact]
    public void TheMediumMastabaIsLaidOutAsInTheOriginal()
    {
        var plan = Mastaba.Medium;
        Assert.Equal((6, 14, 21, 121), (plan.Columns, plan.Rows, plan.Parts.Count, plan.Blocks));
        // Every cell belongs to one part.
        var cells = plan.Parts.SelectMany(part => from y in Enumerable.Range(0, 2) from x in Enumerable.Range(0, 2) select (part.X + x, part.Y + y)).ToArray();
        Assert.Equal(plan.Columns * plan.Rows, cells.Distinct().Count());
        Assert.Equal((4, 6), plan.Handle);
        Assert.Equal([207, 205, 296, 302], new[] { plan.BlocksOf(10, 1, 0), plan.BlocksOf(20, 1, 0), plan.BlocksOf(1, 1, 0), plan.BlocksOf(1, 1, 1) }.Select(image => image.Index));
    }

    [Fact]
    public void AScenarioAsksForEachMastabaByItsSize()
    {
        var file = Village().City.File;
        BitConverter.TryWriteBytes(file[75].AsSpan(1288), (short)Mastaba.Medium.Number);
        file[75][1032 + 6 * 2] = 1; // work camps, as in any mission after the first
        var life = new CityLife(SavedCity.From(file)!, CityModels, seed: 1);
        Assert.True(life.Site.Allows(BuildingCatalog.MediumMonument) && life.Site.Allows(BuildingCatalog.BricklayersGuild));
        Assert.False(life.Site.Allows(BuildingCatalog.Monument));
    }

    /// <summary>He is gone at once, and still counts as sent by the pyramid: the guild keeps all it had, and nobody else is asked.</summary>
    [Fact]
    public void ACarpenterWhoFindsNoWayCostsNothing()
    {
        var (city, guild, monuments, other) = GuildWithoutAWay();
        Assert.True(monuments.Pyramids.Send(guild, Monuments.Carpenter, Monuments.CarpenterImage));
        monuments.Send(guild);

        Assert.Equal(0, other.Asked);
        Assert.Equal((Industry.WorkshopProgress, Carts.Load), (guild.Progress, guild.Goods));
        Assert.DoesNotContain(city.Figures(), f => f.Type == Monuments.Carpenter);
    }

    /// <summary>One on his way home may still have the number of a building that is gone, and that is now the part to build the ramp on.</summary>
    [Fact]
    public void AnOlderCarpenterOfThatRampMakesTheGuildPay()
    {
        const FigureAction goingHome = (FigureAction)11;
        var (city, guild, monuments, other) = GuildWithoutAWay();
        int ramp  = ((Pyramid)MonumentPlan.Numbered(8)!).Ramps[0].Part;
        var older = city.FigureStore.New()!.Value;
        (older.Type, older.Action, older.Target) = (Monuments.Carpenter, goingHome, city.Buildings().Single(b => b.Type == BuildingCatalog.Monument && b.Level == ramp).Id);
        monuments.Send(guild);

        Assert.Equal(0, other.Asked);
        Assert.Equal((0, 0), (guild.Progress, guild.Goods));
        Assert.Equal(older.Id, Assert.Single(city.Figures(), f => f.Type == Monuments.Carpenter).Id);
    }

    /// <summary>A pyramid that waits for a ramp, and a guild with all it takes but no way to get there.</summary>
    private static (SavedCity City, Building Guild, Monuments Monuments, OtherWorks Other) GuildWithoutAWay()
    {
        const int east = 22, north = 14;
        var plan = (Pyramid)MonumentPlan.Numbered(8)!;
        var (city, _, construction) = Village();
        BitConverter.TryWriteBytes(city.File[75].AsSpan(1288), (short)plan.Number);
        city.Map.Monument = plan.Archive;
        Assert.Equal(BuildResult.Done, Place(construction, plan.Type, east + plan.Handle.X, north + plan.Handle.Y));
        // The ground is ready and high enough for a ramp.
        foreach (var each in city.Buildings().Where(b => b.Type == BuildingCatalog.Monument))
        {
            var part = each;
            (part.Stage, part.Height) = ((byte)GroundStage.Laying, 15);
        }
        // The road of the guild is a cell with water all around.
        for (int y = 2; y <= 4; y++)
            for (int x = 2; x <= 4; x++)
                if ((x, y) != (3, 3)) city.Map.SetCell(x, y, city.Map.CellAt(x, y) with { Terrain = Terrain.Water });
        var guild = city.BuildingStore.New()!.Value;
        guild.Create(BuildingCatalog.CarpentersGuild, 6, 3, 2, city.Map);
        (guild.Road, guild.Workers, guild.Progress, guild.Goods) = ((3, 3), 8, Industry.WorkshopProgress, Carts.Load);

        var scene   = new CityScene(city, CityModels, new Random(1));
        var walking = new Walking(scene);
        var sleds   = new Sleds(scene, walking, new Storage(scene));
        var other   = new OtherWorks();
        return (city, guild, new Monuments(scene, walking, sleds, new PyramidWorks(scene, walking, sleds), [other]), other);
    }

    /// <summary>A kind of monument that only counts how often someone from a guild is offered to it.</summary>
    private sealed class OtherWorks : IMonumentWorks
    {
        public int Asked { get; private set; }
        public bool Send(Building guild, int type, int image) => ++Asked > 0;

        public IEnumerable<Building> All => [];
        public int NumberOf(Building whole) => 0;
        public int PointsOf(Building whole) => 0;
        public int ProgressOf(Building whole) => 0;
        public bool Has(int type) => false;
        public bool CanBuild(int type) => false;
        public bool Build(int type, IReadOnlyCollection<(int X, int Y)> cells) => false;
        public void Remove(Building part) { }
        public IReadOnlyCollection<(int X, int Y)> CellsOf(Building part) => [];
        public event Action<string>? Finished { add { } remove { } }
        public bool Employs(Figure figure) => false;
        public bool Move(Figure figure, int walkingImage) => false;
    }
}
