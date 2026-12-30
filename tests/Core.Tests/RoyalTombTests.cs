using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;
using static CityLifeTests;

public class RoyalTombTests
{
    [Fact]
    public void TheyAreLaidOutAsInTheOriginal()
    {
        Assert.Equal([(33, 229, 167, 9, 4), (34, 234, 158, 10, 12), (35, 235, 437, 21, 26), (36, 236, 513, 31, 48)], RoyalTomb.All.Select(tomb => (tomb.Number, tomb.Type, tomb.Parts.Count, tomb.Rooms, tomb.Points)));
        Assert.Equal([166, 10, 436, 31], RoyalTomb.All.Select(tomb => tomb.Parts.ToList().FindIndex(part => part.Kind == TombPart.Entrance)));
        foreach (var tomb in RoyalTomb.All)
        {
            var cells = Construction.CellsOf(BuildTool.For(BuildingCatalog.Find(tomb.Type)!), 0, 0).ToArray();
            Assert.Equal(cells.Length, cells.Distinct().Count());
            // Each room opens after some other, and once only.
            Assert.Equal(Enumerable.Range(1, tomb.Rooms - 1), tomb.Parts.SelectMany(part => part.Next).Order());
            // As many images as each file has.
            Assert.Equal(tomb.Number switch { 33 => 161, 34 => 185, 35 => 225, _ => 273 } + Cliffs.Images.Length, RoyalTomb.ImagesFor([tomb.Number]).Count());
            Assert.Equal(new GameImage(tomb.Rough.Archive, 250), GameImage.FromNumber(new GameImage(tomb.Rough.Archive, 250).ToNumber()));
        }
    }

    [Fact]
    public void AMasonAndTwoArtisansWorkInEachRoomByTheLightOfLamps()
    {
        const int x = 8, y = 28, linen = 17; // the entrance is at 13, 22
        var tomb  = RoyalTomb.Small;
        var start = Village().City;
        int border = (CityMap.GridSize - 40) / 2;
        BitConverter.TryWriteBytes(start.File[75].AsSpan(1288), (short)33);
        BitConverter.TryWriteBytes(start.File[75].AsSpan(1296 + linen * 4), 1);
        start.File[75][1032 + 6 * 2] = 1; // work camps
        for (int row = y - 12; row < y + 11; row++)
            for (int column = x - 7; column < x + 5; column++)
                BitConverter.TryWriteBytes(start.File[10].AsSpan(((row + border) * CityMap.GridSize + column + border) * 4), (int)(Terrain.Rock | Terrain.Cliff));
        var city = SavedCity.From(start.File)!;
        var life = new CityLife(city, CityModels, seed: 1);
        var construction = new Construction(city.Map, CityModels, city) { Rules = new TestRules { IsOccupied = life.Site.IsOccupied } };
        construction.Settled += life.Site.OnBuilt;
        life.Changed         += construction.Forget;
        var scene   = new CityScene(city, CityModels, new Random(1));
        var works   = new RoyalTombs(scene, null!, null!);
        var news    = new List<string>();
        var warnings = new List<int>();
        life.Told += each => news.Add(each.Text);
        Building Whole() => works.All.Single();
        int Count() => city.Buildings().Count(b => b.Type == tomb.Type);
        string Report() => string.Join(",", life.Records.ReportOn(x + 3, y - 7).Text[0].Parts.OfType<GameTextLine>().Select(line => line.Line));
        GameImage? Look() => city.Map.ImageAt(x + 3, y - 6);
        bool IsPlateau() => Cliffs.IsTop(city.Map.ImageAt(x, y - 11)!.Value);
        void Fill(int from, int resource)
        {
            foreach (var each in city.Buildings().Where(b => b.Type == BuildingCatalog.StorageSpace).Skip(from).Take(2))
            {
                var space = each;
                (space.Stored, space.Goods) = (resource, 400);
            }
        }

        Assert.Equal((true, false, true, true), (life.Site.Allows(tomb.Type), life.Site.Allows(RoyalTomb.Medium.Type), life.Site.Allows(BuildingCatalog.StonemasonsGuild), life.Site.Allows(BuildingCatalog.ArtisansGuild)));
        Assert.Equal(BuildResult.NotInCliff, Place(construction, tomb.Type, 25, 25));
        Assert.Equal(BuildResult.NoWayIn, Place(construction, tomb.Type, x - 1, y));
        Assert.Equal(BuildResult.Done, Place(construction, tomb.Type, x, y));
        Assert.Equal((167, 2, 1), (Count(), works.ProgressOf(Whole()), (int)Whole().RoomStage));
        // The cliff behind it ends in a wall.
        Assert.False(IsPlateau());
        Assert.Equal("148", Report()); // the road is too far
        Assert.False(life.Site.Allows(tomb.Type));
        construction.Undo();
        Assert.True(IsPlateau());
        Assert.Equal((0, true), (Count(), Cliffs.Has(city.Map, x, y)));
        Assert.Equal(BuildResult.Done, Place(construction, tomb.Type, x, y));

        construction.Preview(BuildTool.Road, (14, y - 6), (20, y - 6));
        Assert.Equal(BuildResult.Done, construction.Commit());
        Assert.Equal("13", Report());
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.WorkCamp, 18, 14));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StonemasonsGuild, 18, 17));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StorageYard, 22, 7));
        var dark = Look();
        Run(4);
        Assert.Equal((dark, "143"), (Look(), Report())); // nobody works without lamps
        Fill(0, BuildingCatalog.Lamps);

        var (reports, looks) = (new HashSet<string>(), new HashSet<GameImage?>());
        for (int day = 0; day < 4 * 12 * 16 && works.ProgressOf(Whole()) < 100; day++)
        {
            Fill(0, BuildingCatalog.Lamps);
            Run(1);
            reports.Add(Report());
            looks.Add(Look());
            Assert.InRange(Whole().Lamps, 0, 700);
            var rooms = Enumerable.Range(Whole().Id, tomb.Rooms).Select(city.Building).ToArray();
            for (int i = 0; i < rooms.Length; i++)
                foreach (int next in tomb.Parts[i].Next) Assert.Equal(rooms[i].RoomStage >= RoomStage.Painting, rooms[next].RoomStage != RoomStage.Closed);
            if (reports.Contains("105") && !city.Buildings().Any(b => b.Type == BuildingCatalog.ArtisansGuild))
                Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.ArtisansGuild, 18, 6));
            foreach (var each in city.Buildings().Where(b => b.Type == BuildingCatalog.ArtisansGuild))
            {
                var guild = each;
                (guild.Goods, guild.OtherGoods) = (200, 200);
            }
        }
        Assert.True(works.ProgressOf(Whole()) == 100, $"{works.ProgressOf(Whole())}% {string.Join(";", reports)} lamps {Whole().Lamps} {string.Join(" ", city.Figures().Select(f => $"{f.Type}:{(int)f.Action}"))} | {string.Join(" ", city.Buildings().Where(b => b.Type is 231 or 179 or 199).Select(b => $"{b.Type} road {b.HasRoad} {b.Road} {b.Workers} {b.Goods} {b.OtherGoods}"))}");
        Assert.Superset(new HashSet<string> { "105", "144" }, reports);
        // Dug, plastered and painted.
        Assert.Superset(new HashSet<GameImage?>(Enumerable.Range(1, 3).Select(stage => (GameImage?)tomb.ImageOf(0, (RoomStage)Math.Max(stage + 1, 2), false, false, 0))), looks);
        string Pictures() => string.Join(" ", from row in Enumerable.Range(y - 14, 26) from column in Enumerable.Range(x - 7, 13) select $"{city.Map.ImageAt(column, row)}{city.Map.CellAt(column, row).Edge}");
        string open = Pictures();
        // The dead still need something.
        Assert.Equal(("145", false, 0), (Report(), RoyalTombs.IsDone(Whole()), news.Count));
        Fill(4, linen);
        Assert.True(life.Commands.Bury(linen, 1));
        Assert.Equal(("146", true, "smalltomb_congratulations"), (Report(), RoyalTombs.IsDone(Whole()), Assert.Single(news)));

        // The cliff hides it, unless the player hides the cliffs.
        Assert.Equal("Expansion", Look()!.Value.Archive);
        Assert.True(IsPlateau());
        life.View.Choose(Overlay.HiddenCliffs);
        Assert.Equal(tomb.ImageOf(0, RoomStage.Ready, false, true, 0), life.View.ImageAt(x + 3, y - 6));
        life.View.Choose(Overlay.Normal);

        // A robber goes in and takes what was buried, so that it opens until there is more.
        life.Warned += warnings.Add;
        city.Kingdom = 50;
        var robber = new Walking(scene).Appear(TombRobbers.Robber, (20, 10), FigureAction.Waiting)!.Value;
        for (int day = 0; day < 20 && robber.InUse; day++) Run();
        Assert.Equal((false, 0, false, 47), (robber.InUse, city.Provisions.Sent(linen), RoyalTombs.IsDone(Whole()), city.Kingdom));
        Assert.Contains(251, warnings);
        Assert.Equal(("145", open), (Report(), Pictures()));
        Fill(4, linen);
        Assert.True(life.Commands.Bury(linen, 1));
        Assert.Equal((true, true), (RoyalTombs.IsDone(Whole()), IsPlateau()));

        void Run(int days = 1)
        {
            for (int i = 0; i < days * SavedCity.StepsPerDay; i++)
            {
                (city.Funds, city.Health) = (5000, 50);
                foreach (var each in city.Buildings())
                {
                    var building = each;
                    (building.FireRisk, building.DamageRisk) = (0, 0);
                    if (building.Type is BuildingCatalog.StonemasonsGuild or BuildingCatalog.ArtisansGuild or BuildingCatalog.WorkCamp)
                        (building.Workers, building.Misfortune) = (CityModels[building.Type].Employees, 0);
                }
                life.Advance();
            }
        }
    }
}
