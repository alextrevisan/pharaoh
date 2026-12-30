using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;
using static Pharaoh.Core.GameData.BuildingCatalog;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The city seen by a single matter. The buildings that have to do with it stay, the others become flat ground, and
    /// columns over them tell how well they are served or how much they risk.
    /// </summary>
    internal class Overlays(CityScene scene, Efficiency efficiency)
    {
        /// <summary>What is wrong with a building. Each has an icon and a line of text, in this order.</summary>
        [Flags]
        public enum Problem
        {
            None = 0, Collapse = 1, Fire = 2, Disease = 4, Vacant = 8, Malaria = 0x10, Sick = 0x20, Crime = 0x40, Devolving = 0x80,
            NoMaterial = 0x100, NoWorkers = 0x200, FewWorkers = 0x400, Looking = 0x1000, Frogs = 0x2000,
        }

        private enum Tint { Plain = 0, ByHeight = 1, Water = 12 }

        private const string General = "Pharaoh_General", Land = "Pharaoh_Terrain";
        private const int Column = 1541, Coins = 1556, Icons = 2663;                       // of the general images
        private const int Flat = 581, FlatHouse = 585, Sand = 321, Pleasant = 625, PleasantHouse = 635, Ground = 645, HouseGround = 648;
        private const int Zoo = 226, Tallest = 10, HighRisk = 800, WellReach = 2, Levels = 10;

        private const Terrain Cliff = Terrain.Rock | Terrain.Cliff;
        private const Terrain Walls = Terrain.Wall | Terrain.Brick | (Terrain)0x400000;
        /// <summary>The ground that keeps its look even where the overlay colors the land.</summary>
        private const Terrain Obstacles = (Terrain)0x26341777;

        private static readonly int[] Shows = [Booth, JugglerSchool, Bandstand, Conservatory, Pavilion, DanceSchool, SenetHouse, FestivalSquare, Zoo];
        private static readonly int[] Army = [40, 44, 45, 54, 55, 56, 57, 58, 59, 172, 173, 168, 169, 170, 171, 200, 201, 202, 94, 185, 186, 95, 181, 182];

        /// <summary>The buildings that stay as they are.</summary>
        private static readonly Dictionary<Overlay, HashSet<int>> Kept = new()
        {
            [Overlay.Religion]      = [150, FestivalSquare, 98, ..Enumerable.Range(140, 5), ..Enumerable.Range(60, 10), 210],
            [Overlay.Fire]          = [Firehouse],
            [Overlay.Damage]        = [Architect],
            [Overlay.Crime]         = [Police, Courthouse, 40, 44, 45, 57],
            [Overlay.Entertainment] = [..Shows],
            [Overlay.Jugglers]      = [Booth, JugglerSchool],
            [Overlay.Musicians]     = [Bandstand, Conservatory],
            [Overlay.Dancers]       = [Pavilion, DanceSchool],
            [Overlay.SenetPlayers]  = [SenetHouse],
            [Overlay.Zookeepers]    = [Zoo],
            [Overlay.Education]     = [ScribalSchool, Library],
            [Overlay.Schools]       = [ScribalSchool],
            [Overlay.Libraries]     = [Library],
            [Overlay.Dentists]      = [Dentist],
            [Overlay.Physicians]    = [Physician],
            [Overlay.Apothecaries]  = [Apothecary],
            [Overlay.Mortuaries]    = [Mortuary],
            [Overlay.Taxes]         = [TaxCollector, 87, ..Enumerable.Range(FirstPalace, 3)],
            [Overlay.Bazaars]       = [Bazaar, 190, Granary, 191, StorageYard, 193, StorageSpace],
            [Overlay.Disease]       = [Physician],
            [Overlay.Water]         = [Well, WaterSupply],
            [Overlay.Malaria]       = [Apothecary],
            [Overlay.Defenses]      = [..Army],
            [Overlay.Magistrates]   = [Courthouse],
            [Overlay.Efficiency] = [], [Overlay.Employment] = [], [Overlay.Mood] = [], [Overlay.FoodStocks] = [],
        };

        /// <summary>The people and animals that are seen.</summary>
        private static readonly Dictionary<Overlay, HashSet<int>> Seen = new()
        {
            [Overlay.Religion]      = [FigureType.Priest],
            [Overlay.Fire]          = [Fires.Marshal, FigureType.Native, FigureType.Missionary],
            [Overlay.Damage]        = [FigureType.Architect],
            [Overlay.Crime]         = [FigureType.Constable, FigureType.Magistrate, FigureType.Protester, FigureType.Thief, FigureType.TombRobber, FigureType.Archer, FigureType.Infantryman, FigureType.Charioteer, FigureType.Standard],
            [Overlay.Entertainment] = [FigureType.Juggler, FigureType.Musician, FigureType.Dancer, FigureType.SenetPlayer, FigureType.Zookeeper],
            [Overlay.Jugglers]      = [FigureType.Juggler],
            [Overlay.Musicians]     = [FigureType.Musician],
            [Overlay.Dancers]       = [FigureType.Dancer],
            [Overlay.SenetPlayers]  = [FigureType.SenetPlayer],
            [Overlay.Zookeepers]    = [FigureType.Zookeeper],
            [Overlay.Education]     = [FigureType.Teacher, FigureType.Librarian],
            [Overlay.Schools]       = [FigureType.Teacher],
            [Overlay.Libraries]     = [FigureType.Librarian],
            [Overlay.Dentists]      = [FigureType.Dentist],
            [Overlay.Physicians]    = [FigureType.Physician],
            [Overlay.Apothecaries]  = [FigureType.Herbalist],
            [Overlay.Mortuaries]    = [FigureType.Embalmer],
            [Overlay.Taxes]         = [FigureType.TaxCollector],
            [Overlay.Bazaars]       = [FigureType.BazaarTrader, FigureType.BazaarBuyer, FigureType.BazaarBoy, FigureType.FishingBoat],
            [Overlay.Disease]       = [FigureType.Physician, FigureType.Plagued],
            [Overlay.Water]         = [FigureType.WaterCarrier],
            [Overlay.Malaria]       = [FigureType.Herbalist],
            [Overlay.Defenses]      = [FigureType.Archer, FigureType.Infantryman, FigureType.Charioteer, FigureType.Standard, ..Enumerable.Range(FigureType.Native, FigureType.Ballista - FigureType.Native + 1),
                FigureType.Transport, FigureType.Warship, FigureType.Constable, FigureType.EnemyTransport, FigureType.EnemyWarship],
            [Overlay.Magistrates]   = [FigureType.Magistrate],
            [Overlay.Efficiency]    = [Carts.Man],
            [Overlay.Employment]    = [Figure.Recruiter],
            [Overlay.Mood]          = [],
            [Overlay.FoodStocks]    = [FigureType.BazaarTrader, FigureType.BazaarBuyer, FigureType.BazaarBoy, FigureType.FishingBoat],
            [Overlay.Closed]        = [],
        };

        private readonly SavedCity _city = scene.City;
        private readonly CityMap _map    = scene.Map;
        private HashSet<(int X, int Y)> _nearWells = [];
        private readonly GameImage?[] _shown = new GameImage?[scene.Map.Size * scene.Map.Size];

        public Overlay Current { get; private set; }
        /// <summary>Of the view.</summary>
        public int Turn { get; set; }

        /// <summary>The images that the overlays put on the ground.</summary>
        public static IEnumerable<GameImage> Images =>
            new[] { (Flat, 8), (Sand, 8), (Pleasant, Levels), (PleasantHouse, Levels), (Ground, 3), (HouseGround, 3) }
                .SelectMany(each => Enumerable.Range(each.Item1, each.Item2)).Select(index => new GameImage(Land, index));

        /// <summary>The overlay is about those who leave the buildings of this type to wander.</summary>
        public bool IsAboutWalkersOf(int type) => Rounds.WalkerFrom(type) is { } walker
            && Kept.TryGetValue(Current, out var kept) && kept.Contains(type) && Seen.TryGetValue(Current, out var seen) && seen.Contains(walker);

        /// <summary>Nothing is hidden, except perhaps the cliffs.</summary>
        public bool IsWholeCity => Current is Overlay.Normal or Overlay.HiddenCliffs;

        /// <summary>Changes the overlay, and gives the cells that look different.</summary>
        public (int X, int Y)[] Choose(Overlay overlay)
        {
            Remember();
            Current = overlay;
            return Refresh();
        }

        /// <summary>The cells that look different since the last time.</summary>
        public (int X, int Y)[] Refresh()
        {
            FindWells();
            return Cells().Where(at => ImageAt(at.X, at.Y) is var image && image != _shown[Place(at)] && Keep(at, image)).ToArray();
        }

        private void Remember()
        {
            FindWells();
            foreach (var at in Cells()) Keep(at, ImageAt(at.X, at.Y));
        }

        private bool Keep((int X, int Y) at, GameImage? image)
        {
            _shown[Place(at)] = image;
            return true;
        }

        private int Place((int X, int Y) at) => at.Y * _map.Size + at.X;

        private IEnumerable<(int X, int Y)> Cells() =>
            from y in Enumerable.Range(0, _map.Size) from x in Enumerable.Range(0, _map.Size) where _map.IsInside(x, y) select (x, y);

        private void FindWells()
        {
            if (Current != Overlay.Water) return;
            _nearWells = _city.Buildings().Where(b => b is { InUse: true, Type: Well })
                .SelectMany(well => Square(well.X - WellReach, well.Y - WellReach, well.Size + 2 * WellReach)).ToHashSet();
        }

        private static IEnumerable<(int X, int Y)> Square(int x, int y, int size) => Enumerable.Range(0, size * size).Select(i => (x + i % size, y + i / size));

        /// <summary>What the cell draws, or null if another one draws it.</summary>
        public GameImage? ImageAt(int x, int y)
        {
            var usual = _map.IsDrawn(x, y) ? _map.ImageAt(x, y) : null;
            if (Current == Overlay.Normal || !_map.IsInside(x, y)) return usual;
            var terrain = _map.TerrainAt(x, y);
            if (Current == Overlay.HiddenCliffs && RoyalTombs.IsUnderCliff(_city, x, y, out var hall)) return hall;
            if (Current == Overlay.HiddenCliffs) return (terrain & Cliff) == Cliff ? new GameImage(Land, Ground) : usual;

            var building = BuildingOn(x, y);
            if (Current is Overlay.Water or Overlay.Desirability)
            {
                if (building == null && (terrain & Obstacles) != 0) return usual;
                if (building == null && (terrain & Terrain.Wall) != 0) return new GameImage(Land, Sand + _map.RandomAt(x, y) % 8);
                return Current == Overlay.Desirability ? LandValue(x, y, building, usual) : WaterUnder(x, y, building, usual);
            }
            if (building is not { } hidden) return (terrain & Walls) != 0 && Current != Overlay.Defenses ? new GameImage(Land, Flat) : usual;
            return IsKept(hidden) || Venues.Has(hidden.Type) && (terrain & (Terrain.Road | Terrain.Garden)) != 0 ? usual : FlatOf(hidden, x, y);
        }

        private Building? BuildingOn(int x, int y) =>
            (_map.TerrainAt(x, y) & Terrain.Building) != 0 && _city.BuildingAt(x, y) is > 0 and var id ? _city.Building(id) : null;

        private GameImage? LandValue(int x, int y, Building? building, GameImage? usual)
        {
            int value = scene.Pleasantness[x, y];
            if (building == null && value == 0) return usual;
            int level = value < -10 ? 0 : value >= 70 ? Levels - 1 : value / 10 + 2;
            return new GameImage(Land, (building is { IsHouse: true } ? PleasantHouse : Pleasant) + level);
        }

        private GameImage? WaterUnder(int x, int y, Building? building, GameImage? usual)
        {
            if (building is { } served && (IsKept(served) || served is { IsHouse: true, Water: > 0 })) return IsKept(served) ? usual : FlatOf(served, x, y);
            int kind = _nearWells.Contains((x, y)) ? 2 : (_map.TerrainAt(x, y) & Terrain.Groundwater) != 0 ? 1 : 0;
            return new GameImage(Land, (building is { IsHouse: true } ? HouseGround : Ground) + kind);
        }

        /// <summary>The ground of a hidden building, with a border at the two sides that are farther.</summary>
        private GameImage FlatOf(Building building, int x, int y)
        {
            var first = building.Type is StorageSpace or StorageYard || TempleComplex.Has(building.Type) ? FirstOf(building) : building;
            // The two cells that are farther in the view.
            var (left, right) = Turn switch { 1 => ((0, 1), (-1, 0)), 2 => ((1, 0), (0, 1)), 3 => ((0, -1), (1, 0)), _ => ((-1, 0), (0, -1)) };
            int part  = Turn == 0 ? PartOf(x == first.X, y == first.Y) : PartOf(IsEdge(left), IsEdge(right));
            return new GameImage(Land, (building.IsHouse ? FlatHouse : Flat) + part);

            bool IsEdge((int X, int Y) way) => !_map.Contains(x + way.X, y + way.Y) || BuildingOn(x + way.X, y + way.Y) is not { } beside || FirstOf(beside).Id != FirstOf(building).Id;
            static int PartOf(bool isLeft, bool isRight) => (isLeft, isRight) switch { (true, true) => 0, (true, false) => 1, (false, true) => 2, _ => 3 };
        }

        private Building FirstOf(Building part)
        {
            for (int i = 0; i < 16 && part.Previous > 0; i++) part = _city.Building(part.Previous);
            return part;
        }

        /// <summary>The building stays as it is.</summary>
        public bool IsKept(Building building) => IsWholeCity || building.Type == FestivalSquare && Current is not (Overlay.Water or Overlay.Desirability)
            || Current switch
            {
                Overlay.Desirability => false,
                Overlay.Problems     => ProblemsOf(FirstOf(building)) != Problem.None,
                Overlay.Closed       => FirstOf(building).IsClosed,
                Overlay.Fire         => building.DaysBurning > 0 || Kept[Overlay.Fire].Contains(building.Type),
                _                    => Kept[Current].Contains(building.Type),
            };


        /// <summary>The figure is seen.</summary>
        public bool Sees(Figure figure) => IsWholeCity || Current switch
        {
            Overlay.Desirability => false,
            Overlay.Problems     => figure.Type == Carts.Man && figure.Action == FigureAction.Waiting && figure.Resource != 0
                || figure.Type == Figure.Recruiter && figure.Building > 0 && (ProblemsOf(_city.Building(figure.Building)) & Problem.Looking) != 0,
            Overlay.Bazaars      => Seen[Current].Contains(figure.Type) || figure.Type == Carts.Man && figure.Resource is >= 1 and <= Building.FoodKinds,
            Overlay.Crime        => Seen[Current].Contains(figure.Type) || figure.Type == Services.Priest
                && BuildingCatalog.GodOf(_city.Building(figure.Building).Type) is { } god && TempleComplexes.AreGuards(_city, god),
            _                    => Seen[Current].Contains(figure.Type),
        };

        /// <summary>The columns and the icons, each at the left corner of its building.</summary>
        public IEnumerable<((int X, int Y) At, IReadOnlyList<Pile> Piles)> Marks()
        {
            if (IsWholeCity) yield break;
            foreach (var building in _city.Buildings().Where(b => b.InUse && b.Previous == 0 && b.Type is not (FestivalSquare or SunTemple.Type or Sphinx.Type or AbuSimbel.Type or BuildingCatalog.Mausoleum) && RoyalTomb.OfType(b.Type) == null && AlexandrianMonument.OfType(b.Type) == null && !IsOfMonument(b.Type)))
            {
                var marks = Current == Overlay.Problems ? IconsOf(building) : IsKept(building) || HeightOf(building) is not { } height ? [] : ColumnOf(building, height);
                if (marks.Count > 0) yield return (Turning.LeftOf(building.X, building.Y + building.Size - 1, building.Size, Turn), marks);
            }
        }

        private static IReadOnlyList<Pile> IconsOf(int problems, int size) =>
            Enumerable.Range(0, 14).Where(i => (problems >> i & 1) != 0)
                .Select((i, place) => new Pile(Icons + ((Problem)(1 << i) == Problem.Looking ? 9 : i), 29 * (size - 1) + 18, 15 * (size - 1) - 2 - 14 * place)).ToArray();

        private IReadOnlyList<Pile> IconsOf(Building building) => IconsOf((int)ProblemsOf(building), building.Size);

        /// <summary>A base, a top and, between them, one piece less than the height.</summary>
        private IReadOnlyList<Pile> ColumnOf(Building building, int height)
        {
            height = Math.Min(height, Tallest);
            var tint  = Current == Overlay.Water ? Tint.Water : Current is Overlay.Employment or Overlay.Fire or Overlay.Damage or Overlay.Disease or Overlay.Malaria ? Tint.ByHeight : Tint.Plain;
            int first = Column + (tint == Tint.ByHeight ? height switch { >= 9 => 9, >= 7 => 6, >= 5 => 3, _ => 0 } : (int)tint);
            var pieces = new List<Pile> { new(first + 2, 9, -8) };
            if (height > 0) pieces.Add(new Pile(first, 5, 15 - 10 * height, IsFromBottom: true));
            for (int i = 1; i < height; i++) pieces.Add(new Pile(first + 1, 17, 5 - 10 * i));
            if (Current == Overlay.Taxes)
                for (int coins = Math.Clamp(building.TaxesPaid, building.TaxesPaid > 0 ? 3 : 0, 200) / 3, y = 10; coins > 0; coins -= 4, y -= 12)
                    pieces.Add(new Pile(Coins + Math.Min(coins, 4) - 1, 15, y));
            return pieces;
        }

        /// <summary>Null if the building has no column.</summary>
        public int? HeightOf(Building building) => Current switch
        {
            Overlay.Fire   => building.FireRisk / 100,
            Overlay.Damage => building.DamageRisk / 100,
            Overlay.Efficiency => efficiency.Of(building) / 10,
            Overlay.Employment => MissingAt(building) is > 0 and var missing ? Math.Max(1, missing * 10 / scene.Models[building.Type].Employees) : null,
            Overlay.FoodStocks => StocksFood(building) ? (FoodIn(building).Sum(each => each.Amount) + FoodPerPiece - 1) / FoodPerPiece : null,
            _ when !building.IsHouse => null,
            Overlay.Mood          => building.Population > 0 ? building.Spirits / 10 : null,
            Overlay.Crime         => building.CrimeRisk / 100,
            Overlay.Disease       => building.DiseaseRisk / 100,
            Overlay.Malaria       => building.MalariaRisk / 100,
            Overlay.Entertainment => building.Entertainment / 10,
            Overlay.Education     => building.Education switch { 1 => 2, 2 => 5, 3 => 8, _ => null },
            Overlay.Religion      => building.Gods * 17 / 10,
            Overlay.Taxes         => building.TaxCoverage / 5,
            Overlay.Bazaars       => MealsOf(building) / 100,
            _ => AccessOf(building) is { } access ? access.Value / 10 : null,
        };

        private const int FoodPerPiece = Food.GranaryCapacity / Tallest;

        private static bool StocksFood(Building building) => building.Type is Granary or Bazaar or StorageYard;

        private IReadOnlyList<(int Resource, int Amount)> FoodIn(Building store)
        {
            var storage = new Storage(scene);
            return Enumerable.Range(1, Building.FoodKinds).Select(food => (food, store.Type == Bazaar ? store.BazaarStock(food) : storage.StockOf(store, food))).Where(each => each.Item2 > 0).ToArray();
        }

        /// <summary>The workers that it needs and does not have. Those that work on the floodplain and the closed ones need none.</summary>
        private int MissingAt(Building building) => building.IsHouse || building.IsClosed || building.Previous != 0 || IsFarm(building.Type) && scene.IsOnFloodplain(building) ? 0
            : Math.Max(0, scene.Models[building.Type].Employees - building.Workers);

        /// <summary>What the mouse tells over the overlays that the original does not have, or null.</summary>
        private OverlayTip? NewTipAt(Building building)
        {
            int employees = building.IsHouse ? 0 : scene.Models[building.Type].Employees;
            return Current switch
            {
                Overlay.Efficiency when efficiency.Of(building) is { } share => Say("Working at {0}% of what it could", share),
                Overlay.Employment when building.IsClosed => Say("Disabled"),
                Overlay.Employment when employees > 0 && !(IsFarm(building.Type) && scene.IsOnFloodplain(building)) => Say("{0} of {1} employees", building.Workers, employees),
                Overlay.Mood when building is { IsHouse: true, Population: > 0 } => Say("Mood: {0} of 100", building.Spirits),
                Overlay.FoodStocks when StocksFood(building) => FoodIn(building) is { Count: > 0 } stock ? Say(string.Empty) with { Stock = stock } : Say("No food"),
                Overlay.Closed when building.IsClosed => Say("Disabled"),
                _ => null,
            };

            static OverlayTip Say(string words, params object[] values) => new([]) { Words = words, Values = values };
        }

        /// <summary>The food of a house, in percent of its people. The poorest find their own.</summary>
        private int MealsOf(Building house) => scene.Models.House(house.Level).Foods == 0 || house.Population == 0 ? 0
            : Enumerable.Range(0, Building.FoodKinds).Sum(house.Stock) * 100 / house.Population;

        /// <summary>For how long a service lasts, and the lines for none, just passed, some, and about to end.</summary>
        private (int Value, int None, int Long, int Some, int Short)? AccessOf(Building house) => Current switch
        {
            Overlay.Jugglers     => (house.Jugglers, 75, 76, 77, 78),
            Overlay.Musicians    => (house.Musicians, 79, 80, 81, 82),
            Overlay.Dancers      => (house.Dancers, 83, 84, 85, 86),
            Overlay.SenetPlayers => (house.Players, 87, 88, 89, 90),
            Overlay.Zookeepers   => (house.Zookeeper, 168, 169, 170, 171),
            Overlay.Schools      => (house.School, 19, 20, 21, 22),
            Overlay.Libraries    => (house.Library, 23, 24, 25, 26),
            Overlay.Dentists     => (house.Dentist, 31, 32, 33, 34),
            Overlay.Physicians   => (house.Physician, 132, 135, 134, 133),
            Overlay.Apothecaries => (house.Apothecary, 35, 36, 37, 38),
            Overlay.Mortuaries   => (house.Mortuary, 39, 40, 41, 42),
            Overlay.Magistrates  => (house.Magistrate, 158, 159, 160, 161),
            Overlay.Water        => (house.Water, house.HasWell ? 3 : 2, 9, 10, 11),
            _                    => null,
        };

        public Problem ProblemsOf(Building building)
        {
            if (!building.InUse || building.Type is Well or SunTemple.Type or Sphinx.Type or AbuSimbel.Type or BuildingCatalog.Mausoleum || RoyalTomb.OfType(building.Type) != null || AlexandrianMonument.OfType(building.Type) != null || IsOfMonument(building.Type) || building.Previous != 0) return Problem.None;
            var found = Problem.None;
            Add(Problem.Collapse, building.DamageRisk > HighRisk);
            Add(Problem.Fire, building.FireRisk > HighRisk);
            if (building.IsHouse)
            {
                bool hasPeople = building.Population > 0;
                Add(Problem.Vacant, !hasPeople);
                Add(Problem.Malaria, hasPeople && building.MonthsToMalaria is 1 or 2);
                Add(Problem.Sick, building.Misfortune == Misfortune.Sickness);
                Add(Problem.Frogs, building.Misfortune == Misfortune.Frogs);
                Add(Problem.Disease, hasPeople && building.Misfortune == Misfortune.None && building.DiseaseRisk > HighRisk);
                Add(Problem.Crime, hasPeople && building.CrimeRisk > HighRisk);
                Add(Problem.Devolving, hasPeople && Evolution.IsLosing(building, scene.Models, _city.KindsOfLuxuries));
                return found;
            }
            if (building.IsClosed) return found; // as the player wants
            Add(Problem.NoMaterial, (MaterialOf(building.Type) != null || building.Type is Shipwright) && building.Goods <= 0);
            int needed = scene.Models[building.Type].Employees;
            if (needed <= 0) return found;
            if (building.ShareOfHouses <= 0 && !(IsFarm(building.Type) && scene.IsOnFloodplain(building))) Add(Problem.Looking, true);
            else if (building.Workers <= 0) Add(Problem.NoWorkers, true);
            else Add(Problem.FewWorkers, building.Workers < needed);
            return found;

            void Add(Problem problem, bool isTrue) => found |= isTrue ? problem : Problem.None;
        }

        /// <summary>What the mouse tells over a cell, or null.</summary>
        public OverlayTip? TipAt(int x, int y)
        {
            const int groundwater = 1, wellWater = 3, firstPleasant = 162, housePrefix = 141, workPrefix = 142, firstProblem = 143;
            if (IsWholeCity || !_map.IsInside(x, y)) return null;
            if (Current == Overlay.Desirability)
                return Line(firstPleasant + scene.Pleasantness[x, y] switch { < -10 => 0, < 0 => 1, <= 15 => 2, <= 40 => 3, <= 70 => 4, _ => 5 });

            var building = BuildingOn(x, y);
            if (Current == Overlay.Water && building is not { IsHouse: true })
                return _nearWells.Contains((x, y)) ? Line(wellWater) : (_map.TerrainAt(x, y) & Terrain.Groundwater) != 0 ? Line(groundwater) : null;
            if (building is not { } over) return null;
            if (Current >= Overlay.Efficiency) return NewTipAt(FirstOf(over));
            if (Current == Overlay.Fire) return Line(46 + RiskOf(over.FireRisk));
            if (Current == Overlay.Damage) return Line(52 + RiskOf(over.DamageRisk));
            if (Current == Overlay.Problems)
            {
                int problems = (int)ProblemsOf(FirstOf(over));
                return problems == 0 ? null : new OverlayTip([over.IsHouse ? housePrefix : workPrefix, ..Enumerable.Range(0, 14).Where(i => (problems >> i & 1) != 0).Select(i => firstProblem + i)]);
            }
            if (!over.IsHouse) return null;
            if (AccessOf(over) is { } access)
                return Line(access.Value switch { 0 => access.None, >= 80 => access.Long, > 16 when Current == Overlay.Water => access.Some, >= 20 => access.Some, _ => access.Short });
            return Current switch
            {
                Overlay.Religion      => Line(12 + Math.Min((int)over.Gods, 6)),
                Overlay.Crime         => Line(58 + over.CrimeRisk switch { <= 0 => 0, <= 100 => 1, <= 200 => 2, <= 300 => 3, < 500 => 4, _ => 5 }),
                Overlay.Disease       => Line(127 + SicknessOf(over.DiseaseRisk)),
                Overlay.Malaria       => Line(136 + SicknessOf(over.MalariaRisk)),
                Overlay.Entertainment => Line(over.Entertainment == 0 ? 64 : 65 + Math.Min(over.Entertainment / 10, 9)),
                Overlay.Education     => Line(100 + Math.Min((int)over.Education, 3)),
                Overlay.Taxes         => over.TaxesPaid > 0 ? new OverlayTip([45], over.TaxesPaid) : Line(over.TaxCoverage > 0 ? 44 : 43),
                Overlay.Bazaars when over.Population > 0 => Line(scene.Models.House(over.Level).Foods == 0 ? 104 : MealsOf(over) switch { > 1000 => 7, >= 500 => 6, > 0 => 5, _ => 4 }),
                _                     => null,
            };

            static OverlayTip? Line(int line) => new OverlayTip([line]);
            static int RiskOf(int risk) => risk switch { <= 0 => 0, <= 200 => 1, <= 400 => 2, <= 600 => 3, <= 800 => 4, _ => 5 };
            static int SicknessOf(int risk) => risk switch { < 10 => 0, < 450 => 1, < 600 => 2, < 850 => 3, _ => 4 };
        }
    }
}
