using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.Simulation;

namespace Pharaoh.Core.GameData
{
    /// <summary>What the mouse builds: houses, roads, nothing (clearing) or a building of some kind.</summary>
    public readonly record struct BuildTool
    {
        private enum Action { House, Road, Clear, Building }

        private readonly Action _action;

        private BuildTool(Action action, BuildingKind? kind = null, bool isTurned = false) => (_action, Kind, IsTurned) = (action, kind, isTurned);

        public static readonly BuildTool House = new(Action.House), Road = new(Action.Road), Clear = new(Action.Clear);
        public static BuildTool For(BuildingKind kind) => new(Action.Building, kind);

        /// <summary>Null for houses, roads and clearing.</summary>
        public BuildingKind? Kind { get; }

        /// <summary>A gatehouse or a temple complex goes along the other axis of the map. Other buildings are seen as in a mirror.</summary>
        public bool IsTurned { get; }
        public bool IsMirrored => IsTurned && BuildingCatalog.CanMirror(Kind?.Type ?? 0);
        /// <summary>The same the other way, if it makes a difference. A statue also goes through all its styles.</summary>
        public BuildTool Turned() =>
            Kind is { } statue && Statues.Has(statue.Type) ? new(_action, statue with { Image = Statues.After(statue.Type, statue.Image) })
            : Kind?.Type == BuildingCatalog.Gatehouse || TempleComplex.Has(Kind?.Type ?? 0) || BuildingCatalog.CanMirror(Kind?.Type ?? 0) ? new(_action, Kind, !IsTurned) : this;
    }

    /// <summary>What the player is asked about before clearing it.</summary>
    public enum Doubt { None, Monument, TempleComplex, Fort, Bridge }

    public enum BuildResult { Done, Blocked, OutOfCredit, PlotsTooFar, NoRoad, WrongSite, OnlyOne, NoPalace, TooManyForts, TooManyDocks, TooManyWarshipWharves, NoRiver, BusyBridge, NeedsOtherBank, NoOtherBank, NoWall, ObeliskUnderWay, NoGraniteForSmallObelisk, NoGraniteForLargeObelisk, SunTempleUnderWay, NoSandstoneForSunTemple, NoSandstoneForMausoleum, NoWayToWater, NotInCliff, NoWayIn, Indestructible, NoComplex, NotOnComplex, HasUpgrade }

    /// <summary>Where the money comes from.</summary>
    public interface ITreasury
    {
        int Funds { get; }
        /// <summary>Pays for a construction, or gives the money back if negative.</summary>
        void Pay(int cost);
    }

    /// <summary>
    /// Builds on the map. As in the original, dragging already changes the map: <see cref="Preview"/> undoes the
    /// previous preview and makes the new one, <see cref="Commit"/> charges and <see cref="Cancel"/> restores it all.
    /// </summary>
    public class Construction
    {
        /// <summary>Debt beyond which nothing more can be built.</summary>
        public const int CreditLimit = -5000;

        /// <summary>Maximum distance, in cells, between a plot and a road.</summary>
        public const int RoadReach = 2;

        private const Terrain Free = Terrain.Groundwater | Terrain.Meadow | Terrain.Watered;
        // Some of the water of the river has it, and nothing that can be seen.
        private const Terrain AtSea = (Terrain)0x4000000;
        // Added to the edge of the floodplain when something cannot go there. The files do not have it.
        private const Terrain Edge = (Terrain)0x80000000;
        // What stays in the ground whatever is built on it.
        private const Terrain Kept = Free | Terrain.Floodplain;

        internal static readonly GameImage Lot = new("Pharaoh_General", 792);
        private static readonly GameImage Grid = new("Pharaoh_Terrain", 581); // plots, while dragging

        // Road image by which neighbors are also roads: north 1, east 2, south 4 and west 8.
        private const int FirstRoad = 1005, LastRoad = 1022;
        private const int ToFloodplainRoad = 344, ToPavedRoad = -49; // the same roads, over mud and in pleasant places
        private static readonly int[] Roads =
            [1017, 1013, 1014, 1009, 1015, 1005, 1010, 1018, 1016, 1012, 1006, 1021, 1011, 1020, 1019, 1022];

        // North, east, south, west.
        private static readonly (int X, int Y)[] Sides = [(0, -1), (1, 0), (0, 1), (-1, 0)];

        // Rocks with metal.
        private const int FirstOre = 563, LastOre = 576;

        /// <summary>Every image that building can put on the map.</summary>
        public static IEnumerable<GameImage> Images =>
            Enumerable.Range(FirstRoad, LastRoad - FirstRoad + 1).SelectMany(index => new[] { index, index + ToFloodplainRoad, index + ToPavedRoad })
                .Select(index => new GameImage("Pharaoh_Terrain", index))
                .Concat(Ground.Images).Concat(PlainEdge.Images).Concat(HouseImages.All).Concat(Ruins.Images).Concat(Rifts.Images)
                .Concat(BuildingCatalog.All.Select(kind => kind.Image))
                .Concat(Floodplain.Images).Concat(Statues.Images).Concat(Shore.Images).Concat(Bridges.Images).Concat(StorageImages.All)
                .Concat(Venues.Images).Concat(Ditches.Images).Concat(Lifts.Images).Concat(Beautification.Images).Concat(Walls.Images).Concat(Gatehouse.Images).Concat(TempleComplex.Images).Append(Forts.GroundImage).Append(Lot).Append(Grid).Distinct();

        private readonly CityMap _map;
        private readonly CityMap _original;
        private BuildingModels _models;
        private readonly ITreasury _treasury;

        // What the cells changed by the preview were like.
        private Dictionary<(int X, int Y), CityCell> _before = new();
        private readonly HashSet<(int X, int Y)> _touched = new();
        private BuildTool _tool;
        private BuildResult _refusal; // why the building being placed cannot be there
        private bool _isBridgeBusy; // someone stands on a bridge to be cleared
        private (Dictionary<(int X, int Y), CityCell> Before, int Cost)? _undo;

        /// <summary>The costs, which depend on the difficulty.</summary>
        public BuildingModels Models { set => _models = value; }

        public Construction(CityMap map, BuildingModels models, ITreasury treasury)
        {
            _map      = map;
            _original = map.Copy();
            _models   = models;
            _treasury = treasury;
        }

        /// <summary>Tells whether someone stands in a cell, which stops buildings but not roads and plots.</summary>
        public Func<int, int, bool>? IsOccupied { get; set; }
        /// <summary>All the cells of the monument that is in a cell, or null.</summary>
        public Func<int, int, IReadOnlyCollection<(int X, int Y)>?>? MonumentAt { get; set; }
        /// <summary>Tells whether what is in a cell may never be cleared.</summary>
        public Func<int, int, bool>? IsIndestructible { get; set; }

        /// <summary>The god whose statues the gatehouses have, from 0.</summary>
        public int Patron { get; set; }

        /// <summary>Tells whether the city has a building of this type.</summary>
        public Func<int, bool>? HasBuilding { get; set; }

        /// <summary>Tells whether the army has all the forts it may have.</summary>
        public Func<bool>? HasAllForts { get; set; }

        /// <summary>Why the city cannot build this obelisk now, or null.</summary>
        public Func<Obelisk, BuildResult?>? WhyNoObelisk { get; set; }
        /// <summary>Why the city cannot build a sun temple now, or null.</summary>
        public Func<BuildResult?>? WhyNoSunTemple { get; set; }
        /// <summary>The city has the sandstone that a mausoleum takes to begin.</summary>
        public Func<bool>? HasSandstoneForMausoleum { get; set; }

        public Func<bool>? HasAllDocks { get; set; }
        /// <summary>There is no room for the warships of another wharf.</summary>
        public Func<bool>? HasAllWarshipWharves { get; set; }

        /// <summary>Where ships come into the map. Docks must be within their reach.</summary>
        public (int X, int Y)? RiverEntry { get; set; }

        /// <summary>How fertile the floodplain is there, up to 100.</summary>
        public Func<int, int, int>? FertilityAt { get; set; }

        /// <summary>The image of the floodplain where there is nothing on it.</summary>
        public Func<(int X, int Y), GameImage>? LandAt { get; set; }

        /// <summary>Price of what the preview shows.</summary>
        public int Cost { get; private set; }

        /// <summary>The first thing to ask about in the ground that is about to be cleared.</summary>
        public Doubt Doubt { get; private set; }

        /// <summary>The cells whose buildings, roads or trees the preview clears.</summary>
        public IReadOnlyCollection<(int X, int Y)> Doomed => _doomed;
        private readonly HashSet<(int X, int Y)> _doomed = new();

        /// <summary>All the cells that the preview changes, with those around that only look different.</summary>
        public IReadOnlyCollection<(int X, int Y)> Previewed => _before.Keys;

        /// <summary>All the cells of the building or bridge that is there. None if there is neither.</summary>
        public IReadOnlyCollection<(int X, int Y)> BuildingAt(int x, int y)
        {
            if (!_map.Contains(x, y)) return [];
            if (_map.BridgeAt(x, y) != 0) return Bridges.Whole(_map, (x, y)).ToArray();
            if ((_map.TerrainAt(x, y) & (Terrain.Building | Terrain.Gate)) == 0) return [];
            _monuments.Clear(); // they may have changed since the last preview
            return Whole((x, y)).ToArray();
        }

        public bool CanUndo => _undo != null;

        /// <summary>Cells whose image changed.</summary>
        public event Action<IReadOnlyCollection<(int X, int Y)>>? Changed;

        /// <summary>Cells where a building was confirmed or undone, and which one it is if it was confirmed.</summary>
        public event Action<IReadOnlyCollection<(int X, int Y)>, BuildingKind?>? Settled;

        /// <summary>
        /// Accepts what changed in the map from elsewhere: neither cancel nor undo may bring back what was there.
        /// </summary>
        public void Forget(IReadOnlyCollection<(int X, int Y)> cells)
        {
            foreach (var at in cells)
            {
                if (_before.ContainsKey(at)) _before[at] = _map.CellAt(at.X, at.Y);
                if (_undo?.Before.ContainsKey(at) == true) _undo = null;
            }
        }

        /// <summary>
        /// What the tool would put on the map: images, how many cells each one covers, and where its north corner is from
        /// the cell under the mouse. From north to south.
        /// </summary>
        public IEnumerable<(int X, int Y, GameImage Image, int Size)> GhostOf(BuildTool tool, int x, int y)
        {
            if (tool == BuildTool.House) return [(0, 0, Lot, 1)];
            if (tool == BuildTool.Road) return [(0, 0, new GameImage("Pharaoh_Terrain", FirstRoad), 1)];
            if (tool.Kind is not { } kind) return [];
            if (kind.Site == Site.Crossing) return (VenueAt(kind.Type, x, y) ?? Venues.Usual(kind.Type)).Select(piece => (piece.X, piece.Y, piece.Image, piece.Size)).OrderBy(piece => piece.X + piece.Y);
            if (kind.Type == BuildingCatalog.Gatehouse) return Gatehouse.PiecesOf(tool.IsTurned, Patron).Select(piece => (piece.X, piece.Y, piece.Image, piece.Size));
            if (kind.Site == Site.River)
                return BridgeFrom(tool, x, y) is { Length: > 0 } bridge ? bridge.Select(cell => (cell.X - x, cell.Y - y, Bridges.ImageOf(cell.Piece)!.Value, 1)).OrderBy(cell => cell.Item1 + cell.Item2) : [(0, 0, kind.Image, 1)];
            if (kind.Type == BuildingCatalog.StorageYard)
                return Rectangle((0, 0), (kind.Size - 1, kind.Size - 1), isInside: false).Select(at => (at.X, at.Y, at == (0, 0) ? kind.Image : StorageImages.Free, 1));
            if (TempleComplex.Has(kind.Type))
            {
                int god = kind.Type - BuildingCatalog.FirstComplex;
                return TempleComplex.YardOf(god, tool.IsTurned).Select(cell => (cell.X, cell.Y, cell.Image, 1))
                    .Concat(Enumerable.Range(0, TempleComplex.Halls).Select(hall => (hall, at: TempleComplex.HallAt(hall, tool.IsTurned)))
                        .Select(each => (each.at.X, each.at.Y, TempleComplex.HallOf(god, each.hall, tool.IsTurned, 0), TempleComplex.HallSize)))
                    .OrderBy(piece => piece.Item1 + piece.Item2 + piece.Item4 - 1);
            }
            if (TempleComplex.IsUpgrade(kind.Type))
                return UpgradeAt(kind.Type, x, y) is { } upgrade ? [(upgrade.X - x, upgrade.Y - y, upgrade.Image, TempleComplex.HallSize)] : [(0, 0, kind.Image, 1)];
            if (Forts.Has(kind.Type)) return [(Forts.ToGround.X, Forts.ToGround.Y, Forts.GroundImage, Forts.GroundSize), (0, 0, Forts.Image, Forts.Size)];
            if (Mausoleum.OfType(kind.Type) is { } mausoleum)
                return Mausoleum.Parts.Take(Mausoleum.Pieces).Select((part, piece) => (part.X, part.Y, mausoleum.PieceAt(piece, 0), part.Size));
            return [(0, 0, ImageOf(kind, (x, y)), kind.Size)];
        }

        /// <summary>The cells a building takes. The mouse holds it by the north corner, or a monument by its door.</summary>
        public static IEnumerable<(int X, int Y)> CellsOf(BuildTool tool, int x, int y)
        {
            if (tool.Kind is { } fort && Forts.Has(fort.Type))
            {
                foreach (var cell in Forts.Cells) yield return (x + cell.X, y + cell.Y);
                yield break;
            }
            if (tool.Kind is { } complex && TempleComplex.Has(complex.Type))
            {
                foreach (var cell in TempleComplex.CellsOf(tool.IsTurned)) yield return (x + cell.X, y + cell.Y);
                yield break;
            }
            if (tool.Kind?.Type == BuildingCatalog.Gatehouse)
            {
                foreach (var cell in Gatehouse.CellsOf(tool.IsTurned)) yield return (x + cell.X, y + cell.Y);
                yield break;
            }
            if (tool.Kind?.Type == Sphinx.Type)
            {
                for (int i = 0; i < Sphinx.Pieces * Sphinx.PieceSize * Sphinx.PieceSize; i++) yield return (x + i / Sphinx.PieceSize, y + i % Sphinx.PieceSize);
                yield break;
            }
            if (tool.Kind?.Type == SunTemple.Type)
            {
                foreach (var part in SunTemple.Parts)
                    for (int i = 0; i < part.Size * part.Size; i++) yield return (x + part.X + i % part.Size, y + part.Y + i / part.Size);
                yield break;
            }
            if (Mausoleum.OfType(tool.Kind?.Type ?? 0) != null)
            {
                foreach (var part in Mausoleum.Parts)
                    for (int i = 0; i < part.Size * part.Size; i++) yield return (x + part.X + i % part.Size, y + part.Y + i / part.Size);
                yield break;
            }
            if (AlexandrianMonument.OfType(tool.Kind?.Type ?? 0) is { } alexandrian)
            {
                foreach (var part in alexandrian.Parts)
                    for (int i = 0; i < part.Size * part.Size; i++) yield return (x + part.X + i % part.Size, y + part.Y + i / part.Size);
                if (alexandrian.OwnsDoor) yield return (x + alexandrian.Door.X, y + alexandrian.Door.Y);
                yield break;
            }
            if (tool.Kind?.Type == AbuSimbel.Type)
            {
                foreach (var part in AbuSimbel.Parts)
                    for (int i = 0; i < part.Size * part.Size; i++) yield return (x + part.X + i % part.Size, y + part.Y + i / part.Size);
                yield break;
            }
            if (RoyalTomb.OfType(tool.Kind?.Type ?? 0) is { } tomb)
            {
                foreach (var part in tomb.Parts)
                    for (int i = 0; i < part.Size * part.Size; i++) yield return (x + part.X + i % part.Size, y + part.Y + i / part.Size);
                yield break;
            }
            var (columns, rows) = tool.Kind is { } kind ? (kind.Size, kind.Rows) : (1, 1);
            if (tool.Kind is { } monument && MonumentPlan.OfType(monument.Type) is { } plan) (x, y) = (x - plan.Handle.X, y - plan.Handle.Y);
            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++) yield return (x + column, y + row);
        }

        /// <summary>The cells of <see cref="CellsOf"/>, and those of the causeway of a pyramid if it has one and there is room for it.</summary>
        public IEnumerable<(int X, int Y)> SiteOf(BuildTool tool, int x, int y) => CausewayOf(tool.Kind) is not { } offset ? CellsOf(tool, x, y)
            : CellsOf(tool, x, y).Concat((Causeway.Find(_map, (x + offset.X, y + offset.Y)) ?? []).SelectMany(piece => Causeway.CellsOf(piece.At)));

        // From where the mouse holds the pyramid.
        private static (int X, int Y)? CausewayOf(BuildingKind? kind) =>
            kind != null && MonumentPlan.OfType(kind.Type) is Pyramid { Causeway: { } start } plan ? (start.X - plan.Handle.X, start.Y - plan.Handle.Y) : null;

        /// <summary>A new building fits in the cell. A plot still in preview counts as free.</summary>
        public bool IsFree(int x, int y) => _map.Contains(x, y)
            && (Accepts(_tool, InTheWay(_tool, x, y)) || (_tool == BuildTool.House || _tool.Kind != null) && _before.ContainsKey((x, y)));

        /// <summary>As <see cref="IsFree"/>, also counting people and animals in the way of a building.</summary>
        public bool IsFree(BuildTool tool, int x, int y) => _map.Contains(x, y)
            && (Accepts(tool, InTheWay(tool, x, y)) || tool == _tool && (tool == BuildTool.House || tool.Kind != null) && _before.ContainsKey((x, y)))
            && (tool.Kind == null || IsOccupied?.Invoke(x, y) != true);

        /// <summary>Which of the cells of <see cref="CellsOf"/> are fine for the building.</summary>
        public bool[] FreeCells(BuildTool tool, int x, int y)
        {
            if (CausewayOf(tool.Kind) is { } offset)
            {
                var way = Causeway.Find(_map, (x + offset.X, y + offset.Y));
                return SiteOf(tool, x, y).Select(at => way != null && (tool == _tool && _before.ContainsKey(at) || way.Any(piece => Causeway.CellsOf(piece.At).Contains(at)) || IsFree(tool, at.X, at.Y))).ToArray();
            }
            var cells = CellsOf(tool, x, y).ToArray();
            if (tool.Kind?.Site == Site.River) return [BridgeFrom(tool, x, y).Length > 0];
            if (TempleComplex.IsUpgrade(tool.Kind?.Type ?? 0))
            {
                bool isRight = tool == _tool && _before.Count > 0 || UpgradeAt(tool.Kind!.Type, x, y) != null;
                return cells.Select(_ => isRight).ToArray();
            }
            if (tool.Kind?.Type == AbuSimbel.Type)
                return cells.Select((at, i) => tool == _tool && _before.ContainsKey(at) || _map.Contains(at.X, at.Y) && IsOccupied?.Invoke(at.X, at.Y) != true
                    && (IsOnTerrace(i) ? HasNothing(_map.TerrainAt(at.X, at.Y)) : Cliffs.Has(_map, at.X, at.Y))).ToArray();
            if (AlexandrianMonument.OfType(tool.Kind?.Type ?? 0) is { IsOnRock: true } lighthouse)
                return cells.Select((at, i) => tool == _tool && _before.ContainsKey(at) || _map.Contains(at.X, at.Y) && IsOccupied?.Invoke(at.X, at.Y) != true
                    && (IsDoorOf(lighthouse, i) ? HasNothing(_map.TerrainAt(at.X, at.Y)) : (_map.TerrainAt(at.X, at.Y) & ~Free) == Terrain.Rock)).ToArray();
            if (RoyalTomb.OfType(tool.Kind?.Type ?? 0) is { } tomb) return CellsFor(tomb, tool, x, y, cells);
            bool isPreview = tool == _tool;
            if (tool.Kind?.Site == Site.ThickWall) return cells.Select(at => isPreview && _before.ContainsKey(at) || Walls.Has(_map, at.X, at.Y) && IsOccupied?.Invoke(at.X, at.Y) != true).ToArray();
            if (tool.Kind?.Type == BuildingCatalog.Gatehouse)
                return cells.Select(at => isPreview && _before.ContainsKey(at) || _map.Contains(at.X, at.Y) && IsOccupied?.Invoke(at.X, at.Y) != true
                    && (_map.Contains(at.X, at.Y) && HasNothing(InTheWay(tool, at.X, at.Y)) || Gatehouse.IsPassage((at.X - x, at.Y - y), tool.IsTurned) && IsBareRoad(at))).ToArray();
            if (tool.Kind?.Site == Site.PavedRoad) return cells.Select(at => IsPavedRoad(at) || tool == _tool && _before.ContainsKey(at)).ToArray();
            if (tool.Kind?.Site == Site.Road) return cells.Select(at => IsRoadOrPreview(at)
                && (_map.TerrainAt(at.X, at.Y) & Terrain.Floodplain) == 0 // the flood would take it
                && IsOccupied?.Invoke(at.X, at.Y) != true).ToArray();
            if (tool.Kind is { Type: BuildingCatalog.Ferry } ferry)
            {
                bool isPlaced = tool == _tool && _landing != null;
                bool isFine   = isPlaced || HasOtherBank(ferry, LoneFerryAt?.Invoke(x, y) ?? (x, y)) && cells.All(at => IsOccupied?.Invoke(at.X, at.Y) != true);
                return cells.Select(_ => isFine).ToArray();
            }
            if (tool.Kind?.Site == Site.Bank)
            {
                bool isShown = tool == _tool && _before.Count > 0;
                return cells.Select(at => isShown || Lifts.SideAt(_map, x, y) != null && (InTheWay(tool, at.X, at.Y) & ~(Free | Terrain.Water | AtSea)) == 0 && IsOccupied?.Invoke(at.X, at.Y) != true).ToArray();
            }
            if (tool.Kind?.Site == Site.Shore)
            {
                bool isShown = tool == _tool && _before.Count > 0;
                return cells.Select(at => isShown || Shore.SideAt(_map, x, y, tool.Kind.Size) != null && (InTheWay(tool, at.X, at.Y) & ~(Free | Terrain.Water | AtSea)) == 0
                    && IsOccupied?.Invoke(at.X, at.Y) != true).ToArray();
            }
            if (tool.Kind?.Site != Site.Crossing)
                return cells.Select(at => (tool == _tool || _map.Contains(at.X, at.Y) && Accepts(tool, InTheWay(tool, at.X, at.Y))) && IsFree(tool, at.X, at.Y)).ToArray();
            bool crosses = VenueAt(tool.Kind.Type, x, y) != null && (tool.Kind.Type != BuildingCatalog.FestivalSquare || IsWideCrossing(x, y, tool.Kind.Size));
            return cells.Select(at => crosses && (HasRoad(at) ? IsRoadOrPreview(at) && (_map.TerrainAt(at.X, at.Y) & Terrain.Floodplain) == 0 && !PlainEdge.Has(_map, at) : IsFree(tool, at.X, at.Y))).ToArray();
        }

        /// <summary>A click there would build it: its cells are free, the place is right, and nothing else prevents it.</summary>
        public bool MayBuild(BuildTool tool, int x, int y)
        {
            if (tool == _tool && _before.Count > 0) return true;
            if (tool != BuildTool.Clear && _treasury.Funds <= CreditLimit) return false;
            if (!FreeCells(tool, x, y).All(free => free)) return false;
            if (tool.Kind is not { } kind) return true;
            return WhyNot(kind) == null && Suits(kind.Site, CellsOf(tool, x, y).ToArray())
                && (kind.Type != SunTemple.Type || WhyNoSunTemple?.Invoke() == null)
                && (Mausoleum.OfType(kind.Type) == null || HasSandstoneForMausoleum?.Invoke() != false)
                && (kind.Site != Site.Shore || kind.Type is BuildingCatalog.FishingWharf or BuildingCatalog.Ferry || CanReach(Shore.BerthOf(_map, x, y, kind.Size)));
        }

        /// <summary>What prevents the building anywhere in the city, or null.</summary>
        private BuildResult? WhyNot(BuildingKind kind) =>
            Forts.Has(kind.Type) && HasAllForts?.Invoke() == true ? BuildResult.TooManyForts
            : Obelisk.OfType(kind.Type) is { } obelisk && WhyNoObelisk?.Invoke(obelisk) is { } reason ? reason
            : kind.Type == BuildingCatalog.Dock && HasAllDocks?.Invoke() == true ? BuildResult.TooManyDocks
            : kind.Type == BuildingCatalog.WarshipWharf && HasAllWarshipWharves?.Invoke() == true ? BuildResult.TooManyWarshipWharves
            : (kind.Type is BuildingCatalog.FestivalSquare or BuildingCatalog.Academy or BuildingCatalog.Recruiter or Sphinx.Type || BuildingCatalog.IsMansion(kind.Type)
                || BuildingCatalog.IsPalace(kind.Type) || TempleComplex.Has(kind.Type)) && HasBuilding?.Invoke(kind.Type) == true ? BuildResult.OnlyOne
            : kind.Type == BuildingCatalog.TaxCollector && HasBuilding?.Invoke(BuildingCatalog.FirstPalace) == false ? BuildResult.NoPalace
            : null;

        // The cells come part by part.
        private static bool IsOnTerrace(int cell)
        {
            int first = AbuSimbel.Parts.Take(AbuSimbel.Terrace).Sum(part => part.Size * part.Size);
            return cell >= first && cell < first + AbuSimbel.Parts[AbuSimbel.Terrace].Size * AbuSimbel.Parts[AbuSimbel.Terrace].Size;
        }

        /// <summary>A tomb goes in a cliff, and its entrance beside it, where people can come to it.</summary>
        private bool[] CellsFor(RoyalTomb tomb, BuildTool tool, int x, int y, (int X, int Y)[] cells)
        {
            var entrance = tomb.Parts.First(part => part.Kind == TombPart.Entrance);
            var door     = (X: x + entrance.X, Y: y + entrance.Y);
            bool isOpen  = new[] { (door.X, door.Y - 1), (door.X + 1, door.Y), (door.X, door.Y + 1), (door.X - 1, door.Y) }.Any(at => _map.Contains(at.Item1, at.Item2)
                && !cells.Contains(at) && (_map.TerrainAt(at.Item1, at.Item2) & ~(Kept | Terrain.Road)) == 0);
            return cells.Select(at => tool == _tool && _before.ContainsKey(at) || _map.Contains(at.X, at.Y) && IsOccupied?.Invoke(at.X, at.Y) != true
                && (at == door ? isOpen && HasNothing(_map.TerrainAt(at.X, at.Y)) : Cliffs.Has(_map, at.X, at.Y))).ToArray();
        }

        /// <summary>Where the upgrade would go in the complex under the mouse, and its look. Null if there is no place for it.</summary>
        private (int X, int Y, GameImage Image)? UpgradeAt(int type, int x, int y)
        {
            if (TempleComplex.Find(_map, x, y) is not { } complex) return null;
            int upgrades = TempleComplex.UpgradesOf(_map, complex), flag = TempleComplex.FlagOf(type), hall = TempleComplex.HallFor(type);
            if ((upgrades & flag) != 0) return null;
            var at = TempleComplex.HallAt(hall, complex.IsStanding);
            return (complex.X + at.X, complex.Y + at.Y, TempleComplex.HallOf(complex.God, hall, complex.IsStanding, flag));
        }

        /// <summary>The parts of a venue over the roads that are there, or null if they do not cross as they should.</summary>
        private VenuePiece[]? VenueAt(int type, int x, int y) => Venues.Plan(type, (column, row) => HasRoad((x + column, y + row)), (column, row) => _map.RandomAt(x + column, y + row));

        /// <summary>The roads through the middle of a square go on past at least three of its sides.</summary>
        private bool IsWideCrossing(int x, int y, int size)
        {
            int middle = size / 2;
            return new[] { (x + middle, y - 1), (x + middle, y + size), (x - 1, y + middle), (x + size, y + middle) }.Count(HasRoad) >= 3;
        }

        private bool HasRoad((int X, int Y) at) => _map.Contains(at.X, at.Y) && (_map.TerrainAt(at.X, at.Y) & Terrain.Road) != 0;

        private bool IsRoadOrPreview((int X, int Y) at) => (_tool.Kind?.Site == Site.Crossing ? IsBareRoad(at) : IsPlainRoad(at)) || _tool.Kind?.Site is Site.Crossing or Site.Road && _before.ContainsKey(at);

        /// <param name="allowed">After asking: the only thing worth asking about that may be cleared. Null shows everything.</param>
        public void Preview(BuildTool tool, (int X, int Y) from, (int X, int Y) to, Doubt? allowed = null)
        {
            Revert();
            _tool = tool;
            if (tool == BuildTool.Road)
                foreach (var at in Route(from, to, Terrain.Ditch).Where(at => Accepts(tool, InTheWay(tool, at.X, at.Y))))
                {
                    if (Ditches.Has(_map, at)) Place(at, Terrain.Road | Terrain.Ditch, Ditches.Crossing(Ditches.IsFull(_map.ImageAt(at.X, at.Y)), isPaved: false));
                    else Place(at, Terrain.Road, new GameImage("Pharaoh_Terrain", FirstRoad));
                    Cost += _models.RoadCost;
                }
            else if (tool == BuildTool.House)
                foreach (var at in Rectangle(from, to).Where(at => HasNothing(InTheWay(tool, at.X, at.Y))))
                {
                    Place(at, Terrain.Building, Grid);
                    Cost += _models.HouseCost;
                }
            else if (tool == BuildTool.Clear)
            {
                var cells = Rectangle(from, to).Where(at => _map.Contains(at.X, at.Y)).ToArray();
                Doubt = cells.Select(DoubtAbout).Where(doubt => doubt != Doubt.None).DefaultIfEmpty().Min();
                bool isFixed = cells.Any(at => IsIndestructible?.Invoke(at.X, at.Y) == true);
                if (allowed is { } only) cells = cells.Where(at => DoubtAbout(at) is var doubt && (doubt == Doubt.None || doubt == only)).ToArray();
                // Each building is paid for once, whatever its size.
                var seen = new HashSet<(int X, int Y)>();
                foreach (var whole in cells.Where(at => CanClear(at) && IsIndestructible?.Invoke(at.X, at.Y) != true).Select(at => seen.Contains(at) ? [] : Take(at)).ToArray())
                {
                    foreach (var at in whole) ClearCell(at);
                    _doomed.UnionWith(whole);
                    if (whole.Length > 0) Cost += _models.ClearCost;
                }
                foreach (var at in cells.Where(at => _map.BridgeAt(at.X, at.Y) != 0)) ClearBridge(at);
                if (_before.Count == 0 && isFixed) _refusal = BuildResult.Indestructible;

                (int X, int Y)[] Take((int X, int Y) at)
                {
                    var whole = Whole(at).ToArray();
                    seen.UnionWith(whole);
                    return whole;
                }
            }
            else if (tool.Kind is { } ground && BuildingCatalog.IsGround(ground.Type)) PlaceGround(ground, from, to);
            else if (tool.Kind is { } kind) PlaceBuilding(kind, to);
            if (tool != BuildTool.Clear) Cost += _models.ClearCost * _before.Values.Count(cell => (cell.Terrain & Terrain.Tree) != 0);
            JoinRoads();
            JoinDitches();
            JoinBeauties();
            JoinWalls();
            Announce();
        }

        /// <summary>Pays for and keeps what the preview shows. If it cannot, restores the map.</summary>
        public BuildResult Commit()
        {
            if (_tool.Kind is { Type: BuildingCatalog.Ferry } ferry) return CommitFerry(ferry);
            if (_before.Count == 0) return _isBridgeBusy ? BuildResult.BusyBridge : _refusal;
            if (_treasury.Funds <= CreditLimit)
            {
                Cancel();
                return BuildResult.OutOfCredit;
            }

            var lots = _tool == BuildTool.House ? _before.Keys.Where(at => _map.ImageAt(at.X, at.Y) == Grid).ToArray() : [];
            foreach (var at in lots) SetImage(at, Lot);

            _treasury.Pay(Cost);
            // The original does not allow undoing a clearing.
            _undo   = _tool == BuildTool.Clear ? null : (_before, Cost);
            bool isolated = _tool.Kind is { NeedsRoad: true } && !_before.Keys.Where(at => (_map.TerrainAt(at.X, at.Y) & Terrain.Building) != 0).Any(at => HasRoadBeside(at) || _tool.Kind.IsShrine && Simulation.Gods.IsReached(_map, at));
            bool isLone   = _tool.Kind?.Site == Site.ThickWall && !_before.Keys.Where(at => (_map.TerrainAt(at.X, at.Y) & Terrain.Building) != 0).Any(at => Walls.IsBeside(_map, at.X, at.Y, 1));
            var built = _before.Keys.ToArray();
            RedrawGround(built);
            _before = new();
            _doomed.Clear();
            Cost    = 0;
            Announce();
            Settled?.Invoke(built, _tool.Kind);
            if (isLone) return BuildResult.NoWall;
            if (isolated) return BuildResult.NoRoad;
            if (_isBridgeBusy) return BuildResult.BusyBridge;
            return lots.All(HasRoadNear) ? BuildResult.Done : BuildResult.PlotsTooFar;
        }

        public void Cancel()
        {
            Revert();
            Announce();
        }

        public void Undo()
        {
            if (IsFerryWaiting)
            {
                Abandon();
                return;
            }
            if (_undo is not { } last) return;

            Cancel();
            foreach (var (at, cell) in last.Before) Write(at, cell);
            _treasury.Pay(-last.Cost);
            _undo  = null;
            Announce();
            Settled?.Invoke(last.Before.Keys, null);
        }

        private void Revert()
        {
            foreach (var (at, cell) in _before) Write(at, cell);
            _before.Clear();
            _doomed.Clear();
            Cost = 0;
            _refusal = BuildResult.Blocked;
            _isBridgeBusy = false;
            Doubt = Doubt.None;
            _monuments.Clear();
            _landing = null;
        }

        private void Announce()
        {
            if (_touched.Count == 0) return;
            var cells = _touched.ToArray();
            _touched.Clear();
            Changed?.Invoke(cells);
        }

        private static bool HasNothing(Terrain terrain) => (terrain & ~Free) == 0;

        /// <summary>
        /// A choice of the player, which the original does not have: the trees where something is built are cleared with it, for the
        /// price of clearing them. The ground of a monument is still to be cleared before.
        /// </summary>
        public bool ClearsTrees { get; set; }

        /// <summary>What is in a cell, without what goes away by itself when that is built there.</summary>
        private Terrain InTheWay(BuildTool tool, int x, int y) =>
            _map.TerrainAt(x, y) & ~(ClearsTrees && tool != BuildTool.Clear && tool.Kind is not { IsMonument: true } ? Terrain.Tree : 0)
            | (IsRefusedByEdge(tool, (x, y)) ? Edge : 0);

        /// <summary>Those of the shore have their own rules, and roads that are there stay.</summary>
        private bool IsRefusedByEdge(BuildTool tool, (int X, int Y) at) => tool != BuildTool.Clear && tool.Kind?.Site is not (Site.Shore or Site.Bank or Site.River)
            && PlainEdge.Has(_map, at) && !(tool == BuildTool.Road && (HasRoad(at) || PlainEdge.RoadAt(_map, at) != null));

        /// <summary>Only farms go on the floodplain. Roads may cross it, and nothing more.</summary>
        private static bool Accepts(BuildTool tool, Terrain terrain) => tool.Kind?.Site == Site.Farmland
            ? (terrain & ~(Free | Terrain.Floodplain)) == 0
            : (terrain & ~(tool == BuildTool.Road ? Kept | Terrain.Ditch : tool.Kind?.Type == BuildingCatalog.Ditch ? Kept | Terrain.Road : Free)) == 0;

        /// <summary>A bridge goes whole and for the price of one cell, unless there is someone on it.</summary>
        private void ClearBridge((int X, int Y) at)
        {
            var bridge = Bridges.Whole(_map, at);
            bool isBusy = bridge.Any(cell => IsOccupied?.Invoke(cell.X, cell.Y) == true);
            _isBridgeBusy |= isBusy;
            if (isBusy) return;
            _doomed.UnionWith(bridge);
            foreach (var cell in bridge)
            {
                var water = _map.CellAt(cell.X, cell.Y);
                Write(cell, water with { Terrain = water.Terrain & ~Terrain.Road, Bridge = 0 }, remember: true);
            }
            Cost += _models.ClearCost;
        }

        private readonly Dictionary<(int X, int Y), IReadOnlyCollection<(int X, int Y)>?> _monuments = new(); // seen by this preview

        private IReadOnlyCollection<(int X, int Y)>? MonumentOf((int X, int Y) at)
        {
            if (_monuments.TryGetValue(at, out var known) || MonumentAt == null) return known;
            var cells = MonumentAt(at.X, at.Y);
            foreach (var each in cells ?? [at]) _monuments[each] = cells;
            return cells;
        }

        private Doubt DoubtAbout((int X, int Y) at) =>
            IsIndestructible?.Invoke(at.X, at.Y) == true ? Doubt.None
            : MonumentOf(at) != null ? Doubt.Monument
            : TempleComplex.Find(_map, at.X, at.Y) != null ? Doubt.TempleComplex
            : Forts.Find(_map, at.X, at.Y) != null ? Doubt.Fort
            : _map.BridgeAt(at.X, at.Y) != 0 ? Doubt.Bridge
            : Doubt.None;

        private bool CanClear((int X, int Y) at)
        {
            if (MonumentOf(at) != null) return true;
            var rest = _map.TerrainAt(at.X, at.Y) & ~(Kept | Terrain.Ditch);
            if ((rest & (Terrain.Wall | Terrain.Gate)) != 0) return true;
            if (rest == 0) return Ditches.Has(_map, at);
            return rest switch
            {
                Terrain.Tree or Terrain.Rubble or Terrain.Garden => true,
                Terrain.Road     => IsPlainRoad(at) || Beautification.IsPlaza(_map.ImageAt(at.X, at.Y)),
                Terrain.Building | Terrain.Water => Shore.Find(_map.ImageAt(at.X, at.Y)) != null || Lifts.Find(_map.ImageAt(at.X, at.Y)) != null,
                Terrain.Building | Terrain.Road or Terrain.Building | Terrain.Garden => Venues.Find(_map, at.X, at.Y) != null || _map.IsRoadblock(at.X, at.Y),
                Terrain.Building => _map.ImageAt(at.X, at.Y) is { } image && (image == Lot || HouseImages.Contains(image) || BuildingCatalog.DrawnWith(image) != null
                    || TowerOf(at) != null || Forts.Find(_map, at.X, at.Y) != null || TempleComplex.Find(_map, at.X, at.Y) != null || Venues.Find(_map, at.X, at.Y) != null),
                _                => false,
            };
        }

        private bool IsPlainRoad((int X, int Y) at) => IsPlainRoad(_map, at);
        private bool IsBareRoad((int X, int Y) at) => IsPlainRoad(at) && !Ditches.Has(_map, at);
        private bool IsPavedRoad((int X, int Y) at) => IsBareRoad(at) && IsPaved(_map.ImageAt(at.X, at.Y));

        /// <summary>A road, paved or not, and nothing over it. Plazas and bridges have other images.</summary>
        internal static bool IsPlainRoad(CityMap map, (int X, int Y) at) => map.Contains(at.X, at.Y)
            && (map.TerrainAt(at.X, at.Y) & Terrain.Road) != 0
            && (IsPaved(map.ImageAt(at.X, at.Y)) || Ditches.IsCrossing(map.ImageAt(at.X, at.Y))
            || PlainEdge.IsRoad(map.ImageAt(at.X, at.Y)) || map.ImageAt(at.X, at.Y) is { Archive: "Pharaoh_Terrain",
                Index: >= FirstRoad and <= LastRoad or >= FirstRoad + ToFloodplainRoad and <= LastRoad + ToFloodplainRoad });

        private static bool IsPaved(GameImage? image) =>
            Ditches.IsPaved(image) || image is { Archive: "Pharaoh_Terrain", Index: >= FirstRoad + ToPavedRoad and <= LastRoad + ToPavedRoad };

        private bool HasRoadBeside((int X, int Y) at) => Sides.Any(side =>
            _map.Contains(at.X + side.X, at.Y + side.Y) && (_map.TerrainAt(at.X + side.X, at.Y + side.Y) & (Terrain.Road | Terrain.Water)) == Terrain.Road);

        /// <summary>Gardens fill the free cells of a rectangle, and plazas its paved roads.</summary>
        private void PlaceGround(BuildingKind kind, (int X, int Y) from, (int X, int Y) to)
        {
            bool isPlaza = kind.Type == BuildingCatalog.Plaza;
            bool isWall  = kind.Type == BuildingCatalog.Wall;
            if (kind.Type == BuildingCatalog.Ditch)
            {
                PlaceDitches(kind, from, to);
                return;
            }
            if (isWall) to = Walls.EndOf(from, to);
            foreach (var at in Rectangle(from, to).Where(at => isPlaza ? IsPavedRoad(at) : IsFree(_tool, at.X, at.Y)).ToArray())
            {
                if (isPlaza) SetImage(at, kind.Image);
                else Place(at, isWall ? Walls.Ground : Terrain.Garden, kind.Image);
                Cost += _models[kind.Type].Cost;
            }
            if (isPlaza && Cost == 0) _refusal = BuildResult.WrongSite;
        }

        /// <summary>Ditches go like roads, and across them.</summary>
        private void PlaceDitches(BuildingKind kind, (int X, int Y) from, (int X, int Y) to)
        {
            foreach (var at in Route(from, to, Terrain.Road).Where(at => !Ditches.Has(_map, at) && (HasRoad(at) ? IsPlainRoad(at) && !PlainEdge.Has(_map, at) : Accepts(_tool, InTheWay(_tool, at.X, at.Y)))).ToArray())
            {
                if (IsPlainRoad(at)) Place(at, Terrain.Road | Terrain.Ditch, Ditches.Crossing(isFull: false, IsPaved(_map.ImageAt(at.X, at.Y))));
                else Place(at, Terrain.Ditch, kind.Image);
                Cost += _models[kind.Type].Cost;
            }
        }

        private void PlaceLift(BuildingKind kind, (int X, int Y) north, (int X, int Y)[] cells)
        {
            if (Lifts.SideAt(_map, north.X, north.Y) is not { } side) _refusal = BuildResult.WrongSite;
            else if (FreeCells(_tool, north.X, north.Y).All(free => free)) PutOnShore(kind, north, cells, Lifts.ImageOf(side, Lifts.IsByPlain(_map, north.X, north.Y)));
        }

        private void PlaceBuilding(BuildingKind kind, (int X, int Y) north)
        {
            var cells = CellsOf(_tool, north.X, north.Y).ToArray();
            _refusal = WhyNot(kind) ?? BuildResult.Blocked;
            if (_refusal != BuildResult.Blocked) return;
            if (TempleComplex.IsUpgrade(kind.Type))
            {
                PlaceUpgrade(kind, north);
                return;
            }
            if (kind.Site == Site.River)
            {
                PlaceBridge(kind, north);
                return;
            }
            if (kind.Site == Site.Shore)
            {
                PlaceOnShore(kind, north, cells);
                return;
            }
            if (kind.Site == Site.Bank)
            {
                PlaceLift(kind, north, cells);
                return;
            }
            if (kind.Site == Site.Crossing)
            {
                if (!FreeCells(_tool, north.X, north.Y).All(free => free))
                {
                    _refusal = BuildResult.WrongSite;
                    return;
                }
                foreach (var piece in VenueAt(kind.Type, north.X, north.Y)!) PutSquare((north.X + piece.X, north.Y + piece.Y), piece.Size, piece.Image, piece.Terrain);
                Cost = _models[kind.Type].Cost;
                return;
            }
            if (kind.Site == Site.Road)
            {
                // Someone in the way is not the fault of the place.
                if (!IsPlainRoad(north)) _refusal = BuildResult.WrongSite;
                if (!FreeCells(_tool, north.X, north.Y)[0]) return;
                Place(north, Terrain.Building | Terrain.Road | _map.TerrainAt(north.X, north.Y) & Terrain.Ditch, kind.Image);
                Cost = _models[kind.Type].Cost;
                return;
            }
            if (kind.Site == Site.ThickWall)
            {
                if (!cells.All(at => Walls.Has(_map, at.X, at.Y))) _refusal = BuildResult.WrongSite;
                if (!FreeCells(_tool, north.X, north.Y).All(free => free)) return;
                PutSquare(north, kind.Size, kind.Image, Terrain.Building | Terrain.Gate);
                Cost = _models[kind.Type].Cost;
                return;
            }
            if (kind.Type == BuildingCatalog.Gatehouse)
            {
                if (!FreeCells(_tool, north.X, north.Y).All(free => free)) return;
                foreach (var piece in Gatehouse.PiecesOf(_tool.IsTurned, Patron))
                    PutSquare((north.X + piece.X, north.Y + piece.Y), piece.Size, piece.Image, Terrain.Building | Terrain.Gate | (piece.IsPassage ? Terrain.Road : 0));
                Cost = _models[kind.Type].Cost;
                return;
            }
            if (AlexandrianMonument.OfType(kind.Type) is { } alexandrian)
            {
                PlaceAlexandrian(alexandrian, north, cells);
                return;
            }
            if (kind.Type == AbuSimbel.Type)
            {
                if (!FreeCells(_tool, north.X, north.Y).All(free => free))
                {
                    _refusal = cells.Where((at, i) => !IsOnTerrace(i)).All(at => Cliffs.Has(_map, at.X, at.Y)) ? BuildResult.NoWayIn : BuildResult.NotInCliff;
                    return;
                }
                for (int i = 0; i < AbuSimbel.Parts.Count; i++)
                    PutSquare((north.X + AbuSimbel.Parts[i].X, north.Y + AbuSimbel.Parts[i].Y), AbuSimbel.Parts[i].Size, AbuSimbel.ImageOf(i, 0), Terrain.Building);
                return;
            }
            if (RoyalTomb.OfType(kind.Type) is { } tomb)
            {
                PlaceTomb(tomb, north, cells);
                return;
            }
            if (!cells.All(at => IsFree(_tool, at.X, at.Y))) return;
            if (!Suits(kind.Site, cells))
            {
                _refusal = BuildResult.WrongSite;
                return;
            }
            if (kind.Type == SunTemple.Type)
            {
                if (WhyNoSunTemple?.Invoke() is { } reasonNot) _refusal = reasonNot;
                else PlaceSunTemple(north);
                return;
            }
            if (Mausoleum.OfType(kind.Type) != null)
            {
                if (HasSandstoneForMausoleum?.Invoke() == false) _refusal = BuildResult.NoSandstoneForMausoleum;
                else PlaceMausoleum(north);
                return;
            }
            if (kind.Type == Sphinx.Type)
            {
                for (int i = 0; i < Sphinx.Pieces; i++) PutSquare((north.X + i * Sphinx.PieceSize, north.Y), Sphinx.PieceSize, Sphinx.OnSite(i), Terrain.Building);
                return;
            }
            if (MonumentPlan.OfType(kind.Type) is { } plan)
            {
                MarkSite(plan, cells, (plan as Pyramid)?.Causeway);
                return;
            }
            if (TempleComplex.Has(kind.Type))
            {
                PlaceComplex(kind, north);
                return;
            }
            if (Forts.Has(kind.Type))
            {
                PlaceFort(north);
                Cost = _models[kind.Type].Cost;
                return;
            }
            foreach (var at in cells)
                if (kind.Type == BuildingCatalog.StorageYard) Place(at, Terrain.Building, at == north ? kind.Image : StorageImages.Free);
                else Place(at, Terrain.Building, ImageOf(kind, north), CityMap.EdgeOf(at.X - north.X, at.Y - north.Y, kind.Size));
            if (_tool.IsMirrored) _map.Mirror(cells);
            Cost = _models[kind.Type].Cost;
        }

        // ---- Ferries come in pairs, and the second landing pays for both.

        private ((int X, int Y) At, int Side, Dictionary<(int X, int Y), CityCell> Before)? _firstLanding;
        private (int X, int Y)? _landing; // the one the preview puts, or the one that was there

        /// <summary>The corner of the landing in the cell, if it has none on the other bank.</summary>
        public Func<int, int, (int X, int Y)?>? LoneFerryAt { get; set; }

        /// <summary>Two landings were placed for one another.</summary>
        public event Action<(int X, int Y), (int X, int Y)>? FerriesJoined;

        /// <summary>A landing waits for the one on the other bank.</summary>
        public bool IsFerryWaiting => _firstLanding != null;

        /// <summary>The corners of where the landing on the other bank might be, while it is waited for.</summary>
        public (int X, int Y)[] OtherBanks => _firstLanding is { } first ? BanksFor(BuildingCatalog.Find(BuildingCatalog.Ferry)!, first.At, first.Side) : [];

        private (int X, int Y)[] BanksFor(BuildingKind kind, (int X, int Y) at, int side) =>
            FerryLanes.Opposite(_map, at, side).Where(other => LoneFerryAt?.Invoke(other.X, other.Y) == other || IsFreeShore(kind, other)).ToArray();

        /// <summary>Which side of a landing has the water, there already or yet to be.</summary>
        private int? SideOfLanding(BuildingKind kind, (int X, int Y) at) =>
            Shore.Find(_map.Contains(at.X, at.Y) ? _map.ImageAt(at.X, at.Y) : null) is { Type: BuildingCatalog.Ferry } landing ? landing.Side
                : IsFreeShore(kind, at) ? Shore.SideAt(_map, at.X, at.Y, kind.Size) : null;

        private bool IsFreeShore(BuildingKind kind, (int X, int Y) at) => Shore.SideAt(_map, at.X, at.Y, kind.Size) != null
            && Rectangle(at, (at.X + kind.Size - 1, at.Y + kind.Size - 1)).All(cell => (_map.TerrainAt(cell.X, cell.Y) & ~(Free | Terrain.Water | AtSea)) == 0);

        /// <summary>People could cross from there: to the landing that waits, or to some place on the other bank.</summary>
        private bool HasOtherBank(BuildingKind kind, (int X, int Y) at)
        {
            if (SideOfLanding(kind, at) is not { } side) return false;
            if (_firstLanding is { } first)
                return first.At != at && FerryLanes.Opposite(_map, first.At, first.Side).Contains(at) && FerryLanes.Between(_map, first.At, at) != null;
            if (Shore.BerthOf(_map, at.X, at.Y, kind.Size) is not { } berth) return false;
            var reached = Paths.DistancesFrom(_map, berth, _map.CanSail);
            return BanksFor(kind, at, side).Any(other => Shore.BerthOf(_map, other.X, other.Y, kind.Size) is { } there && reached[there.X, there.Y] > 0
                && FerryLanes.Between(_map, at, other) != null);
        }

        private void PlaceFerry(BuildingKind kind, (int X, int Y) at, (int X, int Y)[] cells)
        {
            _landing = LoneFerryAt?.Invoke(at.X, at.Y);
            if (_landing is { } old)
            {
                if (!HasOtherBank(kind, old)) (_landing, _refusal) = (null, BuildResult.NoOtherBank);
            }
            else if (Shore.SideAt(_map, at.X, at.Y, kind.Size) is not { } side) _refusal = BuildResult.WrongSite;
            else if (!IsFreeShore(kind, at) || cells.Any(cell => IsOccupied?.Invoke(cell.X, cell.Y) == true)) return;
            else if (!HasOtherBank(kind, at)) _refusal = BuildResult.NoOtherBank;
            else
            {
                PutOnShore(kind, at, cells, Shore.ImageOf(kind.Type, side));
                _landing = at;
            }
            Cost = _landing != null && IsFerryWaiting ? _models[kind.Type].Cost : 0;
        }

        private BuildResult CommitFerry(BuildingKind kind)
        {
            if (_landing is not { } at) return _refusal;
            if (_treasury.Funds <= CreditLimit)
            {
                Cancel();
                return BuildResult.OutOfCredit;
            }
            _landing = null;
            _treasury.Pay(Cost);
            var (before, cost) = (_before, Cost);
            (_before, Cost) = (new(), 0);
            Announce();
            if (before.Count > 0) Settled?.Invoke(before.Keys.ToArray(), kind);
            if (_firstLanding is not { } first)
            {
                _firstLanding = (at, Shore.Find(_map.ImageAt(at.X, at.Y))!.Value.Side, before);
                _undo = null;
                return BuildResult.NeedsOtherBank;
            }
            _firstLanding = null;
            FerriesJoined?.Invoke(first.At, at);
            foreach (var (cell, old) in first.Before) before[cell] = old;
            _undo = before.Count > 0 ? (before, cost) : null;
            return new[] { first.At, at }.All(corner => Rectangle(corner, (corner.X + kind.Size - 1, corner.Y + kind.Size - 1)).Any(HasRoadBeside)) ? BuildResult.Done : BuildResult.NoRoad;
        }

        /// <summary>Gives up the second landing, and the first goes with it if it was new.</summary>
        public void Abandon()
        {
            if (_firstLanding is not { } first) return;
            Cancel();
            _firstLanding = null;
            if (first.Before.Count == 0) return;
            foreach (var (at, cell) in first.Before) Write(at, cell);
            Announce();
            Settled?.Invoke(first.Before.Keys, null);
        }

        private void PlaceOnShore(BuildingKind kind, (int X, int Y) north, (int X, int Y)[] cells)
        {
            if (kind.Type == BuildingCatalog.Ferry) PlaceFerry(kind, north, cells);
            else if (Shore.SideAt(_map, north.X, north.Y, kind.Size) is not { } side) _refusal = BuildResult.WrongSite;
            else if (kind.Type != BuildingCatalog.FishingWharf && !CanReach(Shore.BerthOf(_map, north.X, north.Y, kind.Size))) _refusal = BuildResult.NoRiver;
            else if (FreeCells(_tool, north.X, north.Y).All(free => free))
                PutOnShore(kind, north, cells, Shore.ImageOf(kind.Type, side));
        }

        private void PutOnShore(BuildingKind kind, (int X, int Y) north, (int X, int Y)[] cells, GameImage image)
        {
            foreach (var at in cells)
                Place(at, Terrain.Building | _map.TerrainAt(at.X, at.Y) & Terrain.Water, image, CityMap.EdgeOf(at.X - north.X, at.Y - north.Y, kind.Size));
            Cost = _models[kind.Type].Cost;
        }

        /// <summary>The bridge that the tool would build from there. What is being shown is already on the map.</summary>
        private (int X, int Y, byte Piece)[] BridgeFrom(BuildTool tool, int x, int y) =>
            tool == _tool && _before.ContainsKey((x, y)) ? _before.Keys.Select(at => (at.X, at.Y, _map.BridgeAt(at.X, at.Y))).Where(cell => cell.Item3 != 0).ToArray() : Bridges.From(_map, x, y);

        /// <summary>A bridge costs by the cell, and leaves the water as it is.</summary>
        private void PlaceBridge(BuildingKind kind, (int X, int Y) start)
        {
            var bridge = Bridges.From(_map, start.X, start.Y);
            if (bridge.Length == 0) _refusal = BuildResult.WrongSite;
            foreach (var (x, y, piece) in bridge)
            {
                var water = _map.CellAt(x, y);
                Write((x, y), water with { Terrain = water.Terrain | Terrain.Road, Bridge = piece }, remember: true);
                Cost += _models[kind.Type].Cost;
            }
        }

        private bool CanReach((int X, int Y)? berth) => RiverEntry is not { } entry
            || berth is { } at && Paths.DistancesFrom(_map, entry, _map.CanSail)[at.X, at.Y] > 0;

        private void PlaceComplex(BuildingKind kind, (int X, int Y) north)
        {
            int god = kind.Type - BuildingCatalog.FirstComplex;
            _map.Complex = GameImage.Complexes[god];
            foreach (var (x, y, image) in TempleComplex.YardOf(god, _tool.IsTurned)) Place((north.X + x, north.Y + y), Terrain.Building, image);
            for (int hall = 0; hall < TempleComplex.Halls; hall++)
            {
                var (x, y) = TempleComplex.HallAt(hall, _tool.IsTurned);
                PutSquare((north.X + x, north.Y + y), TempleComplex.HallSize, TempleComplex.HallOf(god, hall, _tool.IsTurned, 0), Terrain.Building);
            }
            Cost = _models[kind.Type].Cost;
        }

        /// <summary>One of the halls of the complex changes, wherever in it the mouse is.</summary>
        private void PlaceUpgrade(BuildingKind kind, (int X, int Y) at)
        {
            if (UpgradeAt(kind.Type, at.X, at.Y) is not { } upgrade)
            {
                _refusal = HasBuilding?.Invoke(BuildingCatalog.FirstComplex) == false ? BuildResult.NoComplex
                    : TempleComplex.Find(_map, at.X, at.Y) == null ? BuildResult.NotOnComplex : BuildResult.HasUpgrade;
                return;
            }
            foreach (var cell in Rectangle((upgrade.X, upgrade.Y), (upgrade.X + TempleComplex.HallSize - 1, upgrade.Y + TempleComplex.HallSize - 1))) SetImage(cell, upgrade.Image);
            Cost = _models[kind.Type].Cost;
        }

        private void PlaceFort((int X, int Y) north)
        {
            PutSquare(north, Forts.Size, Forts.Image, Terrain.Building);
            PutSquare((north.X + Forts.ToGround.X, north.Y + Forts.ToGround.Y), Forts.GroundSize, Forts.GroundImage, Terrain.Building);
        }

        private void PutSquare((int X, int Y) corner, int size, GameImage image, Terrain what)
        {
            foreach (var at in Rectangle(corner, (corner.X + size - 1, corner.Y + size - 1)))
                Place(at, what, image, CityMap.EdgeOf(at.X - corner.X, at.Y - corner.Y, size));
        }

        /// <summary>
        /// A monument starts as stakes in the corners of the site, whose ground stays as it is, and planks beside it,
        /// where people come in.
        /// </summary>
        private void MarkSite(MonumentPlan plan, (int X, int Y)[] cells, (int X, int Y)? causeway)
        {
            var (west, north) = cells[0];
            var (east, south) = cells[^1];
            var around = Enumerable.Range(west, east - west + 1).Select(x => (X: x, Y: south + 1)).Prepend((X: west + plan.EntryColumn, Y: south + 1))
                .Concat(Enumerable.Range(north, south - north + 1).Reverse().Select(y => (X: west - 1, Y: y)))
                .Concat(Enumerable.Range(west, east - west + 1).Select(x => (X: x, Y: north - 1)))
                .Concat(Enumerable.Range(north, south - north + 1).Select(y => (X: east + 1, Y: y)));
            if (around.Where(at => IsFree(_tool, at.X, at.Y)).Select(at => ((int X, int Y)?)at).FirstOrDefault() is not { } entry) return;

            if (causeway is { } start)
            {
                if (Causeway.Find(_map, (west + start.X, north + start.Y)) is not { } way)
                {
                    _refusal = BuildResult.NoWayToWater;
                    return;
                }
                foreach (var (corner, type) in way) MarkPiece(plan, corner, type);
            }

            Place(entry, Terrain.Building | Terrain.Road, MonumentPlan.Entry);
            foreach (var at in cells)
            {
                SplitPiece(at);
                Place(at, Terrain.Building | Terrain.OpenSite, plan.IsCorner(at.X - west, at.Y - north) ? plan.Stake : _map.ImageAt(at.X, at.Y)!.Value);
            }
        }

        /// <summary>The pieces at both ends of a causeway have stakes on the ground, and the others nothing to see.</summary>
        private void MarkPiece(MonumentPlan plan, (int X, int Y) corner, int type)
        {
            foreach (var at in Causeway.CellsOf(corner))
            {
                bool isInWater = (_map.TerrainAt(at.X, at.Y) & Terrain.Water) != 0;
                if (!isInWater) SplitPiece(at);
                var cell = _map.CellAt(at.X, at.Y);
                if (!isInWater && type != Causeway.Road) cell = cell with { Image = _map.NumberOf(plan.Stake), Edge = CityMap.SingleCell };
                Write(at, cell with { Terrain = cell.Terrain | Terrain.OpenSite }, remember: true);
            }
        }

        /// <summary>The obelisk is there from the start, and stakes mark where the walls and the temple before the gate will be.</summary>
        private void PlaceSunTemple((int X, int Y) handle)
        {
            foreach (var (kind, x, y, size) in SunTemple.Parts)
            {
                var (west, north) = (handle.X + x, handle.Y + y);
                if (kind == TemplePart.Obelisk)
                {
                    PutSquare((west, north), size, SunTemple.Rough, Terrain.Building);
                    continue;
                }
                foreach (var at in Rectangle((west, north), (west + size - 1, north + size - 1)))
                {
                    bool isStaked = kind is TemplePart.Vestibule or TemplePart.Foretemple or (>= TemplePart.NorthCorner and <= TemplePart.WestCorner)
                        && (at.X == west || at.X == west + size - 1) && (at.Y == north || at.Y == north + size - 1);
                    MarkPart(at, isStaked);
                }
            }
        }

        /// <summary>The floors of the four pieces are there from the start, and stakes mark the corners of the yard.</summary>
        private void PlaceMausoleum((int X, int Y) north)
        {
            for (int i = 0; i < Mausoleum.Parts.Count; i++)
            {
                var part = Mausoleum.Parts[i];
                var at   = (X: north.X + part.X, Y: north.Y + part.Y);
                if (i < Mausoleum.Pieces) PutSquare(at, part.Size, Mausoleum.OnSite(i), Terrain.Building);
                else MarkPart(at, part.IsStaked);
            }
        }

        private void PlaceAlexandrian(AlexandrianMonument monument, (int X, int Y) handle, (int X, int Y)[] cells)
        {
            if (!FreeCells(_tool, handle.X, handle.Y).All(free => free))
            {
                if (monument.IsOnRock && !cells.Where((at, i) => !IsDoorOf(monument, i)).All(at => _map.Contains(at.X, at.Y) && (_map.TerrainAt(at.X, at.Y) & ~Free) == Terrain.Rock)) _refusal = BuildResult.NotInCliff;
                return;
            }
            for (int i = 0; i < monument.Parts.Count; i++)
            {
                var part = monument.Parts[i];
                var (west, north) = (handle.X + part.X, handle.Y + part.Y);
                if (monument.FirstStage == 0) PutSquare((west, north), part.Size, monument.ImageAt(i, 0)!.Value, Terrain.Building);
                else
                    foreach (var at in Rectangle((west, north), (west + part.Size - 1, north + part.Size - 1))) // people may walk there
                        Place(at, Terrain.OpenSite, monument.HasStake(i, (at.X - west, at.Y - north)) ? monument.StakeImage : _map.ImageAt(at.X, at.Y)!.Value);
            }
            if (!monument.OwnsDoor) return;
            var door = (X: handle.X + monument.Door.X, Y: handle.Y + monument.Door.Y);
            SplitPiece(door);
            var ground = _map.CellAt(door.X, door.Y);
            Write(door, ground with { Terrain = ground.Terrain | Terrain.Building | Terrain.OpenSite }, remember: true);
        }

        private static bool IsDoorOf(AlexandrianMonument monument, int cell) => monument.OwnsDoor && cell == monument.Parts.Sum(part => part.Size * part.Size);

        /// <summary>All of it looks like bare ground at first, but the room by the entrance, which has no light yet.</summary>
        private void PlaceTomb(RoyalTomb tomb, (int X, int Y) handle, (int X, int Y)[] cells)
        {
            if (!FreeCells(_tool, handle.X, handle.Y).All(free => free))
            {
                var door = tomb.Parts.First(part => part.Kind == TombPart.Entrance);
                _refusal = cells.All(at => at == (handle.X + door.X, handle.Y + door.Y) || Cliffs.Has(_map, at.X, at.Y)) ? BuildResult.NoWayIn : BuildResult.NotInCliff;
                return;
            }
            for (int i = 0; i < tomb.Parts.Count; i++)
            {
                var part  = tomb.Parts[i];
                var north = (X: handle.X + part.X, Y: handle.Y + part.Y);
                if (i == 0) PutSquare(north, part.Size, tomb.ImageOf(0, RoomStage.Digging, isDark: true, isFinished: false, 0), Terrain.Building);
                else
                    foreach (var at in Rectangle(north, (north.X + part.Size - 1, north.Y + part.Size - 1)))
                        Place(at, Terrain.Building, tomb.ImageOf(i, RoomStage.Closed, isDark: true, isFinished: false, _map.RandomAt(at.X, at.Y)));
            }
        }

        // A cell that the works have not come to yet.
        private void MarkPart((int X, int Y) at, bool isStaked)
        {
            SplitPiece(at);
            Place(at, Terrain.Building | Terrain.OpenSite, isStaked ? MonumentPlan.StakeIn(_map.Monument) : _map.ImageAt(at.X, at.Y)!.Value);
        }

        // The soil of a farm shows how fertile its cells are.
        private GameImage ImageOf(BuildingKind kind, (int X, int Y) north) =>
            kind.Site == Site.Shore ? Shore.ImageOf(kind.Type, _map.Contains(north.X, north.Y) ? Shore.SideAt(_map, north.X, north.Y, kind.Size) ?? 0 : 0)
            : kind.Site == Site.Bank ? Lifts.ImageOf(_map.Contains(north.X, north.Y) ? Lifts.Find(_map.ImageAt(north.X, north.Y)) ?? Lifts.SideAt(_map, north.X, north.Y) ?? 0 : 0, Lifts.IsByPlain(_map, north.X, north.Y))
            : BuildingCatalog.IsFarm(kind.Type) ? FarmAt(kind, north) : kind.Image;

        private GameImage FarmAt(BuildingKind kind, (int X, int Y) north) => !IsOnFloodplain(_map, north, kind.Size) ? Floodplain.Farmyard(isIrrigated: false)
            : Floodplain.Soil(Enumerable.Range(0, kind.Size * kind.Size).Select(i => (X: north.X + i % kind.Size, Y: north.Y + i / kind.Size))
                .Select(at => _map.Contains(at.X, at.Y) ? FertilityAt?.Invoke(at.X, at.Y) ?? 100 : 100).ToArray());

        /// <summary>One cell of it is enough for the flood to rule the farm.</summary>
        internal static bool IsOnFloodplain(CityMap map, (int X, int Y) north, int size) =>
            Enumerable.Range(0, size * size).Select(i => (X: north.X + i % size, Y: north.Y + i / size)).Any(at => map.Contains(at.X, at.Y) && (map.TerrainAt(at.X, at.Y) & Terrain.Floodplain) != 0);

        private bool IsOre((int X, int Y) at) => (_map.TerrainAt(at.X, at.Y) & Terrain.Rock) != 0
            && _map.ImageAt(at.X, at.Y) is { Archive: "Pharaoh_Terrain", Index: >= FirstOre and <= LastOre };

        private bool Suits(Site site, (int X, int Y)[] cells)
        {
            var (north, south) = (cells[0], cells[^1]);
            return site switch
            {
                Site.Groundwater => cells.All(at => (_map.TerrainAt(at.X, at.Y) & Terrain.Groundwater) != 0),
                Site.NearWater   => Around(2).Any(terrain => (terrain & Terrain.Water) != 0),
                Site.NearRock    => Rectangle((north.X - 1, north.Y - 1), (south.X + 1, south.Y + 1)).Any(at => (_map.TerrainAt(at.X, at.Y) & Terrain.Rock) != 0 && !IsOre(at)),
                Site.NearAnyRock => Around(1).Any(terrain => (terrain & Terrain.Rock) != 0),
                Site.NearOre     => Rectangle((north.X - 1, north.Y - 1), (south.X + 1, south.Y + 1)).Any(IsOre),
                Site.NearTrees   => Around(1).Any(terrain => (terrain & Terrain.Tree) != 0),
                Site.NearMarsh   => Around(1).Any(terrain => (terrain & Terrain.Marsh) != 0),
                Site.Farmland    => Around(1).Any(terrain => (terrain & (Terrain.Meadow | Terrain.Floodplain)) != 0),
                _                => true,
            };

            IEnumerable<Terrain> Around(int reach) =>
                Rectangle((north.X - reach, north.Y - reach), (south.X + reach, south.Y + reach)).Select(at => _map.TerrainAt(at.X, at.Y));
        }

        private bool HasRoadNear((int X, int Y) at) =>
            Rectangle((at.X - RoadReach, at.Y - RoadReach), (at.X + RoadReach, at.Y + RoadReach))
                .Any(near => (_map.TerrainAt(near.X, near.Y) & Terrain.Road) != 0);

        private IEnumerable<(int X, int Y)> Rectangle((int X, int Y) a, (int X, int Y) b, bool isInside = true) =>
            from y in Enumerable.Range(Math.Min(a.Y, b.Y), Math.Abs(a.Y - b.Y) + 1)
            from x in Enumerable.Range(Math.Min(a.X, b.X), Math.Abs(a.X - b.X) + 1)
            where !isInside || _map.Contains(x, y)
            select (x, y);

        /// <summary>
        /// Shortest path through free cells and roads. Among those of equal length, the original's: retraced from
        /// the end to the start, trying the sides in this order.
        /// </summary>
        private List<(int X, int Y)> Route((int X, int Y) from, (int X, int Y) to, Terrain crossed)
        {
            var path = new List<(int X, int Y)>();
            if (!CanCross(from) || !CanCross(to)) return path;

            var steps = new Dictionary<(int X, int Y), int> { [from] = 0 };
            var queue = new Queue<(int X, int Y)>([from]);
            while (queue.Count > 0 && !steps.ContainsKey(to))
            {
                var at = queue.Dequeue();
                foreach (var next in Sides.Select(side => (at.X + side.X, at.Y + side.Y)))
                    if (CanCross(next) && CanStep(at, next) && steps.TryAdd(next, steps[at] + 1)) queue.Enqueue(next);
            }
            if (!steps.ContainsKey(to)) return path;

            var order = SidesToward(from.X - to.X, from.Y - to.Y).Select(side => Sides[side]).ToArray();
            path.Add(to);
            for (var at = to; at != from; path.Add(at))
                at = order.Select(side => (at.X + side.X, at.Y + side.Y))
                    .First(next => steps.TryGetValue(next, out int step) && step == steps[at] - 1 && CanStep(next, at));
            return path;

            bool CanStep((int X, int Y) at, (int X, int Y) next) => Ditches.CanStep(_map, at, next, crossed) && PlainEdge.CanStep(_map, at, next);
        }

        private static int[] SidesToward(int x, int y)
        {
            if (y < 0 && x >= 0) return [0, 1, 3, 2];
            if (x > 0) return [1, 2, 0, 3];
            if (y > 0) return [2, 3, 1, 0];
            return [3, 0, 2, 1];
        }

        private bool CanCross((int X, int Y) at) => _map.Contains(at.X, at.Y)
            && ((InTheWay(_tool, at.X, at.Y) & ~(Kept | Terrain.Ditch)) is 0 or Terrain.Road || _map.IsRoadblock(at.X, at.Y) || _map.BridgeAt(at.X, at.Y) != 0);

        private void Place((int X, int Y) at, Terrain what, GameImage image, byte edge = CityMap.SingleCell)
        {
            SplitPiece(at);
            var kept = _map.TerrainAt(at.X, at.Y) & Kept;
            Write(at, new CityCell(_map.NumberOf(image), edge, kept | what), remember: true);
        }

        private void ClearCell((int X, int Y) at)
        {
            if ((_map.TerrainAt(at.X, at.Y) & (Terrain.Building | Terrain.Road | Terrain.Gate)) == (Terrain.Building | Terrain.Road))
            {
                Write(at, new CityCell(_map.NumberOf(RoadFor(_map, at)), CityMap.SingleCell, _map.TerrainAt(at.X, at.Y) & ~Terrain.Building), remember: true);
                return;
            }
            var original = _original.CellAt(at.X, at.Y);
            if ((_map.TerrainAt(at.X, at.Y) & (Terrain.Water | Terrain.Floodplain)) == Terrain.Water)
            {
                Write(at, (original.Terrain & (Terrain.Water | Terrain.Building | Terrain.OpenSite)) == Terrain.Water ? original : Shore.WaterAt(_map, at), remember: true);
                return;
            }
            var kept = _map.TerrainAt(at.X, at.Y) & Kept;
            // The floodplain is what its mud and grass are now.
            bool isPlain = (kept & Terrain.Floodplain) != 0;
            // Ground that was there when the map opened goes back to what it was.
            if (!(isPlain && LandAt != null) && HasNothing(original.Terrain) && original.Edge == CityMap.SingleCell)
            {
                Write(at, original, remember: true);
                return;
            }
            var image = isPlain ? LandAt?.Invoke(at) ?? Floodplain.Dry(FertilityAt?.Invoke(at.X, at.Y) ?? 100, _map.RandomAt(at.X, at.Y), 0) : Ground.For(_map, at);
            Write(at, new CityCell(_map.NumberOf(image), CityMap.SingleCell, kept), remember: true);
        }

        /// <summary>A building is cleared whole, even if only one of its cells is touched.</summary>
        private IEnumerable<(int X, int Y)> Whole((int X, int Y) at) =>
            MonumentOf(at) is { } monument ? monument
            : Venues.Find(_map, at.X, at.Y) is { } venue ? Venues.CellsOf(venue.Type).Select(cell => (venue.X + cell.X, venue.Y + cell.Y))
            : TempleComplex.Find(_map, at.X, at.Y) is { } complex ? TempleComplex.CellsOf(complex.IsStanding).Select(cell => (complex.X + cell.X, complex.Y + cell.Y))
            : Forts.Find(_map, at.X, at.Y) is { } fort ? Forts.Cells.Select(cell => (fort.X + cell.X, fort.Y + cell.Y))
            : TowerOf(at) is { } tower ? Rectangle(tower, (tower.X + YardSize - 1, tower.Y + YardSize - 1))
            : Gatehouse.Find(_map, at.X, at.Y) is { } gate ? Gatehouse.CellsOf(gate.IsTurned).Select(cell => (gate.X + cell.X, gate.Y + cell.Y))
            : (_map.TerrainAt(at.X, at.Y) & Terrain.Building) != 0 ? Piece(at) : [at];

        private const int YardSize = 3;

        /// <summary>Where the tower is, if the cell belongs to a storage yard.</summary>
        private (int X, int Y)? TowerOf((int X, int Y) at)
        {
            foreach (var (x, y) in Rectangle((at.X - YardSize + 1, at.Y - YardSize + 1), at))
                if (BuildingCatalog.DrawnWith(_map.ImageAt(x, y))?.Type == BuildingCatalog.StorageYard) return (x, y);
            return null;
        }

        /// <summary>The cells covered by the same image as this one.</summary>
        private (int X, int Y)[] Piece((int X, int Y) at)
        {
            var cell = _map.CellAt(at.X, at.Y);
            int left = at.X - cell.PieceX, top = at.Y - cell.PieceY;
            return Rectangle((left, top), (left + 7, top + 7)).Where(other =>
            {
                var part = _map.CellAt(other.X, other.Y);
                return part.Image == cell.Image && part.PieceX == other.X - left && part.PieceY == other.Y - top;
            }).ToArray();
        }

        /// <summary>Leaves bare the ground of something that is there before the city begins.</summary>
        internal void Prepare(IEnumerable<(int X, int Y)> cells)
        {
            foreach (var at in cells) Place(at, Terrain.Building, MonumentPlan.Dirt(_map.RandomAt(at.X, at.Y)));
        }

        /// <summary>Empty ground also comes in pieces of several cells; touching one splits them all.</summary>
        private void SplitPiece((int X, int Y) at)
        {
            var piece = Piece(at);
            if (piece.Length < 2) return;

            foreach (var part in piece)
                Write(part, (_map.TerrainAt(part.X, part.Y) & Terrain.Water) != 0 ? Shore.WaterAt(_map, part)
                    : new CityCell(_map.NumberOf(Ground.For(_map, part)), CityMap.SingleCell, _map.TerrainAt(part.X, part.Y)), remember: true);
        }

        private void JoinRoads()
        {
            var near = _before.Keys.SelectMany(at => Sides.Select(side => (at.X + side.X, at.Y + side.Y)).Append(at))
                .Distinct().Where(IsPlainRoad).ToArray();
            foreach (var at in near) SetImage(at, RoadFor(_map, at));
        }

        private void JoinDitches()
        {
            foreach (var (at, image) in Ditches.Outdated(_map, _before.Keys).ToArray()) SetImage(at, image);
        }

        /// <summary>Grass near something is not like the grass in the open.</summary>
        private void RedrawGround(IReadOnlyCollection<(int X, int Y)> changed)
        {
            foreach (var (at, image) in Ground.Lay(_map, changed, isCleared: _tool == BuildTool.Clear))
                if (_map.ImageAt(at.X, at.Y) != image)
                    Write(at, new CityCell(_map.NumberOf(image), CityMap.SingleCell, _map.TerrainAt(at.X, at.Y)), remember: true);
        }

        /// <summary>Walls are drawn according to what is around them.</summary>
        private void JoinWalls()
        {
            foreach (var (at, image) in Walls.Outdated(_map, _before.Keys).ToArray()) SetImage(at, image);
        }

        /// <summary>Gardens and plazas are drawn again when there is one more or one less.</summary>
        private void JoinBeauties()
        {
            if (_before.Any(cell => IsGarden(cell.Value.Terrain) || IsGarden(_map.TerrainAt(cell.Key.X, cell.Key.Y)))) Redraw(Beautification.DrawGardens(_map));
            if (_before.Any(cell => Beautification.IsPlaza(_map.ImageOf(cell.Value)) || Beautification.IsPlaza(_map.ImageAt(cell.Key.X, cell.Key.Y))))
                Redraw(Beautification.DrawPlazas(_map));

            bool IsGarden(Terrain terrain) => (terrain & Terrain.Garden) != 0;

            void Redraw(IEnumerable<((int X, int Y) At, GameImage Image, byte Edge)> cells)
            {
                foreach (var (at, image, edge) in cells.ToArray())
                {
                    var cell = new CityCell(_map.NumberOf(image), edge, _map.TerrainAt(at.X, at.Y));
                    if (_map.CellAt(at.X, at.Y) != cell) Write(at, cell, remember: true);
                }
            }
        }

        /// <summary>The image of a road that joins those around it. It stays paved if it was.</summary>
        internal static GameImage RoadFor(CityMap map, (int X, int Y) at) => RoadFor(map, at, IsPaved(map.ImageAt(at.X, at.Y)));

        internal static GameImage RoadFor(CityMap map, (int X, int Y) at, bool isPaved)
        {
            if (Ditches.Has(map, at)) return Ditches.For(map, at, Ditches.IsFull(map.ImageAt(at.X, at.Y)), isPaved);
            if (PlainEdge.RoadAt(map, at) is { } crossing) return crossing;
            int joined = 0;
            for (int side = 0; side < Sides.Length; side++)
            {
                var (x, y) = (at.X + Sides[side].X, at.Y + Sides[side].Y);
                if (map.Contains(x, y) && ((map.TerrainAt(x, y) & Terrain.Road) != 0 || map.IsLanding(x, y))) joined |= 1 << side;
            }
            bool isOverMud = (map.TerrainAt(at.X, at.Y) & Terrain.Floodplain) != 0;
            return new GameImage("Pharaoh_Terrain", Roads[joined] + (isOverMud ? ToFloodplainRoad : isPaved ? ToPavedRoad : 0));
        }

        private void SetImage((int X, int Y) at, GameImage image) =>
            Write(at, _map.CellAt(at.X, at.Y) with { Image = _map.NumberOf(image) }, remember: true);

        private void Write((int X, int Y) at, CityCell cell, bool remember = false)
        {
            if (remember) _before.TryAdd(at, _map.CellAt(at.X, at.Y));
            _map.SetCell(at.X, at.Y, cell);
            _touched.Add(at);
        }
    }
}
