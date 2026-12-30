using System.Security.Cryptography;
using System.Text;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;

/// <summary>
/// What building does, on invented ground that has a bit of everything: each kind of building in many places, and drags of the mouse. Each
/// line tells what was allowed, drawn, paid and told, to compare with what another version did.
/// </summary>
internal static class Placement
{
    private const int Size = 120, Funds = 100000;
    private const string Land = "Pharaoh_Terrain", General = "Pharaoh_General";

    // ---- The ground.

    private const int RiverWest = 100, RiverWidth = 8, RiverEnd = 80;
    private static readonly (int X, int Y) Quarry = (30, 20), Open = (75, 30), Crossing = (90, 65), Complex = (70, 90), Entry = (RiverWest + 3, 1),
        Pond = (52, 88), LyingPond = (46, 106), Walled = (64, 56), LoneWall = (80, 56), RoadPlace = (64, 70), Gate = (56, 68), Paved = (54, 75), DitchCrossing = (55, 78), PlainCrossing = (19, 55);
    private const int CliffEast = 35, CliffNorth = 85;

    private static readonly Lazy<CityMap> Ground = new(NewGround);

    private static CityMap NewGround()
    {
        const int border = (CityMap.GridSize - Size) / 2;
        var (images, terrain, edges) = (new byte[CityMap.GridCells * 4], new byte[CityMap.GridCells * 4], new byte[CityMap.GridCells]);
        var random = Enumerable.Range(0, CityMap.GridCells).Select(cell => (byte)(cell * 73 + (cell >> 3) * 31)).ToArray();

        Cover(0, 0, Size, Size, 0, new(Land, 321));
        Cover(25, 0, 75, 50, Terrain.Groundwater, new(Land, 253));
        Cover(66, 35, 5, 4, Terrain.Groundwater | Terrain.Meadow, new(Land, 1455));
        Piece(70, 26, 4, 363);
        Piece(80, 34, 2, 329);
        Piece(91, 32, 2, 333); // half of it under a causeway
        Piece(87, 66, 2, 329);
        Cover(RiverWest, 0, RiverWidth, RiverEnd, Terrain.Water, new(Land, 1057));
        Cover(Pond.X, Pond.Y, 4, 12, Terrain.Water, new(Land, 1057));
        Cover(LyingPond.X, LyingPond.Y, 12, 4, Terrain.Water, new(Land, 1057));
        Cover(5, 40, 14, 21, Terrain.Floodplain, new(Land, 900));

        // Around this corner there is something for every kind of building, and a road.
        Cover(Quarry.X, Quarry.Y - 1, 1, 1, Terrain.Road, new(Land, 1022));
        Cover(Quarry.X + 1, Quarry.Y - 1, 1, 1, Terrain.Tree, new(Land, 17));
        Cover(Quarry.X + 2, Quarry.Y - 1, 1, 1, Terrain.Marsh, new(Land, 100));
        Cover(Quarry.X - 1, Quarry.Y, 1, 1, Terrain.Rock, new(Land, 549));
        Cover(Quarry.X - 1, Quarry.Y + 1, 1, 1, Terrain.Rock, new(Land, 563));
        Cover(Quarry.X - 2, Quarry.Y, 1, 1, Terrain.Water, new(Land, 1057));
        Cover(Quarry.X + 1, Quarry.Y + 1, 1, 1, Terrain.Groundwater | Terrain.Meadow, new(Land, 1455));

        Cover(2, CliffNorth, CliffEast - 1, 34, Terrain.Rock | Terrain.Cliff, new(Land, 549));
        Cover(40, 85, 8, 8, Terrain.Rock, new(Land, 549));
        Cover(60, 56, 16, 2, Walls.Ground, Walls.Alone);
        Cover(60, 60, 7, 1, Walls.Ground, Walls.Alone);
        Cover(LoneWall.X, LoneWall.Y, 2, 2, Walls.Ground, Walls.Alone);

        Road(50, 70, 21, 1);
        Road(Gate.X + 2, 62, 1, 8);
        Road(82, Crossing.Y, 17, 1);
        Road(Crossing.X, 58, 1, 17);
        Cover(8, PlainCrossing.Y, 11, 1, Terrain.Floodplain | Terrain.Road, new(Land, 1366));
        Road(PlainCrossing.X, PlainCrossing.Y, 8, 1);
        Road(PlainCrossing.X, 52, 1, 7);
        Cover(50, Paved.Y, 11, 1, Terrain.Road, new(Land, 973));
        Cover(50, DitchCrossing.Y, 11, 1, Terrain.Ditch, Ditches.Dry);
        Road(DitchCrossing.X, 76, 1, 7);
        Cover(DitchCrossing.X, DitchCrossing.Y, 1, 1, Terrain.Road | Terrain.Ditch, Ditches.Crossing(isFull: false, isPaved: false));

        // Some of what can be cleared, and of what cannot.
        Cover(40, 6, 3, 2, Terrain.Tree, new(Land, 17));
        Cover(43, 6, 2, 2, Terrain.Rubble, new(Land, 200));
        Cover(45, 6, 2, 2, Terrain.Garden, new(General, Beautification.FirstGarden));
        Cover(47, 6, 1, 3, Terrain.Rock, new(Land, 549));
        Cover(48, 6, 1, 3, Terrain.Building, new(General, 792));
        Cover(49, 6, 2, 1, Terrain.Road, new(General, Beautification.FirstPlaza));
        Cover(40, 9, 11, 1, Terrain.Ditch, Ditches.Dry);
        Cover(49, 7, 2, 2, Walls.Ground, Walls.Alone);

        // What is beyond two of the corners is out of the map.
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if (x + y is < 12 or > 230) Cover(x, y, 1, 1, 0, null);

        var map = CityMap.Create(Size, 1, images, edges, terrain, random)!;
        (map.Groundwater, map.Fertility) = (new byte[CityMap.GridCells], new byte[CityMap.GridCells]);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++) (map.Groundwater[map.GridCell(x, y)], map.Fertility[map.GridCell(x, y)]) = ((byte)((x * 5 + y * 3) % 101), (byte)((x + y * 7) % 101));

        const int god = 2;
        map.Complex = GameImage.Complexes[god];
        foreach (var (x, y, image) in TempleComplex.YardOf(god, isStanding: false)) Put(Complex.X + x, Complex.Y + y, image, CityMap.SingleCell);
        for (int hall = 0; hall < TempleComplex.Halls; hall++)
            foreach (var (x, y) in Cells.Square(0, 0, TempleComplex.HallSize))
                Put(Complex.X + hall * TempleComplex.HallSize + x, Complex.Y + y, TempleComplex.HallOf(god, hall, false, 0), CityMap.EdgeOf(x, y, TempleComplex.HallSize));
        return map;

        void Put(int x, int y, GameImage image, byte edge) => map.SetCell(x, y, new CityCell(map.NumberOf(image), edge, Terrain.Building));

        void Road(int west, int north, int columns, int rows) => Cover(west, north, columns, rows, Terrain.Road, new(Land, 1022));

        void Piece(int west, int north, int size, int image)
        {
            foreach (var (x, y) in Cells.Square(0, 0, size))
            {
                int cell = (north + y + border) * CityMap.GridSize + west + x + border;
                BitConverter.TryWriteBytes(images.AsSpan(cell * 4), new GameImage(Land, image).ToNumber());
                edges[cell] = CityMap.EdgeOf(x, y, size);
            }
        }

        void Cover(int west, int north, int columns, int rows, Terrain what, GameImage? image)
        {
            for (int y = north; y < north + rows; y++)
                for (int x = west; x < west + columns; x++)
                {
                    int cell = (y + border) * CityMap.GridSize + x + border;
                    BitConverter.TryWriteBytes(images.AsSpan(cell * 4), image?.ToNumber() ?? 0);
                    BitConverter.TryWriteBytes(terrain.AsSpan(cell * 4), (uint)what);
                    edges[cell] = CityMap.SingleCell;
                }
        }
    }

    // ---- The city.

    // Every kind has a price of its own.
    private static readonly BuildingModels Models = BuildingModels.Parse("5,Road,{,4,}\n9,Clear,{,3,}\n10,Plot,{,10,}\n"
        + string.Concat(BuildingCatalog.All.Select((kind, i) => $"{kind.Type},Building,{{,{i * 7 + 101},}}\n")));

    private sealed class Purse : ITreasury
    {
        public int Funds { get; set; }
        public void Pay(int cost) => Funds -= cost;
    }

    /// <summary>Puts in words what building does: only what there is to say, and always with the cells in their order.</summary>
    private sealed class Bench
    {
        private readonly CityMap _map, _start;
        private readonly Purse _purse;
        private readonly List<(string What, (int X, int Y)[] Cells)> _told = [];
        private readonly int _funds;
        public Construction City { get; }

        /// <param name="change">What this ground has of its own.</param>
        public Bench(int type = 0, TestRules? rules = null, int funds = Funds, Action<CityMap>? change = null)
        {
            _map = Ground.Value.Copy();
            if (NumberOf(type) is { } monument) (_map.Monument, _map.Site) = (GameImage.MonumentsOf([monument]), GameImage.SiteOf([monument]));
            change?.Invoke(_map);
            _start = _map.Copy();
            _purse = new Purse { Funds = _funds = funds };
            City   = new Construction(_map, Models, _purse) { Rules = rules ?? Rules(), RiverEntry = Entry };
            City.Changed       += cells => Tell($"changed{cells.Count}", cells);
            City.Settled       += (cells, kind) => Tell($"settled{cells.Count}{(kind is { } built ? $"/{built.Type}" : "")}", cells);
            City.FerriesJoined += (one, other) => Tell("joined", [one, other]);
            void Tell(string what, IReadOnlyCollection<(int X, int Y)> cells) => _told.Add((what, cells.ToArray()));
        }

        private static int? NumberOf(int type) => MonumentPlan.OfType(type)?.Number ?? Obelisk.OfType(type)?.Number ?? Mausoleum.OfType(type)?.Number ?? RoyalTomb.OfType(type)?.Number
            ?? AlexandrianMonument.OfType(type)?.Number ?? type switch { SunTemple.Type => SunTemple.Number, Sphinx.Type => Sphinx.Number, AbuSimbel.Type => AbuSimbel.Number, _ => null };

        /// <summary>What was told since the last time, and then a digest of the cells in the order that they were told in.</summary>
        private string Told()
        {
            if (_told.Count == 0) return "";
            string told = $" {string.Join(',', _told.Select(each => each.What))}:{Digest(_told.SelectMany(each => each.Cells))}";
            _told.Clear();
            return told;
        }

        /// <summary>The cells that are not as in the beginning, and what they have now. Nothing if all of them are.</summary>
        private string Drawn()
        {
            var cells = Different().Select(at => (at.X, at.Y, Cell: _map.CellAt(at.X, at.Y)))
                .Select(at => $"{at.X},{at.Y}:{at.Cell.Image},{at.Cell.Edge},{(uint)at.Cell.Terrain},{at.Cell.Bridge},{at.Cell.IsMirrored}").ToArray();
            string drawn = cells.Length == 0 ? "" : $"drawn{cells.Length}:{Digest(cells)}";
            _cells?.TryAdd(drawn, string.Join(' ', cells));
            return $"{(drawn == "" ? "" : $" {drawn}")}{(_map.Complex == _start.Complex ? "" : $" {_map.Complex}")}";
        }

        public IEnumerable<(int X, int Y)> Different()
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    if (_map.CellAt(x, y) != _start.CellAt(x, y)) yield return (x, y);
        }

        /// <summary>What the player paid until now and did not get back.</summary>
        public int Paid => _funds - _purse.Funds;

        public string Free(BuildTool tool, (int X, int Y) at)
        {
            var free = City.FreeCells(tool, at.X, at.Y);
            return free.All(each => each) ? $"all{free.Length}" : !free.Any(each => each) ? $"none{free.Length}"
                : free.Length <= 16 ? string.Concat(free.Select(each => each ? '1' : '0')) : $"{free.Count(each => each)}of{free.Length}:{Digest(free.Select(each => each ? "1" : "0"))}";
        }

        /// <summary>What the mouse shows there, before the tool is on the map or after it.</summary>
        public string Hover(BuildTool tool, (int X, int Y) at) => $"free={Free(tool, at)}{(City.MayBuild(tool, at.X, at.Y) ? " may" : "")} ghost={Digest(City.SiteOf(tool, at.X, at.Y))}"
            + Digest(City.GhostOf(tool, at.X, at.Y).Select(piece => $"{piece.X},{piece.Y}:{piece.Image.Archive},{piece.Image.Index},{piece.Size}"));

        public string Preview(BuildTool tool, (int X, int Y) from, (int X, int Y) to, Doubt? allowed = null)
        {
            City.Preview(tool, from, to, allowed);
            return $"{(City.Previewed.Count == 0 ? "nothing" : "shown")}{(City.Doubt == Doubt.None ? "" : $" {City.Doubt}?")}{Shown()}{Drawn()}{Told()}";
        }

        private string Shown() => $"{(City.Cost == 0 ? "" : $" cost{City.Cost}")}{Of("cells", City.Previewed)}{Of("doomed", City.Doomed)}";

        public string Commit() => After($"{City.Commit()}");
        public string Cancel() => After("cancelled", City.Cancel);
        public string Undo() => After("undone", City.Undo);
        public string Abandon() => After("abandoned", City.Abandon);
        public string Forget(params (int X, int Y)[] cells) => After("forgotten", () => City.Forget(cells));

        private string After(string name, Action what)
        {
            what();
            return After(name);
        }

        private string After(string result) =>
            $"{result}{(Paid == 0 ? "" : $" paid{Paid}")}{(City.CanUndo ? " canundo" : "")}{(City.IsFerryWaiting ? $" waiting{Of("banks", City.OtherBanks)}" : "")}{Shown()}{Drawn()}{Told()}";

        private static string Of(string name, IReadOnlyCollection<(int X, int Y)> cells) => cells.Count == 0 ? "" : $" {name}{cells.Count}:{Digest(cells)}";
        private static string Digest(IEnumerable<(int X, int Y)> cells) => Digest(cells.Select(at => $"{at.X},{at.Y}"));
        private static string Digest(IEnumerable<string> items) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(';', items))))[..6];
    }

    private static TestRules Rules(Func<int, int, bool>? isOccupied = null, bool? hasBuilding = null, bool isForbidden = false) => new()
    {
        IsOccupied           = isOccupied,
        FertilityAt          = (x, y) => (x * 11 + y * 5) % 101,
        HasBuilding          = hasBuilding is { } answer ? _ => answer : null,
        HasAllForts          = () => isForbidden,
        HasAllDocks          = () => isForbidden,
        HasAllWarshipWharves = () => isForbidden,
        WhyNoObelisk         = obelisk => !isForbidden ? null : obelisk == Obelisk.Small ? BuildResult.ObeliskUnderWay : BuildResult.NoGraniteForLargeObelisk,
        WhyNoSunTemple       = () => isForbidden ? BuildResult.SunTempleUnderWay : null,
        HasSandstoneForMausoleum = () => !isForbidden,
    };

    // ---- Each kind of building.

    /// <summary>Where all of them are tried.</summary>
    private static readonly (string Name, (int X, int Y) At)[] Places =
    [
        ("open", Open), ("margin", (18, 45)), ("cliff", (CliffEast - 1, 100)), ("wall", Walled), ("road", RoadPlace), ("crossing", (Crossing.X - 1, Crossing.Y - 1)),
        ("river", (RiverWest - 1, 40)), ("complex", (Complex.X + 5, Complex.Y + 1)), ("edge", (115, 114)),
    ];

    /// <summary>Where this one can be built.</summary>
    private static (int X, int Y) HomeOf(BuildingKind kind) => kind switch
    {
        { Type: BuildingCatalog.Booth }          => Crossing,
        { Type: BuildingCatalog.Bandstand }      => (Crossing.X - 1, Crossing.Y),
        { Type: BuildingCatalog.Pavilion }       => (Crossing.X, Crossing.Y - 1),
        { Type: BuildingCatalog.FestivalSquare } => (Crossing.X - 2, Crossing.Y - 2),
        { Type: BuildingCatalog.Plaza }          => Paved,
        { Type: BuildingCatalog.Gatehouse }      => Gate,
        { Type: BuildingCatalog.SmallTomb }      => (CliffEast - 4, 100),
        { Type: BuildingCatalog.MediumTomb }     => (CliffEast - 6, 100),
        { Type: BuildingCatalog.LargeTomb }      => (18, CliffNorth + 16),
        { Type: BuildingCatalog.GrandTomb }      => (CliffEast - 14, 102),
        { Type: AbuSimbel.Type }                 => (CliffEast - 3, 100),
        { Type: BuildingCatalog.Pharos }         => (41, 87),
        { Type: TempleComplex.Altar or TempleComplex.Oracle } => (Complex.X + 5, Complex.Y + 1),
        { Site: Site.Shore or Site.Bank }        => (RiverWest + 1 - kind.Size, 20),
        { Site: Site.River }                     => (Pond.X, Pond.Y + 6),
        { Site: Site.ThickWall }                 => Walled,
        { Site: Site.Road }                      => RoadPlace,
        { IsMonument: true }                     => Open,
        _ when TempleComplex.Has(kind.Type)      => Open,
        _                                        => Quarry,
    };

    /// <summary>More places for those that have rules of their own.</summary>
    private static IEnumerable<(string Name, (int X, int Y) At)> MoreFor(BuildingKind kind)
    {
        if (kind.Site == Site.Crossing) yield return ("plaincrossing", (HomeOf(kind).X - Crossing.X + PlainCrossing.X, HomeOf(kind).Y - Crossing.Y + PlainCrossing.Y));
        if (kind.Site == Site.ThickWall) yield return ("lonewall", LoneWall);
        if (kind.Site == Site.Farmland) yield return ("plain", (8, 45));
        if (kind.Site == Site.Road)
        {
            yield return ("ditchcrossing", DitchCrossing);
            yield return ("plainroad", (10, PlainCrossing.Y));
        }
        if (kind.Site == Site.Bank)
            foreach (var (name, x, y) in new[] { ("plainwest", 3, 45), ("plaineast", 19, 45), ("plainnorth", 10, 38), ("plainsouth", 10, 61) }) yield return (name, (x, y));
        if (kind.Site is Site.Shore or Site.Bank)
        {
            yield return ("eastbank", (RiverWest + RiverWidth - 1, 20));
            yield return ("pondwest", (Pond.X + 1 - kind.Size, Pond.Y + 5));
            yield return ("pondeast", (Pond.X + 3, Pond.Y + 5));
            yield return ("pondnorth", (LyingPond.X + 5, LyingPond.Y + 1 - kind.Size));
            yield return ("pondsouth", (LyingPond.X + 5, LyingPond.Y + 3));
            yield return ("pondcorner", (Pond.X + 1 - kind.Size, Pond.Y));
        }
        if (kind.Site == Site.River)
        {
            yield return ("pondeast", (Pond.X + 3, Pond.Y + 6));
            yield return ("pondnorth", (LyingPond.X + 5, LyingPond.Y));
            yield return ("pondsouth", (LyingPond.X + 5, LyingPond.Y + 3));
            yield return ("wideriver", (RiverWest, 40));
        }
        if (TempleComplex.IsUpgrade(kind.Type)) yield return ("yard", (Complex.X + 12, Complex.Y + 4));
        if (AlexandrianMonument.OfType(kind.Type) is { IsOnRock: true }) yield return ("rockyard", (41, 88));
        // One cell to the side, the pieces of the causeway do not end on the shore.
        if (MonumentPlan.OfType(kind.Type) is Pyramid { Causeway: not null }) yield return ("nowaytowater", (Open.X + 1, Open.Y));
    }

    public static IReadOnlyList<int> Types { get; } = [.. BuildingCatalog.All.Select(kind => kind.Type)];

    // They run once, all together. Each one has its own ground.
    private static readonly Lazy<Dictionary<int, Task<(string Key, string Line)[]>>> Tried = new(() => Types.ToDictionary(type => type, type => Task.Run(() => Try(BuildingCatalog.Find(type)!).ToArray())));

    /// <summary>A line for each place and state of the city where a kind of building is tried, both ways if it has two.</summary>
    public static IReadOnlyList<(string Key, string Line)> Of(int type) => Tried.Value[type].GetAwaiter().GetResult();

    private static IEnumerable<(string Key, string Line)> Try(BuildingKind kind)
    {
        var home  = HomeOf(kind);
        var plain = BuildTool.For(kind);
        foreach (var tool in new[] { plain, plain.Turned() }.Distinct())
        {
            string way   = tool == plain ? "" : "/turned";
            var cells    = Construction.CellsOf(tool, home.X, home.Y).ToArray();
            var (first, middle, last) = (cells[0], cells[cells.Length / 2], cells[^1]);
            string asHome = At(new Bench(kind.Type), home);
            yield return ($"{kind.Type}/home{way}", At(new Bench(kind.Type), home, isCleared: true));
            // Only a few go on other cells when they are turned.
            if (tool == plain || !cells.SequenceEqual(Construction.CellsOf(plain, home.X, home.Y)))
                foreach (var (name, at) in Places.Concat(MoreFor(kind))) yield return ($"{kind.Type}/{name}{way}", At(new Bench(kind.Type), at, isCleared: true));
            if (tool != plain && tool.IsMirrored) continue;

            yield return State("occupied", new(kind.Type, Rules((x, y) => (x, y) == first)));
            yield return State("occupiedend", new(kind.Type, Rules((x, y) => (x, y) == last)));
            yield return State("rock", new(kind.Type, change: map => Add(map, Terrain.Rock, middle)));
            yield return State("rockend", new(kind.Type, change: map => Add(map, Terrain.Rock, last)));
            yield return State("wooded", new(kind.Type, change: map => Add(map, Terrain.Tree, first, last)));
            yield return State("clearstrees", new(kind.Type, change: map => Add(map, Terrain.Tree, first, last)) { City = { ClearsTrees = true } });
            yield return State("broke", new(kind.Type, funds: Construction.CreditLimit));
            yield return State("forbidden", new(kind.Type, Rules(isForbidden: true, hasBuilding: true)));
            yield return State("forbiddenandrock", new(kind.Type, Rules(isForbidden: true), change: map => Add(map, Terrain.Rock, middle)));
            yield return State("hasnothing", new(kind.Type, Rules(hasBuilding: false)));
            if (TempleComplex.IsUpgrade(kind.Type)) yield return ($"{kind.Type}/hasnothingopen{way}", At(new Bench(kind.Type, Rules(hasBuilding: false)), Open));
            // Nowhere is left for the way in, though the site itself is free.
            if (MonumentPlan.OfType(kind.Type) != null)
                yield return State("hemmedin", new(kind.Type, change: map => Add(map, Terrain.Rock, [.. cells.SelectMany(at => Cells.Square(at.X - 1, at.Y - 1, 3)).Distinct().Except(cells)])));
            if (kind.Site == Site.Shore) yield return ($"{kind.Type}/pondoccupied{way}", At(new Bench(kind.Type, Rules((x, y) => (x, y) == (Pond.X, Pond.Y + 5))), (Pond.X + 1 - kind.Size, Pond.Y + 5)));
            // A road that has a ditch under it is not a road to build over.
            if (kind.Site == Site.Crossing) yield return State("ditchunder", new(kind.Type, change: map => AddDitchUnder(map, (Crossing.X, Crossing.Y + 1))));
            if (kind.Type == BuildingCatalog.Gatehouse)
                yield return State("ditchunder", new(kind.Type, change: map => AddDitchUnder(map, cells.First(at => Gatehouse.IsPassage((at.X - home.X, at.Y - home.Y), tool.IsTurned)))));
            if (RoyalTomb.OfType(kind.Type) is { } tomb)
            {
                var entrance = tomb.Parts.First(part => part.Kind == TombPart.Entrance);
                var door     = (X: home.X + entrance.X, Y: home.Y + entrance.Y);
                var ways     = Cells.Sides.Select(side => (door.X + side.X, door.Y + side.Y)).Except(cells).ToArray();
                yield return State("nowaytodoor", new(kind.Type, change: map => Add(map, Terrain.Rock, ways)));
                yield return State("roadtodoor", new(kind.Type, change: map =>
                {
                    Add(map, Terrain.Rock, ways[1..]);
                    Add(map, Terrain.Road, ways[0]);
                }));
            }

            (string, string) State(string name, Bench bench) => ($"{kind.Type}/{name}{way}", At(bench, home) is var line && line == asHome ? "as home" : line);

            string At(Bench bench, (int X, int Y) at, bool isCleared = false)
            {
                string line = bench.Hover(tool, at), shown = bench.Preview(tool, at, at);
                bool isShown = bench.City.Previewed.Count > 0;
                if (shown != "nothing") line += $" | {shown}";
                if (isShown) line += $" | {bench.Hover(tool, at)} next={bench.Free(tool, (at.X + 1, at.Y))}";
                line += $" | {bench.Commit()}";
                if (!isShown) return line;
                line += $" | free={bench.Free(tool, at)} | {bench.Undo()}";
                if (!isCleared) return line;
                // Once more, and then it is cleared by the cell that it was held by.
                bench.Preview(tool, at, at);
                bench.Commit();
                return $"{line} | {bench.Preview(BuildTool.Clear, at, at)} | {bench.Commit()}";
            }
        }
    }

    private static void Add(CityMap map, Terrain what, params (int X, int Y)[] cells)
    {
        foreach (var at in cells) map.SetCell(at.X, at.Y, map.CellAt(at.X, at.Y) with { Terrain = map.TerrainAt(at.X, at.Y) | what });
    }

    private static void AddDitchUnder(CityMap map, (int X, int Y) road) => map.SetCell(road.X, road.Y,
        map.CellAt(road.X, road.Y) with { Image = map.NumberOf(Ditches.Crossing(isFull: false, isPaved: false)), Terrain = map.TerrainAt(road.X, road.Y) | Terrain.Ditch });

    // ---- The mouse goes from one place to another, and the player changes his mind.

    private static readonly Dictionary<string, Func<IEnumerable<(string Key, string Line)>>> Stories = new()
    {
        ["roads"] = Roads, ["plots"] = Plots, ["ground"] = GroundWorks, ["clearing"] = Clearing, ["doubts"] = Doubts, ["bridges"] = BusyBridges, ["ferries"] = FerryPairs, ["lonelyferry"] = LonelyFerry,
        ["upgrades"] = Upgrades, ["minds"] = ChangesOfMind, ["forgetting"] = Forgetting, ["looks"] = Looks, ["crossings"] = Crossings, ["anothertool"] = OverAnotherTool,
    };

    public static IReadOnlyList<string> StoryNames { get; } = [.. Stories.Keys];
    public static IReadOnlyList<(string Key, string Line)> Tell(string story) => [.. Stories[story]().Select(each => ($"{story}/{each.Key}", each.Line))];

    // What each digest of what is drawn stands for, while someone asks.
    [ThreadStatic] private static Dictionary<string, string>? _cells;

    /// <summary>The cells behind each word of the lines that begins with "drawn": x, y, image, edge, terrain, bridge and mirror. It builds everything again.</summary>
    public static IReadOnlyDictionary<string, string> CellsOf(string name)
    {
        _cells = [];
        try
        {
            if (int.TryParse(name, out int type)) _ = Try(BuildingCatalog.Find(type)!).Count();
            else Tell(name);
            return _cells;
        }
        finally
        {
            _cells = null;
        }
    }

    private static BuildTool Tool(int type) => BuildTool.For(BuildingCatalog.Find(type)!);

    /// <summary>Each drag on ground that nobody touched before, and then what is left of it after it is built and undone.</summary>
    private static IEnumerable<(string Key, string Line)> Drags(BuildTool tool, params (string Name, (int X, int Y) From, (int X, int Y) To)[] drags)
    {
        foreach (var (name, from, to) in drags)
        {
            var bench = new Bench();
            yield return (name, $"preview {bench.Preview(tool, from, to)} | commit {bench.Commit()} | undo {bench.Undo()}");
        }
    }

    private static IEnumerable<(string Key, string Line)> Roads() => Drags(BuildTool.Road,
        ("one", (70, 10), (70, 10)), ("northeast", (60, 10), (66, 4)), ("southeast", (60, 10), (66, 14)), ("southwest", (60, 10), (54, 14)), ("northwest", (60, 10), (54, 4)), ("east", (60, 10), (66, 10)), ("west", (60, 10), (54, 10)),
        ("aroundrocks", (46, 8), (49, 10)), ("acrossditch", (44, 12), (44, 8)), ("alongditch", (42, 9), (46, 9)), ("fromditch", (45, 9), (45, 12)), ("acrossedge", (22, 47), (12, 47)), ("alongedge", (19, 43), (19, 47)), ("inplain", (8, 44), (12, 50)),
        ("overroad", (52, 68), (54, 72)), ("besidepaved", (54, 73), (54, 76)), ("towater", (95, 10), (102, 10)), ("offmap", (115, 114), (118, 114)), ("intree", (41, 5), (41, 7)), ("nowhere", (60, 10), (47, 7)),
        ("splitspieces", (70, 25), (72, 30)), ("roundthewall", (61, 54), (61, 62)))
        .Concat(WithTrees(BuildTool.Road, (38, 6), (44, 5)));

    private static IEnumerable<(string Key, string Line)> Plots() => Drags(BuildTool.House,
        ("bytheroad", (60, 68), (63, 69)), ("toofar", (60, 62), (64, 69)), ("backwards", (64, 69), (60, 67)), ("mixed", (39, 5), (51, 10)), ("onedge", (17, 44), (21, 46)), ("offmap", (113, 113), (119, 119)), ("splitspieces", (69, 25), (72, 27)),
        ("overroad", (86, 64), (92, 67)), ("nothing", (103, 10), (104, 11)))
        .Concat(WithTrees(BuildTool.House, (39, 5), (51, 10)));

    private static IEnumerable<(string Key, string Line)> WithTrees(BuildTool tool, (int X, int Y) from, (int X, int Y) to)
    {
        var bench = new Bench { City = { ClearsTrees = true } };
        yield return ("withtrees", $"preview {bench.Preview(tool, from, to)} | commit {bench.Commit()} | undo {bench.Undo()}");
    }

    private static IEnumerable<(string Key, string Line)> GroundWorks()
    {
        var all = new (string Name, int Type, (string, (int, int), (int, int))[] Drags)[]
        {
            ("garden", BuildingCatalog.Garden, [("square", (60, 10), (66, 15)), ("besideothers", (44, 4), (48, 8)), ("onedge", (17, 44), (21, 46)), ("overroad", (62, 69), (66, 71))]),
            ("plaza", BuildingCatalog.Plaza, [("row", (50, 75), (60, 75)), ("square", (52, 74), (58, 76)), ("notpaved", (62, 69), (66, 71)), ("besideothers", (49, 5), (51, 7))]),
            ("wall", BuildingCatalog.Wall, [("long", (60, 52), (72, 55)), ("tall", (68, 48), (72, 55)), ("besideothers", (76, 55), (79, 57)), ("back", (72, 53), (62, 52)), ("overroad", (62, 69), (66, 71)), ("blocked", (38, 6), (52, 6))]),
            ("ditch", BuildingCatalog.Ditch, [("alone", (60, 10), (64, 14)), ("acrossroad", (61, 68), (61, 73)), ("alongroad", (62, 70), (66, 70)), ("besidepaved", (58, 73), (58, 77)), ("joins", (61, 78), (64, 80)), ("inplain", (8, 44), (12, 48)), ("onedge", (22, 47), (12, 47)), ("again", (52, 78), (58, 78))]),
        };
        return all.SelectMany(each => Drags(Tool(each.Type), each.Drags).Concat(WithTrees(Tool(each.Type), (39, 5), (51, 7))).Select(line => ($"{each.Name}/{line.Key}", line.Line)));
    }

    private static IEnumerable<(string Key, string Line)> Clearing()
    {
        foreach (var line in Drags(BuildTool.Clear, ("mixed", (39, 5), (51, 10)), ("nothing", (60, 10), (62, 12)), ("walls", (60, 55), (70, 61)), ("road", (55, 69), (60, 71)), ("crossing", (88, 63), (92, 67)), ("ditches", (53, 77), (57, 79)),
            ("plainroad", (15, 52), (22, 56)), ("paved", (52, 74), (56, 76)), ("water", (98, 10), (102, 12)), ("offmap", (113, 113), (119, 119)), ("backwards", (51, 10), (39, 5)))) yield return line;

        // The floodplain is as the city says, and what was there when the map opened is not.
        var land = new Bench(rules: new TestRules { LandAt = _ => new GameImage(Land, 901), FertilityAt = (_, _) => 50 });
        yield return ("floodplain", $"{land.Preview(BuildTool.Clear, (15, 52), (22, 56))} | {land.Commit()}");

        var twice = new Bench();
        twice.Preview(BuildTool.House, (60, 68), (63, 69));
        twice.Commit();
        yield return ("plots", $"{twice.Preview(BuildTool.Clear, (61, 68), (62, 71))} | {twice.Commit()}");

        var broke = new Bench(funds: Construction.CreditLimit);
        yield return ("broke", $"{broke.Preview(BuildTool.Clear, (39, 5), (51, 10))} | {broke.Commit()}");
    }

    private static IEnumerable<(string Key, string Line)> Doubts()
    {
        const int west = 60, north = 5;
        (int X, int Y)[] monument = [.. Cells.Square(west, north, 3)];
        foreach (var allowed in Enum.GetValues<Doubt>().Select(doubt => (Doubt?)doubt).Prepend(null))
        {
            string name = allowed is { } only ? only.ToString().ToLowerInvariant() : "unasked";
            var bench = NewBench();
            yield return (name, $"{bench.Preview(BuildTool.Clear, (52, 86), (75, 98), allowed)} | {bench.Commit()}");
            // A monument is worth asking about before anything else.
            bench = NewBench();
            yield return ($"{name}/monument", $"{bench.Preview(BuildTool.Clear, (west + 2, north), (west + 7, north + 1), allowed)} | {bench.Commit()}");
        }
        var kept = new Bench(rules: new TestRules { IsIndestructible = (x, y) => x >= 45 });
        yield return ("indestructible", $"{kept.Preview(BuildTool.Clear, (45, 5), (51, 10))} | {kept.Commit()}");
        yield return ("partlyindestructible", $"{kept.Preview(BuildTool.Clear, (39, 5), (51, 10))} | {kept.Commit()}");

        // A fort by the complex and a bridge over the pond.
        Bench NewBench()
        {
            var bench = new Bench(rules: new TestRules { MonumentAt = (x, y) => monument.Contains((x, y)) ? monument : null });
            foreach (var (type, at) in new[] { (Forts.Archers, (60, 90)), (BuildingCatalog.LowBridge, (Pond.X, Pond.Y + 6)), (BuildingCatalog.StorageYard, (west, north)), (Forts.Infantry, (west + 4, north + 1)) })
            {
                bench.Preview(Tool(type), at, at);
                bench.Commit();
            }
            return bench;
        }
    }

    private static IEnumerable<(string Key, string Line)> BusyBridges()
    {
        bool isBusy = false;
        var at    = (Pond.X, Y: Pond.Y + 6);
        var bench = new Bench(rules: Rules((x, y) => isBusy && (x, y) == (Pond.X + 1, at.Y)));
        yield return ("built", $"{bench.Preview(Tool(BuildingCatalog.LowBridge), at, at)} | {bench.Commit()}");
        yield return ("another", $"{bench.Hover(Tool(BuildingCatalog.LowBridge), at)} | {bench.Preview(Tool(BuildingCatalog.LowBridge), at, at)} | {bench.Commit()}");
        yield return ("roads", $"{bench.Preview(BuildTool.Road, (at.X - 3, at.Y), (at.X + 7, at.Y))} | {bench.Commit()}");
        isBusy = true;
        yield return ("busy", $"{bench.Preview(BuildTool.Clear, at, at)} | {bench.Commit()}");
        yield return ("busybesideroad", $"{bench.Preview(BuildTool.Clear, (at.X - 1, at.Y), at)} | {bench.Commit()}");
        isBusy = false;
        yield return ("free", $"{bench.Preview(BuildTool.Clear, at, at)} | {bench.Commit()}");
    }

    private static readonly (int X, int Y) WestBank = (RiverWest - 1, 20), EastBank = (RiverWest + RiverWidth - 1, 20);

    private static IEnumerable<(string Key, string Line)> FerryPairs()
    {
        var ferry = Tool(BuildingCatalog.Ferry);
        foreach (bool hasRoads in new[] { false, true })
        {
            string way = hasRoads ? "withroads/" : "";
            var bench  = new Bench();
            if (hasRoads)
                foreach (int x in new[] { WestBank.X - 1, EastBank.X + 2 })
                {
                    bench.Preview(BuildTool.Road, (x, 20), (x, 20));
                    bench.Commit();
                }
            yield return ($"{way}first", $"{bench.Hover(ferry, WestBank)} | {bench.Preview(ferry, WestBank, WestBank)} | {bench.Hover(ferry, WestBank)} | {bench.Commit()}");
            yield return ($"{way}same", $"{bench.Hover(ferry, WestBank)} | {bench.Preview(ferry, WestBank, WestBank)} | {bench.Commit()}");
            yield return ($"{way}samebank", $"{bench.Hover(ferry, (WestBank.X, 30))} | {bench.Preview(ferry, (WestBank.X, 30), (WestBank.X, 30))} | {bench.Commit()}");
            yield return ($"{way}far", $"{bench.Hover(ferry, (EastBank.X, 60))} | {bench.Preview(ferry, (EastBank.X, 60), (EastBank.X, 60))} | {bench.Commit()}");
            yield return ($"{way}second", $"{bench.Hover(ferry, EastBank)} | {bench.Preview(ferry, EastBank, EastBank)} | {bench.Hover(ferry, EastBank)} | {bench.Commit()}");
            yield return ($"{way}undone", bench.Undo());
            yield return ($"{way}undoneagain", bench.Undo());
        }

        var given = new Bench();
        given.Preview(ferry, WestBank, WestBank);
        given.Commit();
        given.Preview(ferry, EastBank, EastBank);
        yield return ("abandoned", given.Abandon());
        yield return ("abandonedagain", given.Abandon());
        given.Preview(ferry, WestBank, WestBank);
        given.Commit();
        yield return ("roadmeanwhile", $"{given.Preview(BuildTool.Road, (90, 20), (95, 20))} | {given.Commit()} | {given.Undo()} | {given.Undo()}");

        var broke = new Bench(funds: Construction.CreditLimit + 1);
        broke.Preview(BuildTool.Road, (90, 20), (95, 20));
        broke.Commit();
        yield return ("broke", $"{broke.Preview(ferry, WestBank, WestBank)} | {broke.Commit()}");
    }

    /// <summary>A landing that lost its pair takes a new one.</summary>
    private static IEnumerable<(string Key, string Line)> LonelyFerry()
    {
        var ferry = Tool(BuildingCatalog.Ferry);
        foreach (var (name, first, second) in new[] { ("oldfirst", WestBank, EastBank), ("oldsecond", EastBank, WestBank) })
        {
            var bench = new Bench(rules: new TestRules { LoneFerryAt = (x, y) => Cells.Square(WestBank.X, WestBank.Y, FerryLanes.LandingSize).Contains((x, y)) ? WestBank : null },
                change: map =>
                {
                    foreach (var (x, y) in Cells.Square(0, 0, FerryLanes.LandingSize))
                        map.SetCell(WestBank.X + x, WestBank.Y + y, new CityCell(map.NumberOf(Shore.ImageOf(BuildingCatalog.Ferry, 1)), CityMap.EdgeOf(x, y, FerryLanes.LandingSize),
                            Terrain.Building | map.TerrainAt(WestBank.X + x, WestBank.Y + y) & Terrain.Water));
                });
            foreach (var at in new[] { first, second })
                yield return ($"{name}/{(at == first ? "one" : "other")}", $"{bench.Hover(ferry, at)} | {bench.Preview(ferry, at, at)} | {bench.Hover(ferry, at)} | {bench.Commit()}");
            yield return ($"{name}/undone", bench.Undo());
        }
    }

    private static IEnumerable<(string Key, string Line)> Upgrades()
    {
        var at    = (X: Complex.X + 5, Y: Complex.Y + 1);
        var bench = new Bench();
        foreach (var (name, type) in new[] { ("altar", TempleComplex.Altar), ("anotheraltar", TempleComplex.Altar), ("oracle", TempleComplex.Oracle), ("anotheroracle", TempleComplex.Oracle) })
            yield return (name, $"{bench.Hover(Tool(type), at)} | {bench.Preview(Tool(type), at, at)} | {bench.Commit()}");
        yield return ("undone", bench.Undo());
        yield return ("cleared", $"{bench.Preview(BuildTool.Clear, at, at)} | {bench.Commit()}");
    }

    /// <summary>The tool changes before anything is built, and what each one leaves is seen by the next.</summary>
    private static IEnumerable<(string Key, string Line)> ChangesOfMind()
    {
        var bench = new Bench { City = { ClearsTrees = true } };
        var (yard, garden) = (Tool(BuildingCatalog.StorageYard), Tool(BuildingCatalog.Garden));
        yield return ("nothing", $"{bench.Commit()} | {bench.Undo()} | {bench.Cancel()}");
        yield return ("plots", bench.Preview(BuildTool.House, (39, 4), (45, 8)));
        yield return ("moreplots", bench.Preview(BuildTool.House, (39, 4), (47, 10)));
        yield return ("fewerplots", bench.Preview(BuildTool.House, (39, 4), (41, 5)));
        yield return ("roads", bench.Preview(BuildTool.Road, (39, 4), (51, 11)));
        yield return ("yard", $"{bench.Hover(yard, (40, 3))} | {bench.Preview(yard, (40, 3), (40, 3))}");
        yield return ("nextyard", $"{bench.Hover(yard, (41, 3))} | {bench.Preview(yard, (41, 3), (41, 3))}");
        yield return ("overtheyard", $"{bench.Hover(BuildTool.House, (42, 4))} | {bench.Hover(Tool(BuildingCatalog.Bazaar), (42, 4))}");
        yield return ("clearing", bench.Preview(BuildTool.Clear, (39, 4), (51, 10)));
        yield return ("cancelled", bench.Cancel());
        yield return ("garden", $"{bench.Preview(garden, (39, 4), (47, 8))} | {bench.Commit()}");
        yield return ("gardenover", $"{bench.Preview(yard, (60, 10), (60, 10))} | {bench.Commit()}");
        // The undo is of the last thing built, whatever is on the way.
        yield return ("previewandundo", $"{bench.Preview(BuildTool.Road, (59, 9), (59, 14))} | {bench.Undo()} | {bench.Undo()}");
        yield return ("noundoofclearing", $"{bench.Preview(garden, (60, 10), (62, 12))} | {bench.Commit()} | {bench.Preview(BuildTool.Clear, (60, 10), (61, 10))} | {bench.Commit()} | {bench.Undo()}");
        yield return ("complexinmind", $"{bench.Preview(Tool(BuildingCatalog.FirstComplex), Open, Open)} | {bench.Cancel()}");
    }

    /// <summary>The city changes the ground by itself, under what is shown and under what may be undone.</summary>
    private static IEnumerable<(string Key, string Line)> Forgetting()
    {
        CityMap? ground = null;
        var bench = new Bench(change: map => ground = map);
        void Change(int x, int y) => ground!.SetCell(x, y, ground.CellAt(x, y) with { Terrain = Terrain.Rubble });

        bench.Preview(BuildTool.House, (60, 10), (62, 12));
        Change(61, 11);
        Change(70, 10);
        yield return ("shown", $"{bench.Forget((61, 11), (70, 10))} | {bench.Cancel()}");
        yield return ("built", $"{bench.Preview(BuildTool.House, (60, 14), (62, 16))} | {bench.Commit()}");
        yield return ("elsewhere", $"{bench.Forget((61, 11), (70, 10))}");
        Change(61, 15);
        yield return ("under", $"{bench.Forget((70, 10), (61, 15))} | {bench.Undo()}");
    }

    private static IEnumerable<(string Key, string Line)> Looks()
    {
        // The statues of the patron, and those that the player turns.
        for (int patron = 0; patron < BuildingCatalog.Gods; patron++)
        {
            var bench = new Bench { City = { Patron = patron } };
            foreach (var gate in new[] { Tool(BuildingCatalog.Gatehouse), Tool(BuildingCatalog.Gatehouse).Turned() })
                yield return ($"patron{patron}{(gate.IsTurned ? "/turned" : "")}", $"{bench.Hover(gate, Gate)} | {bench.Preview(gate, Gate, Gate)}");
        }
        var statue = Tool(BuildingCatalog.MediumStatue);
        var ground = new Bench();
        for (int look = 0; look < 16; look++, statue = statue.Turned()) yield return ($"statue{look}", $"{ground.Hover(statue, Quarry)} | {ground.Preview(statue, Quarry, Quarry)}");
    }

    private static IEnumerable<(string Key, string Line)> Crossings()
    {
        // The roads cross in the middle of the square, and only these of its sides have more of them.
        var square = Tool(BuildingCatalog.FestivalSquare);
        var (x, y) = (60, 10);
        (int X, int Y)[] inside = [.. Enumerable.Range(0, 5).SelectMany(i => new[] { (x + i, y + 2), (x + 2, y + i) }).Distinct()], outside = [(x + 2, y - 1), (x + 5, y + 2), (x + 2, y + 5), (x - 1, y + 2)];
        for (int sides = 0; sides <= outside.Length; sides++)
        {
            int more  = sides;
            var bench = new Bench(change: map =>
            {
                foreach (var at in inside.Concat(outside[..more])) map.SetCell(at.X, at.Y, new CityCell(map.NumberOf(new(Land, 1022)), CityMap.SingleCell, Terrain.Road));
            });
            yield return ($"square{sides}", $"{bench.Hover(square, (x, y))} | {bench.Preview(square, (x, y), (x, y))} | {bench.Hover(square, (x, y))} | {bench.Commit()}");
        }

        // Whether a road with a ditch under it will do goes by the tool of the last preview, and not by the one that is asked about.
        var ditched   = new Bench(change: map => AddDitchUnder(map, (Crossing.X, Crossing.Y + 1)));
        var bandstand = Tool(BuildingCatalog.Bandstand);
        var place     = HomeOf(bandstand.Kind!);
        yield return ("overditch", ditched.Hover(bandstand, place));
        yield return ("overditch/tried", $"{ditched.Preview(bandstand, place, place)} | {ditched.Hover(bandstand, place)} | {ditched.Commit()}");
        yield return ("overditch/plots", $"{ditched.Preview(BuildTool.House, (60, 10), (60, 10))} | {ditched.Hover(bandstand, place)}");
        yield return ("overditch/roadblock", $"{ditched.Preview(Tool(BuildingCatalog.Roadblock), (60, 10), (60, 10))} | {ditched.Hover(bandstand, place)}");
        yield return ("overditch/booth", $"{ditched.Preview(Tool(BuildingCatalog.Booth), (60, 10), (60, 10))} | {ditched.Hover(bandstand, place)}");
    }

    /// <summary>What one tool shows on the map, for another that is asked about: one for each rule.</summary>
    private static IEnumerable<(string Key, string Line)> OverAnotherTool()
    {
        var (altar, bridge, complex) = (Tool(TempleComplex.Altar), Tool(BuildingCatalog.LowBridge), (Complex.X + 5, Complex.Y + 1));
        var cases = new (string Name, BuildTool Shown, (int X, int Y) From, (int X, int Y) To, BuildTool Asked, (int X, int Y) At)[]
        {
            Over("shore", Tool(BuildingCatalog.FishingWharf), WestBank, BuildingCatalog.Shipwright, (WestBank.X - 1, WestBank.Y)),
            Over("lift", Tool(BuildingCatalog.FishingWharf), WestBank, BuildingCatalog.WaterLift, WestBank),
            Over("ferry", Tool(BuildingCatalog.FishingWharf), WestBank, BuildingCatalog.Ferry, WestBank),
            Over("upgrade", altar, complex, TempleComplex.Oracle, Open),
            Over("causeway", Tool(BuildingCatalog.Granary), Open, 140183, Open),
            ("thickwall", BuildTool.Clear, Walled, Walled, Tool(BuildingCatalog.Tower), Walled),
            Over("gatehouse", Tool(BuildingCatalog.Bazaar), Gate, BuildingCatalog.Gatehouse, Gate),
            Over("abusimbel", Tool(BuildingCatalog.SmallTomb), HomeOf(Tool(BuildingCatalog.SmallTomb).Kind!), AbuSimbel.Type, HomeOf(Tool(AbuSimbel.Type).Kind!)),
            Over("tomb", Tool(AbuSimbel.Type), HomeOf(Tool(AbuSimbel.Type).Kind!), BuildingCatalog.SmallTomb, HomeOf(Tool(BuildingCatalog.SmallTomb).Kind!)),
            Over("lighthouse", BuildTool.House, (43, 93), BuildingCatalog.Pharos, (41, 87)),
            ("pavedroad", BuildTool.Clear, Paved, Paved, Tool(BuildingCatalog.Plaza), Paved),
            Over("roadblock", Tool(BuildingCatalog.Booth), Crossing, BuildingCatalog.Roadblock, Crossing),
            Over("crossing", Tool(BuildingCatalog.Roadblock), Crossing, BuildingCatalog.Booth, Crossing),
        };
        foreach (var (name, shown, from, to, asked, at) in cases)
        {
            var bench = new Bench();
            yield return (name, $"{bench.Preview(shown, from, to)} | {bench.Hover(asked, at)}");
        }

        // The water is back while it is shown, so there is room for another bridge.
        var start  = (Pond.X, Pond.Y + 6);
        var ground = new Bench();
        ground.Preview(bridge, start, start);
        ground.Commit();
        yield return ("bridge", $"{ground.Preview(BuildTool.Clear, start, start)} | {ground.Hover(bridge, start)}");

        static (string, BuildTool, (int, int), (int, int), BuildTool, (int, int)) Over(string name, BuildTool shown, (int X, int Y) place, int asked, (int X, int Y) at) => (name, shown, place, place, Tool(asked), at);
    }

    // ---- What is left on the map.

    /// <summary>The cells and the money that are not as before after each kind is shown and given up, or built and undone. And how many of them there was something to give up of.</summary>
    public static (IReadOnlyList<string> Left, int Shown) LeftBehind()
    {
        var (left, shown) = (new List<string>(), 0);
        var kinds = BuildingCatalog.All.ToArray();
        for (int i = 0; i < kinds.Length; i++)
        {
            var (kind, next) = (kinds[i], kinds[(i + 1) % kinds.Length]);
            var (home, other) = (HomeOf(kind), HomeOf(next));
            var bench = new Bench(kind.Type);
            foreach (var tool in new[] { BuildTool.For(kind), BuildTool.For(kind).Turned() })
            {
                bench.City.Preview(tool, home, home);
                if (bench.Different().Any()) shown++;
                // Another in the same place, which may not go there, and one that does in its own.
                if (!NeedsFiles(next)) bench.City.Preview(BuildTool.For(next), home, home);
                if (!NeedsFiles(next)) bench.City.Preview(BuildTool.For(next), other, other);
                bench.City.Preview(BuildTool.House, (39, 4), (47, 10));
                bench.City.Cancel();
                Check("cancelled");
                bench.City.Preview(tool, home, home);
                bench.City.Commit();
                bench.City.Undo();
                Check("undone");

                void Check(string moment)
                {
                    if (bench.Different().ToArray() is { Length: > 0 } cells) left.Add($"{kind.Type} {moment}: {string.Join(' ', cells)}");
                    if (bench.Paid != 0) left.Add($"{kind.Type} {moment}: {bench.Paid} of money");
                }
            }
        }
        return (left, shown);
    }

    /// <summary>The kinds that are still fine where they are shown when someone walks into the cell that they are held by.</summary>
    public static IEnumerable<int> UnmovedByWalkers() => BuildingCatalog.All.Where(kind =>
    {
        bool hasCome = false;
        var (tool, home) = (BuildTool.For(kind), HomeOf(kind));
        var bench = new Bench(kind.Type, Rules((x, y) => hasCome && (x, y) == home));
        bench.City.Preview(tool, home, home);
        hasCome = true;
        return bench.City.FreeCells(tool, home.X, home.Y).All(isFree => isFree);
    }).Select(kind => kind.Type);

    // The map knows only the files of the monuments that its city has.
    private static bool NeedsFiles(BuildingKind kind) => Obelisk.OfType(kind.Type) != null || Mausoleum.OfType(kind.Type) != null || kind.Type is SunTemple.Type or Sphinx.Type;
}
