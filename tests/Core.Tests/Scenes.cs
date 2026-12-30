using System.Security.Cryptography;
using System.Text;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using static CityLifeTests;

/// <summary>
/// Cities on invented ground, one for each kind of monument, where it is marked, built, saved in the middle of the works, undone and
/// demolished. What is left of each moment is a digest of the saved games until then, and another of what was drawn, to compare with those
/// of another version.
/// </summary>
internal static class Scenes
{
    private const int Size = 40, Border = (CityMap.GridSize - Size) / 2, Chunks = 300;
    private const int Reload = 3, End = 12; // months
    private const int StepsBetweenLooks = 5;
    private const int TerrainChunk = 10, ScenarioChunk = 75, MonumentsAt = 1288, PermissionsAt = 1032, WorkCampFlag = 6, FirstComplexFlag = 104;
    private const int Bast = BuildingCatalog.FirstComplex + 4;

    private readonly record struct Spot(int Type, int X, int Y);

    private sealed record Scene(string Name, Spot Main)
    {
        /// <summary>False for the one that is only a village.</summary>
        public bool HasMonument { get; init; } = true;
        /// <summary>
        /// What the scenario asks for. The pyramid that comes first in some is never built: it is there because the city keeps the place of
        /// the monument among these, and the first place, zero, would hide a place that is lost.
        /// </summary>
        public int[] Monuments { get; init; } = [];
        public Action<SaveFile>? Ground { get; init; }
        /// <summary>What the monument takes to begin, and the yards that have it.</summary>
        public int Stone { get; init; }
        public Spot[] FullYards { get; init; } = [];
        public ((int X, int Y) From, (int X, int Y) To)? Road { get; init; }
        /// <summary>What is built after the monument. The yards here never run out of the goods.</summary>
        public Spot[] Around { get; init; } = [];
        public int[] Goods { get; init; } = [];
        /// <summary>What is built at the end of some months.</summary>
        public (int Month, Spot Spot)[] Later { get; init; } = [];
        /// <summary>The months that end with the help of a god, after which people go on from where it left the works.</summary>
        public int[] Help { get; init; } = [];
        /// <summary>Before anybody comes, a god builds it until only this many blocks are left.</summary>
        public int? BlocksLeft { get; init; }
        /// <summary>Who has to come to work, by the type of the figure.</summary>
        public int[] Workers { get; init; } = [];
        /// <summary>The original takes some years to build it, so most of each task is skipped: no more steps than these are left of it at the start of a day.</summary>
        public int LongestTask { get; init; } = int.MaxValue;
    }

    private const int Camp = BuildingCatalog.WorkCamp, Yard = BuildingCatalog.StorageYard, Masons = BuildingCatalog.StonemasonsGuild,
        Carpenters = BuildingCatalog.CarpentersGuild, Bricklayers = BuildingCatalog.BricklayersGuild, Artisans = BuildingCatalog.ArtisansGuild;

    // They leave only now and then, as each time takes much work in the guild.
    private static readonly Spot[] ManyCarpenters = [new(Carpenters, 18, 6), new(Carpenters, 18, 4), new(Carpenters, 18, 2)];

    private static readonly Scene[] All =
    [
        new("village", new(Yard, 21, 6))
        {
            HasMonument = false,
            Around = [new(BuildingCatalog.FirstPalace, 10, 6), new(BuildingCatalog.GoldMine, 5, 8), new(BuildingCatalog.Bazaar, 16, 8), new(BuildingCatalog.Granary, 21, 14), new(BuildingCatalog.FirstTemple + 4, 17, 29),
                new(BuildingCatalog.JugglerSchool, 18, 14), new(BuildingCatalog.Booth, 20, 10), new(BuildingCatalog.TaxCollector, 18, 17), new(BuildingCatalog.Police, 19, 20),
                new(BuildingCatalog.WaterSupply, 14, 8), new(BuildingCatalog.PapyrusMaker, 18, 22), new(Carpenters, 18, 25)],
            Goods = [BuildingCatalog.Wood],
        },
        new("mastaba", Held(MonumentPlan.Numbered(18)!, 22, 14))
        {
            Monuments = [18],
            Around    = [new(Camp, 18, 14), new(Camp, 18, 16), new(Bricklayers, 18, 18), new(Camp, 18, 20), new(Yard, 17, 22)],
            Goods     = [BuildingCatalog.Bricks],
            Workers   = [Farming.Peasant, Monuments.Bricklayer, Monuments.Puller, Monuments.Sled],
        },
        new("pyramid", Held(MonumentPlan.Numbered(3)!, 22, 14)) // of bricks, with limestone over them
        {
            Monuments = [3],
            Around    = [new(Camp, 18, 14), new(Camp, 18, 16), new(Masons, 18, 18), new(Camp, 18, 20), new(Yard, 17, 22), new(Bricklayers, 13, 8), new(Camp, 16, 8), new(Bricklayers, 18, 8),
                .. ManyCarpenters, new(Camp, 21, 8), new(Camp, 21, 6), new(Camp, 21, 4)],
            Goods     = [BuildingCatalog.Bricks, BuildingCatalog.Limestone, BuildingCatalog.Wood, BuildingCatalog.Bricks],
            Workers   = [Farming.Peasant, Monuments.Bricklayer, Monuments.Stonemason, Monuments.Carpenter, Monuments.Puller, Monuments.Sled],
            Help      = [1, 5, 7],
        },
        new("smoothed_pyramid", Held(MonumentPlan.Numbered(3)!, 22, 14)) // the last blocks, and then its sides
        {
            Monuments  = [3],
            BlocksLeft = 104,
            Around     = [new(Camp, 18, 14), new(Masons, 18, 18), new(Yard, 17, 22)],
            Goods      = [BuildingCatalog.Limestone],
            Workers    = [Farming.Peasant, Monuments.Stonemason, Monuments.Puller, Monuments.Sled],
        },
        new("causeway", Held(MonumentPlan.Numbered(11)!, 4, 15)) // of a stepped pyramid, whose ramps go over two parts
        {
            Monuments = [11],
            Ground    = file =>
            {
                Cover(file, 20, 14, 1, 26, Terrain.Groundwater, 321);
                Cover(file, 31, 13, 9, 27, Terrain.Water);
            },
            BlocksLeft = 110,
            Around     = [new(Yard, 22, 7), new(Camp, 16, 8), new(Camp, 14, 8), new(Camp, 12, 8), new(Masons, 21, 4), new(Masons, 21, 2), .. ManyCarpenters],
            Goods      = [BuildingCatalog.Stone, BuildingCatalog.Wood, BuildingCatalog.Stone],
            Workers    = [Farming.Peasant, Monuments.Stonemason, Monuments.Carpenter, Monuments.Puller, Monuments.Sled],
        },
        new("obelisk", new(Obelisk.Small.Type, 22, 13))
        {
            Monuments = [3, 22],
            Stone     = BuildingCatalog.Granite,
            FullYards = Yards(4, 4, 17),
            Around    = [new(Masons, 18, 13), new(Carpenters, 18, 6), new(Yard, 21, 6)],
            Goods     = [BuildingCatalog.Wood],
            Workers   = [Monuments.Stonemason, Monuments.Carpenter],
        },
        new("sun_temple", new(SunTemple.Type, 28, 21))
        {
            Monuments = [3, SunTemple.Number],
            Stone     = BuildingCatalog.Sandstone,
            FullYards = Yards(7, 3, 22),
            Around    = [new(Yard, 22, 7), new(Camp, 18, 14), new(Camp, 18, 16), new(Masons, 18, 18), new(Masons, 18, 20), .. ManyCarpenters],
            Goods     = [BuildingCatalog.Sandstone, BuildingCatalog.Wood],
            Workers   = [Farming.Peasant, Monuments.Stonemason, Monuments.Carpenter, Monuments.Puller, Monuments.Sled],
            LongestTask = 60,
        },
        new("mausoleum", new(Mausoleum.Numbered(26)!.Type, 10, 31))
        {
            Monuments = [3, 26],
            Ground    = file => Cover(file, 20, 31, 1, 9, Terrain.Groundwater, 321), // the road ends before it
            Stone     = BuildingCatalog.Sandstone,
            FullYards = Yards(8, 3, 22),
            Around    = [new(Yard, 22, 7), new(Camp, 18, 14), new(Masons, 18, 17), new(Carpenters, 18, 6), new(Camp, 21, 12), new(Camp, 21, 14), new(Masons, 21, 16), new(Camp, 21, 18)],
            Goods     = [BuildingCatalog.Sandstone, BuildingCatalog.Wood],
            Workers   = [Farming.Peasant, Monuments.Stonemason, Monuments.Carpenter, Monuments.Puller, Monuments.Sled],
        },
        new("small_tomb", new(RoyalTomb.Small.Type, 8, 28))
        {
            Monuments = [33],
            Ground    = file => Cover(file, 1, 16, 12, 23, Terrain.Rock | Terrain.Cliff),
            Road      = ((14, 22), (20, 22)),
            Around    = [new(Camp, 18, 14), new(Masons, 18, 17), new(Yard, 22, 7), new(Artisans, 18, 6)],
            Goods     = [BuildingCatalog.Lamps, BuildingCatalog.Paint, BuildingCatalog.OtherSupplyOf(Artisans)!.Value],
            Workers   = [Farming.Peasant, Monuments.Stonemason, RoyalTombs.Artisan],
        },
        new("abu_simbel", new(AbuSimbel.Type, 8, 26))
        {
            Monuments = [AbuSimbel.Number],
            Ground    = file => Cover(file, 2, 14, 10, 23, Terrain.Rock | Terrain.Cliff),
            Road      = ((16, 25), (20, 25)),
            Around    = [new(Masons, 18, 17), new(Yard, 22, 7), .. ManyCarpenters],
            Goods     = [BuildingCatalog.Wood],
            Workers   = [Monuments.Stonemason, Monuments.Carpenter],
            LongestTask = 60,
        },
        Alexandrian("pharos", AlexandrianMonument.Pharos, 14, 20),
        Alexandrian("caesareum", AlexandrianMonument.Caesareum, 20, 20),
        Alexandrian("library", AlexandrianMonument.Library, 20, 21),
        new("sphinx", new(Sphinx.Type, 21, 20))
        {
            Monuments = [Sphinx.Number],
            Around    = [new(Masons, 18, 17), new(Yard, 22, 7), .. ManyCarpenters],
            Goods     = [BuildingCatalog.Wood],
            Workers   = [Monuments.Stonemason, Monuments.Carpenter],
            LongestTask = 60,
        },
        // Nobody works on it: it grows with what the player adds, before and after the game is loaded.
        new("temple_complex", new(Bast, 21, 21))
        {
            Ground = file => file[ScenarioChunk][PermissionsAt + (FirstComplexFlag + 4) * 2] = 1,
            Later  = [(1, new(TempleComplex.Altar, 21, 21)), (6, new(TempleComplex.Oracle, 21, 21))],
        },
    ];

    private static Spot Held(MonumentPlan plan, int west, int north) => new(plan.Type, west + plan.Handle.X, north + plan.Handle.Y);

    private static Spot[] Yards(int count, int x, int y) => [.. Enumerable.Range(0, count).Select(i => new Spot(Yard, x + i * 4 % 16, y + i / 4 * 4))];

    private static Scene Alexandrian(string name, AlexandrianMonument kind, int x, int y)
    {
        int road = y + kind.Door.Y + (kind.OwnsDoor ? 1 : 0);
        return new(name, new(kind.Type, x, y))
        {
            Monuments = [kind.Number],
            Ground    = file =>
            {
                Cover(file, 12, 13, 17, 21, 0); // away from the roads of the village
                if (kind.IsOnRock) Cover(file, x, y, 6, 6, Terrain.Rock);
            },
            Road    = ((13, road), (24, road)),
            Around  = [new(Camp, 13, road + 1), new(Masons, 15, road + 1), new(Carpenters, 17, road + 1), new(Yard, 19, road + 1), new(Yard, 22, 7), .. ManyCarpenters],
            Goods   = [BuildingCatalog.Marble, BuildingCatalog.Granite, BuildingCatalog.Copper, BuildingCatalog.Wood],
            Workers = [Farming.Peasant, Monuments.Stonemason, Monuments.Carpenter, Monuments.Puller, Monuments.Sled],
            LongestTask = 60,
        };
    }

    private static void Cover(SaveFile file, int west, int north, int columns, int rows, Terrain terrain, int? image = null)
    {
        const int imageChunk = 7, firstTerrain = 14253;
        for (int y = north; y < north + rows; y++)
            for (int x = west; x < west + columns; x++)
            {
                int cell = (y + Border) * CityMap.GridSize + x + Border;
                BitConverter.TryWriteBytes(file[TerrainChunk].AsSpan(cell * 4), (int)terrain);
                if (image is { } index) BitConverter.TryWriteBytes(file[imageChunk].AsSpan(cell * 4), firstTerrain + index);
            }
    }

    // ---- What the tests ask for.

    /// <summary>
    /// What a scene left: its digests; how far the monument was at each moment, from 0 to 100; for each moment, how far it already was
    /// when a god last helped with it, or when people began if no god did; and the types of the figures that were seen.
    /// </summary>
    internal sealed record Outcome(string Digests, IReadOnlyDictionary<string, int> Progress, IReadOnlyDictionary<string, int> Alone, IReadOnlySet<int> Seen, IReadOnlyList<int> Workers);

    public static IReadOnlyList<string> Names { get; } = [.. All.Select(scene => scene.Name)];
    /// <summary>The scenes that have a monument.</summary>
    public static IReadOnlyList<string> OfMonuments { get; } = [.. All.Where(scene => scene.HasMonument).Select(scene => scene.Name)];

    // They run once, all together. Each one has its own city.
    private static readonly Lazy<Dictionary<string, Task<Outcome>>> Outcomes = new(() => All.ToDictionary(scene => scene.Name, scene => Task.Run(() => Play(scene))));

    /// <summary>A line for each moment, with its name, the digests of the saved games and of what was drawn, and how many events there were until then.</summary>
    public static string Run(string name) => Of(name).Digests;
    public static Outcome Of(string name) => Outcomes.Value[name].GetAwaiter().GetResult();

    /// <summary>The scene as it is saved in the middle of the works.</summary>
    public static SaveFile SaveInTheMiddle(string name)
    {
        var scene = All.Single(each => each.Name == name);
        var city  = new City(scene, GroundOf(scene));
        city.Build();
        city.Surround();
        city.Pass(0, Reload);
        return city.Snapshot();
    }

    // ---- How they go.

    private static Outcome Play(Scene scene)
    {
        var lines    = new StringBuilder();
        var (progress, alone) = (new Dictionary<string, int>(), new Dictionary<string, int>());
        void Note(string moment, City city)
        {
            lines.Append($"{moment} {city.Digests()} {city.Events}\n");
            (progress[moment], alone[moment]) = (city.Progress, city.ProgressAlone);
        }

        var ground = GroundOf(scene);
        var undone = new City(scene, ground.Copy());

        var city = new City(scene, ground);
        city.Build();
        Note("built", city);
        city.Surround();
        city.Pass(0, Reload);
        Note("month3", city);
        var (saved, spare) = (city.Snapshot(), city.Snapshot());
        city.Pass(Reload, End);
        Note("month12", city);

        var reloaded = new City(scene, saved);
        reloaded.Draw(turn: 0); // before any step hides what was not loaded
        reloaded.Pass(Reload, End);
        Note("reloaded", reloaded);

        undone.Build();
        undone.Undo();
        Note("undone", undone);
        undone.Pass(Reload, Reload + 1); // a month where the scene brings nothing
        Note("month_after_undo", undone);

        // In the middle of the works, so whoever is there or on the way loses his place.
        var demolished = new City(scene, spare);
        demolished.Demolish();
        demolished.Pass(Reload, Reload + 1);
        Note("demolished", demolished);
        return new(lines.ToString(), progress, alone, city.Seen, scene.Workers);
    }

    private static SaveFile GroundOf(Scene scene)
    {
        var file = Village().City.Snapshot();
        for (int i = 0; i < scene.Monuments.Length; i++) BitConverter.TryWriteBytes(file[ScenarioChunk].AsSpan(MonumentsAt + i * 2), (short)scene.Monuments[i]);
        file[ScenarioChunk][PermissionsAt + WorkCampFlag * 2] = 1; // as in any mission after the first, which allows only what its lessons teach
        scene.Ground?.Invoke(file);
        return file;
    }

    /// <summary>A city with all that the game connects to it, except for the screen.</summary>
    private sealed class City
    {
        private readonly Scene _scene;
        private readonly SavedCity _city;
        private readonly CityLife _life;
        private readonly Construction _construction;
        private readonly IncrementalHash _saved = IncrementalHash.CreateHash(HashAlgorithmName.SHA256), _drawn = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        public int Events { get; private set; }
        public HashSet<int> Seen { get; } = [];
        /// <summary>How far the monument was when a god last helped, or else when people began. What it has more than this is their work.</summary>
        public int ProgressAlone { get; private set; }

        public City(Scene scene, SaveFile file)
        {
            _scene = scene;
            _city  = SavedCity.From(file)!;
            _life  = new CityLife(_city, CityModels, seed: 1);
            _construction = new Construction(_city.Map, CityModels, _city)
            {
                Rules = new TestRules
                {
                    FertilityAt = _city.Land.FertilityAt, IsOccupied = _life.Site.IsOccupied, IsIndestructible = _life.Site.IsIndestructible, MonumentAt = _life.Site.MonumentAt, HasBuilding = _life.Site.HasBuilding,
                    LandAt = _life.Site.LandAt, HasAllForts = () => _life.Site.HasAllForts, WhyNoObelisk = _life.Site.WhyNoObelisk, WhyNoSunTemple = _life.Site.WhyNoSunTemple,
                    HasSandstoneForMausoleum = () => _life.Site.HasSandstoneForMausoleum,
                },
                Patron = _life.Site.Patron,
            };
            _construction.Settled += _life.Site.OnBuilt;
            _life.Changed         += _construction.Forget;

            _life.Sounded       += _ => Events++;
            _life.Changed       += _ => Events++;
            _life.StatusChanged += () => Events++;
            _life.Taught        += _ => Events++;
            _life.Struck        += (_, _, _) => Events++;
            _life.Told          += _ => Events++;
            _life.Announced     += _ => Events++;
            _life.AnnouncedAt   += (_, _) => Events++;
            _life.RequestReady  += _ => Events++;
            _life.Warned        += _ => Events++;
            _life.Won           += () => Events++;
            _life.Lost          += () => Events++;
            ProgressAlone = Progress;
        }

        public SaveFile Snapshot() => _city.Snapshot();

        /// <summary>Of now and of the end of each day until now, or what goes on between two moments would leave no trace.</summary>
        public string Digests()
        {
            Remember(turn: 0);
            return $"{Convert.ToHexStringLower(_saved.GetCurrentHash())} {Convert.ToHexStringLower(_drawn.GetCurrentHash())}";
        }

        // All the chunks, with their lengths, so that nothing goes from one to the next unseen.
        private void Remember(int turn)
        {
            Draw(turn);
            var file = _city.Snapshot();
            for (int i = 0; i < Chunks; i++)
            {
                _saved.AppendData(BitConverter.GetBytes(file[i].Length));
                _saved.AppendData(file[i]);
            }
        }

        public void Draw(int turn)
        {
            _life.View.Turn = turn;
            _drawn.AppendData(Encoding.UTF8.GetBytes(Drawing.Of(_life, _city)));
        }

        public int Progress => TempleComplex.Has(_scene.Main.Type)
            ? _city.Buildings().Where(b => b.Type == _scene.Main.Type).Sum(b => int.PopCount(b.Altars)) * 50
            : _life.Records.MonumentsAsked.Sum(each => each.Progress ?? 0);

        /// <summary>The stone that it takes, and then the monument.</summary>
        public void Build()
        {
            _city.Funds = 20000;
            foreach (var yard in _scene.FullYards) Put(yard);
            foreach (var each in _city.Buildings().Where(b => b.Type == BuildingCatalog.StorageSpace))
            {
                var space = each;
                (space.Stored, space.Goods) = (_scene.Stone, 400);
            }
            Put(_scene.Main);
        }

        public void Undo()
        {
            if (!_construction.CanUndo) throw Failure("it cannot be undone");
            _construction.Undo();
            if (_city.Buildings().Any(b => b.InUse && b.Type == BuildingTypeOf(_scene.Main.Type))) throw Failure("it is still there after it was undone");
        }

        /// <summary>The road and the places of those who work on the monument.</summary>
        public void Surround()
        {
            if (_scene.BlocksLeft is { } left) BuildUntil(left);
            if (_scene.Road is var (from, to))
            {
                _construction.Preview(BuildTool.Road, from, to);
                Check(_construction.Commit(), "the road");
            }
            foreach (var spot in _scene.Around) Put(spot);
            // The first carpenter leaves at once, and the others later, one at a time.
            var guilds = _city.Buildings().Where(b => b.Type == Carpenters).ToArray();
            for (int i = 0; i < guilds.Length; i++) (guilds[i].Goods, guilds[i].Progress) = (200, Industry.WorkshopProgress * (guilds.Length - i) / guilds.Length);
            ProgressAlone = Progress;
        }

        /// <summary>The player says yes to losing it. Only the lighthouse of Alexandria stays.</summary>
        public void Demolish()
        {
            var part = _city.Buildings().First(b => b.InUse && b.Type == BuildingTypeOf(_scene.Main.Type));
            _construction.Preview(BuildTool.Clear, (part.X, part.Y), (part.X, part.Y));
            var result = _construction.Commit();
            bool stays = part.Type == BuildingCatalog.Pharos;
            if (result != (stays ? BuildResult.Indestructible : BuildResult.Done)) throw Failure($"clearing it gave {result}");
            if (_city.Buildings().Any(b => b.InUse && b.Type == part.Type) != stays) throw Failure("not all of it went");
        }

        // In the menus each size of a monument has a type of its own.
        private static int BuildingTypeOf(int type) => MonumentPlan.OfType(type) != null ? BuildingCatalog.Monument : Mausoleum.OfType(type) != null ? BuildingCatalog.Mausoleum : type;

        public void Pass(int from, int to)
        {
            for (int month = from; month < to; month++)
            {
                for (int day = 0; day < CityClock.DaysPerMonth; day++) PassDay();
                foreach (var (_, spot) in _scene.Later.Where(each => each.Month == month + 1)) Put(spot);
                if (_scene.Help.Contains(month + 1)) HelpToBuild();
            }
        }

        private void BuildUntil(int blocksLeft) => AskGod(monuments =>
        {
            var door = _city.Buildings().First(b => b is { Type: BuildingCatalog.Monument, Level: 0 });
            while (door.BlocksLeft > blocksLeft)
            {
                _city.Gods.StepsOfHelp = 2; // the last one does nothing
                monuments.Pyramids.ContinueHelp();
            }
            _city.Gods.StepsOfHelp = 0;
        });

        private void HelpToBuild() => AskGod(monuments => monuments.Pyramids.Help(2));

        private void AskGod(Action<Monuments> help)
        {
            var scene = new CityScene(_city, CityModels, new Random(1));
            help(Monuments.Of(scene, new Walking(scene), new Storage(scene)));
            _construction.Forget(scene.TakeTouched());
        }

        private void PassDay()
        {
            (_city.Funds, _city.Ratings.Health) = (20000, 50);
            foreach (var each in _city.Buildings())
            {
                var building = each;
                (building.FireRisk, building.DamageRisk) = (0, 0); // the village has nobody to look after them
            }
            var workplaces = _city.Buildings().Where(b => _scene.Around.Any(spot => spot.Type == b.Type)).ToArray();
            foreach (var yard in workplaces.Where(b => b.Type == Yard))
            {
                var spaces = yard.Cells().Skip(1).Select(at => _city.Building(_city.BuildingAt(at.X, at.Y))).ToArray();
                for (int i = 0; i < _scene.Goods.Length; i++) (spaces[i].Stored, spaces[i].Goods) = (_scene.Goods[i], 400);
            }
            foreach (var each in _city.Figures().Where(f => f.Type is Monuments.Stonemason or Monuments.Carpenter && f.IsHidden && f.Wait > _scene.LongestTask))
            {
                var worker = each;
                worker.Wait = _scene.LongestTask;
            }
            for (int step = 0; step < CityClock.StepsPerDay; step++)
            {
                foreach (var each in workplaces) // more than the people of the village
                {
                    var building = each;
                    (building.Workers, building.Misfortune) = (CityModels[building.Type].Employees, 0);
                }
                bool isHelped = _city.Gods.StepsOfHelp > 0;
                _life.Advance();
                if (isHelped) ProgressAlone = Progress;
                if (step % StepsBetweenLooks == 0) Seen.UnionWith(_city.Figures().Select(figure => (int)figure.Type));
            }
            Remember(_city.CurrentDay % Turning.Turns); // each day from another side
        }

        private void Put(Spot spot) => Check(Place(_construction, spot.Type, spot.X, spot.Y), $"{spot}");

        // Some yards are only to have the stone, and no road goes there.
        private void Check(BuildResult result, string what)
        {
            if (result is not (BuildResult.Done or BuildResult.NoRoad)) throw Failure($"{what} was not built: {result}");
        }

        private InvalidOperationException Failure(string what) => new($"{_scene.Name}: {what}");
    }
}
