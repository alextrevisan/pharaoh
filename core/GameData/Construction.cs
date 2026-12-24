using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>What the mouse builds: houses, roads, nothing (clearing) or a building of some kind.</summary>
    public readonly record struct BuildTool
    {
        private enum Action { House, Road, Clear, Building }

        private readonly Action _action;

        private BuildTool(Action action, BuildingKind? kind = null) => (_action, Kind) = (action, kind);

        public static readonly BuildTool House = new(Action.House), Road = new(Action.Road), Clear = new(Action.Clear);
        public static BuildTool For(BuildingKind kind) => new(Action.Building, kind);

        /// <summary>Null for houses, roads and clearing.</summary>
        public BuildingKind? Kind { get; }
    }

    public enum BuildResult { Done, Blocked, OutOfCredit, PlotsTooFar, NoRoad, WrongSite }

    /// <summary>Where the money comes from.</summary>
    public interface ITreasury
    {
        int Funds { get; set; }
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

        private const Terrain Free = Terrain.Groundwater | Terrain.Meadow;
        // What stays in the ground whatever is built on it.
        private const Terrain Kept = Free | Terrain.Floodplain;

        internal static readonly GameImage Lot = new("Pharaoh_General", 792);
        private static readonly GameImage Grid = new("Pharaoh_Terrain", 581); // plots, while dragging

        // Road image by which neighbors are also roads: north 1, east 2, south 4 and west 8.
        private const int FirstRoad = 1005, LastRoad = 1022;
        private const int ToFloodplainRoad = 344; // the same roads, over mud
        private static readonly int[] Roads =
            [1017, 1013, 1014, 1009, 1015, 1005, 1010, 1018, 1016, 1012, 1006, 1021, 1011, 1020, 1019, 1022];

        // North, east, south, west.
        private static readonly (int X, int Y)[] Sides = [(0, -1), (1, 0), (0, 1), (-1, 0)];

        // The floor of a booth: over the crossing, the road to the east and the one to the south.
        private static readonly GameImage[] BoothFloor =
            [new("Pharaoh_General", 2376), new("Pharaoh_General", 2377), new("Pharaoh_General", 2378)];

        // Rocks with metal.
        private const int FirstOre = 563, LastOre = 576;

        /// <summary>The cells of a booth by the one of its stage, which comes last.</summary>
        internal static IEnumerable<(int X, int Y)> SquareOf(int x, int y) => [(x - 1, y - 1), (x, y - 1), (x - 1, y), (x, y)];

        /// <summary>Every image that building can put on the map.</summary>
        public static IEnumerable<GameImage> Images =>
            Enumerable.Range(FirstRoad, LastRoad - FirstRoad + 1).SelectMany(index => new[] { index, index + ToFloodplainRoad })
                .Select(index => new GameImage("Pharaoh_Terrain", index))
                .Concat(Ground.Images).Concat(HouseImages.All).Concat(Ruins.Images)
                .Concat(BuildingCatalog.All.Select(kind => kind.Image))
                .Concat(Floodplain.Images).Concat(StorageImages.All)
                .Concat(BoothFloor).Append(Lot).Append(Grid);

        private readonly CityMap _map;
        private readonly CityMap _original;
        private readonly BuildingModels _models;
        private readonly ITreasury _treasury;

        // What the cells changed by the preview were like.
        private Dictionary<(int X, int Y), CityCell> _before = new();
        private readonly HashSet<(int X, int Y)> _touched = new();
        private BuildTool _tool;
        private bool _onWrongSite; // the building being placed asks for another kind of ground
        private (Dictionary<(int X, int Y), CityCell> Before, int Cost)? _undo;

        public Construction(CityMap map, BuildingModels models, ITreasury treasury)
        {
            _map      = map;
            _original = map.Copy();
            _models   = models;
            _treasury = treasury;
        }

        /// <summary>Tells whether someone stands in a cell, which stops buildings but not roads and plots.</summary>
        public Func<int, int, bool>? IsOccupied { get; set; }

        /// <summary>Price of what the preview shows.</summary>
        public int Cost { get; private set; }

        public bool CanUndo => _undo != null;

        /// <summary>Cells whose image changed.</summary>
        public event Action<IReadOnlyCollection<(int X, int Y)>>? Changed;

        /// <summary>Cells where a building was confirmed or undone.</summary>
        public event Action<IReadOnlyCollection<(int X, int Y)>>? Settled;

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

        /// <summary>Image shown under the mouse, or null if the tool has none.</summary>
        public static GameImage? GhostOf(BuildTool tool) => tool.Kind is { } kind ? kind.Image
            : tool == BuildTool.House ? Lot
            : tool == BuildTool.Road ? new GameImage("Pharaoh_Terrain", FirstRoad)
            : null;

        /// <summary>The cells a building takes; the mouse holds it by the north corner.</summary>
        public static IEnumerable<(int X, int Y)> CellsOf(BuildTool tool, int x, int y)
        {
            int size = tool.Kind?.Size ?? 1;
            for (int row = 0; row < size; row++)
                for (int column = 0; column < size; column++) yield return (x + column, y + row);
        }

        /// <summary>A new building fits in the cell. A plot still in preview counts as free.</summary>
        public bool IsFree(int x, int y) => _map.Contains(x, y)
            && (Accepts(_tool, _map.TerrainAt(x, y)) || (_tool == BuildTool.House || _tool.Kind != null) && _before.ContainsKey((x, y)));

        /// <summary>As <see cref="IsFree"/>, also counting people and animals in the way of a building.</summary>
        public bool IsFree(BuildTool tool, int x, int y) =>
            IsFree(x, y) && (tool.Kind == null || IsOccupied?.Invoke(x, y) != true);

        /// <summary>Which of the cells of <see cref="CellsOf"/> are fine for the building.</summary>
        public bool[] FreeCells(BuildTool tool, int x, int y)
        {
            var cells = CellsOf(tool, x, y).ToArray();
            if (tool.Kind?.Site != Site.Crossing)
                return cells.Select(at => (tool == _tool || _map.Contains(at.X, at.Y) && Accepts(tool, _map.TerrainAt(at.X, at.Y))) && IsFree(tool, at.X, at.Y)).ToArray();
            bool crosses = IsCrossing(x, y);
            return cells.Select((at, i) => crosses && (i == cells.Length - 1 ? IsFree(tool, at.X, at.Y) : IsRoadOrPreview(at))).ToArray();
        }

        /// <summary>Roads leave the cell to the east, to the south and to some other side.</summary>
        private bool IsCrossing(int x, int y) =>
            HasRoad((x, y)) && HasRoad((x + 1, y)) && HasRoad((x, y + 1)) && (HasRoad((x - 1, y)) || HasRoad((x, y - 1)));

        private bool HasRoad((int X, int Y) at) => _map.Contains(at.X, at.Y) && (_map.TerrainAt(at.X, at.Y) & Terrain.Road) != 0;

        private bool IsRoadOrPreview((int X, int Y) at) => IsPlainRoad(at) || _tool.Kind?.Site == Site.Crossing && _before.ContainsKey(at);

        public void Preview(BuildTool tool, (int X, int Y) from, (int X, int Y) to)
        {
            Revert();
            _tool = tool;
            if (tool == BuildTool.Road)
                foreach (var at in Route(from, to).Where(at => Accepts(tool, _map.TerrainAt(at.X, at.Y))))
                {
                    Place(at, Terrain.Road, new GameImage("Pharaoh_Terrain", FirstRoad));
                    Cost += _models.RoadCost;
                }
            else if (tool == BuildTool.House)
                foreach (var at in Rectangle(from, to).Where(at => HasNothing(_map.TerrainAt(at.X, at.Y))))
                {
                    Place(at, Terrain.Building, Grid);
                    Cost += _models.HouseCost;
                }
            else if (tool == BuildTool.Clear)
                foreach (var at in Rectangle(from, to).Where(CanClear).SelectMany(Whole).Distinct().ToArray())
                {
                    ClearCell(at);
                    Cost += _models.ClearCost;
                }
            else if (tool.Kind is { } kind) PlaceBuilding(kind, to);
            JoinRoads();
            Announce();
        }

        /// <summary>Pays for and keeps what the preview shows. If it cannot, restores the map.</summary>
        public BuildResult Commit()
        {
            if (_before.Count == 0) return _onWrongSite ? BuildResult.WrongSite : BuildResult.Blocked;
            if (_treasury.Funds <= CreditLimit)
            {
                Cancel();
                return BuildResult.OutOfCredit;
            }

            var lots = _tool == BuildTool.House ? _before.Keys.Where(at => _map.ImageAt(at.X, at.Y) == Grid).ToArray() : [];
            foreach (var at in lots) SetImage(at, Lot);

            _treasury.Funds -= Cost;
            // The original does not allow undoing a clearing.
            _undo   = _tool == BuildTool.Clear ? null : (_before, Cost);
            bool isolated = _tool.Kind is { NeedsRoad: true } && !_before.Keys.Any(HasRoadBeside);
            var built = _before.Keys.ToArray();
            _before = new();
            Cost    = 0;
            Announce();
            Settled?.Invoke(built);
            if (isolated) return BuildResult.NoRoad;
            return lots.All(HasRoadNear) ? BuildResult.Done : BuildResult.PlotsTooFar;
        }

        public void Cancel()
        {
            Revert();
            Announce();
        }

        public void Undo()
        {
            if (_undo is not { } last) return;

            Cancel();
            foreach (var (at, cell) in last.Before) Write(at, cell);
            _treasury.Funds += last.Cost;
            _undo  = null;
            Announce();
            Settled?.Invoke(last.Before.Keys);
        }

        private void Revert()
        {
            foreach (var (at, cell) in _before) Write(at, cell);
            _before.Clear();
            Cost = 0;
            _onWrongSite = false;
        }

        private void Announce()
        {
            if (_touched.Count == 0) return;
            var cells = _touched.ToArray();
            _touched.Clear();
            Changed?.Invoke(cells);
        }

        private static bool HasNothing(Terrain terrain) => (terrain & ~Free) == 0;

        /// <summary>Farms go on the floodplain and nowhere else. Roads may cross it, and nothing more.</summary>
        private static bool Accepts(BuildTool tool, Terrain terrain) => tool.Kind?.Site == Site.Floodplain
            ? (terrain & ~Free) == Terrain.Floodplain
            : (terrain & ~(tool == BuildTool.Road ? Kept : Free)) == 0;

        private bool CanClear((int X, int Y) at)
        {
            var rest = _map.TerrainAt(at.X, at.Y) & ~Kept;
            return rest switch
            {
                Terrain.Tree or Terrain.Rubble => true,
                Terrain.Road     => IsPlainRoad(at),
                Terrain.Building | Terrain.Road => StageOf(at) != null,
                Terrain.Building => _map.ImageAt(at.X, at.Y) is { } image && (image == Lot || HouseImages.Contains(image) || BuildingCatalog.DrawnWith(image) != null || TowerOf(at) != null),
                _                => false,
            };
        }

        // Paved roads and bridges have other images.
        private bool IsPlainRoad((int X, int Y) at) => _map.Contains(at.X, at.Y)
            && (_map.TerrainAt(at.X, at.Y) & Terrain.Road) != 0
            && _map.ImageAt(at.X, at.Y) is { Archive: "Pharaoh_Terrain", Index: >= FirstRoad and <= LastRoad or >= FirstRoad + ToFloodplainRoad and <= LastRoad + ToFloodplainRoad };

        private bool HasRoadBeside((int X, int Y) at) => Sides.Any(side =>
            _map.Contains(at.X + side.X, at.Y + side.Y) && (_map.TerrainAt(at.X + side.X, at.Y + side.Y) & Terrain.Road) != 0);

        private void PlaceBuilding(BuildingKind kind, (int X, int Y) north)
        {
            var cells = CellsOf(_tool, north.X, north.Y).ToArray();
            if (kind.Site == Site.Crossing)
            {
                _onWrongSite = !FreeCells(_tool, north.X, north.Y).All(free => free);
                if (_onWrongSite) return;
                for (int i = 0; i < BoothFloor.Length; i++) Place(cells[i], Terrain.Building | Terrain.Road, BoothFloor[i]);
                Place(cells[^1], Terrain.Building, kind.Image);
                Cost = _models[kind.Type].Cost;
                return;
            }
            if (!cells.All(at => IsFree(_tool, at.X, at.Y))) return;
            if (!Suits(kind.Site, cells))
            {
                _onWrongSite = true;
                return;
            }
            foreach (var at in cells)
                if (kind.Type == BuildingCatalog.StorageYard) Place(at, Terrain.Building, at == north ? kind.Image : StorageImages.Free);
                else Place(at, Terrain.Building, ImageOf(kind, at), CityMap.EdgeOf(at.X - north.X, at.Y - north.Y, kind.Size));
            Cost = _models[kind.Type].Cost;
        }

        // The best soil until the city says how fertile it is.
        private static GameImage ImageOf(BuildingKind kind, (int X, int Y) at) => BuildingCatalog.IsFarm(kind.Type) ? Floodplain.Soil(100) : kind.Image;

        private bool IsOre((int X, int Y) at) => (_map.TerrainAt(at.X, at.Y) & Terrain.Rock) != 0
            && _map.ImageAt(at.X, at.Y) is { Archive: "Pharaoh_Terrain", Index: >= FirstOre and <= LastOre };

        private bool Suits(Site site, (int X, int Y)[] cells)
        {
            var (north, south) = (cells[0], cells[^1]);
            return site switch
            {
                Site.Groundwater => cells.All(at => (_map.TerrainAt(at.X, at.Y) & Terrain.Groundwater) != 0),
                Site.NearWater   => Around(2).Any(terrain => (terrain & Terrain.Water) != 0),
                Site.NearRock    => Around(1).Any(terrain => (terrain & Terrain.Rock) != 0),
                Site.NearOre     => Rectangle((north.X - 1, north.Y - 1), (south.X + 1, south.Y + 1)).Any(IsOre),
                Site.NearTrees   => Around(1).Any(terrain => (terrain & Terrain.Tree) != 0),
                Site.NearMarsh   => Around(1).Any(terrain => (terrain & Terrain.Marsh) != 0),
                _                => true,
            };

            IEnumerable<Terrain> Around(int reach) =>
                Rectangle((north.X - reach, north.Y - reach), (south.X + reach, south.Y + reach)).Select(at => _map.TerrainAt(at.X, at.Y));
        }

        private bool HasRoadNear((int X, int Y) at) =>
            Rectangle((at.X - RoadReach, at.Y - RoadReach), (at.X + RoadReach, at.Y + RoadReach))
                .Any(near => (_map.TerrainAt(near.X, near.Y) & Terrain.Road) != 0);

        private IEnumerable<(int X, int Y)> Rectangle((int X, int Y) a, (int X, int Y) b) =>
            from y in Enumerable.Range(Math.Min(a.Y, b.Y), Math.Abs(a.Y - b.Y) + 1)
            from x in Enumerable.Range(Math.Min(a.X, b.X), Math.Abs(a.X - b.X) + 1)
            where _map.Contains(x, y)
            select (x, y);

        /// <summary>
        /// Shortest path through free cells and roads. Among those of equal length, the original's: retraced from
        /// the end to the start, trying the sides in this order.
        /// </summary>
        private List<(int X, int Y)> Route((int X, int Y) from, (int X, int Y) to)
        {
            var path = new List<(int X, int Y)>();
            if (!CanCross(from) || !CanCross(to)) return path;

            var steps = new Dictionary<(int X, int Y), int> { [from] = 0 };
            var queue = new Queue<(int X, int Y)>([from]);
            while (queue.Count > 0 && !steps.ContainsKey(to))
            {
                var at = queue.Dequeue();
                foreach (var next in Sides.Select(side => (at.X + side.X, at.Y + side.Y)))
                    if (CanCross(next) && steps.TryAdd(next, steps[at] + 1)) queue.Enqueue(next);
            }
            if (!steps.ContainsKey(to)) return path;

            var order = SidesToward(from.X - to.X, from.Y - to.Y).Select(side => Sides[side]).ToArray();
            path.Add(to);
            for (var at = to; at != from; path.Add(at))
                at = order.Select(side => (at.X + side.X, at.Y + side.Y))
                    .First(next => steps.TryGetValue(next, out int step) && step == steps[at] - 1);
            return path;
        }

        private static int[] SidesToward(int x, int y)
        {
            if (y < 0 && x >= 0) return [0, 1, 3, 2];
            if (x > 0) return [1, 2, 0, 3];
            if (y > 0) return [2, 3, 1, 0];
            return [3, 0, 2, 1];
        }

        private bool CanCross((int X, int Y) at) => _map.Contains(at.X, at.Y)
            && (_map.TerrainAt(at.X, at.Y) & ~Kept) is 0 or Terrain.Road;

        private void Place((int X, int Y) at, Terrain what, GameImage image, byte edge = CityMap.SingleCell)
        {
            SplitPiece(at);
            var kept = _map.TerrainAt(at.X, at.Y) & Kept;
            Write(at, new CityCell(_map.NumberOf(image), edge, kept | what), remember: true);
        }

        private void ClearCell((int X, int Y) at)
        {
            if ((_map.TerrainAt(at.X, at.Y) & (Terrain.Building | Terrain.Road)) == (Terrain.Building | Terrain.Road))
            {
                Write(at, new CityCell(_map.NumberOf(RoadFor(_map, at)), CityMap.SingleCell, _map.TerrainAt(at.X, at.Y) & ~Terrain.Building), remember: true);
                return;
            }
            var original = _original.CellAt(at.X, at.Y);
            // Ground that was there when the map opened goes back to what it was.
            if (HasNothing(original.Terrain) && original.Edge == CityMap.SingleCell)
            {
                Write(at, original, remember: true);
                return;
            }
            var kept = _map.TerrainAt(at.X, at.Y) & Kept;
            var image = (kept & Terrain.Floodplain) != 0 ? Floodplain.Dry(_map, at, 0) : Ground.For(_map, at);
            Write(at, new CityCell(_map.NumberOf(image), CityMap.SingleCell, kept), remember: true);
        }

        /// <summary>A building is cleared whole, even if only one of its cells is touched.</summary>
        private IEnumerable<(int X, int Y)> Whole((int X, int Y) at) =>
            StageOf(at) is { } stage ? SquareOf(stage.X, stage.Y)
            : TowerOf(at) is { } tower ? Rectangle(tower, (tower.X + YardSize - 1, tower.Y + YardSize - 1))
            : (_map.TerrainAt(at.X, at.Y) & Terrain.Building) != 0 ? Piece(at) : [at];

        private const int YardSize = 3;

        /// <summary>Where the tower is, if the cell belongs to a storage yard.</summary>
        private (int X, int Y)? TowerOf((int X, int Y) at)
        {
            foreach (var (x, y) in Rectangle((at.X - YardSize + 1, at.Y - YardSize + 1), at))
                if (BuildingCatalog.DrawnWith(_map.ImageAt(x, y))?.Type == BuildingCatalog.StorageYard) return (x, y);
            return null;
        }

        /// <summary>Where the stage is, if the cell belongs to a booth.</summary>
        private (int X, int Y)? StageOf((int X, int Y) at)
        {
            if (_map.ImageAt(at.X, at.Y) is not { } image) return null;
            if (BuildingCatalog.DrawnWith(image)?.Type == BuildingCatalog.Booth) return at;
            return Array.IndexOf(BoothFloor, image) switch
            {
                0 => (at.X + 1, at.Y + 1),
                1 => (at.X, at.Y + 1),
                2 => (at.X + 1, at.Y),
                _ => null,
            };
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

        /// <summary>Empty ground also comes in pieces of several cells; touching one splits them all.</summary>
        private void SplitPiece((int X, int Y) at)
        {
            var piece = Piece(at);
            if (piece.Length < 2) return;

            foreach (var part in piece)
                Write(part, new CityCell(_map.NumberOf(Ground.For(_map, part)), CityMap.SingleCell, _map.TerrainAt(part.X, part.Y)), remember: true);
        }

        private void JoinRoads()
        {
            var near = _before.Keys.SelectMany(at => Sides.Select(side => (at.X + side.X, at.Y + side.Y)).Append(at))
                .Distinct().Where(IsPlainRoad).ToArray();
            foreach (var at in near) SetImage(at, RoadFor(_map, at));
        }

        /// <summary>The image of a road that joins those around it.</summary>
        internal static GameImage RoadFor(CityMap map, (int X, int Y) at)
        {
            int joined = 0;
            for (int side = 0; side < Sides.Length; side++)
            {
                var (x, y) = (at.X + Sides[side].X, at.Y + Sides[side].Y);
                if (map.Contains(x, y) && (map.TerrainAt(x, y) & Terrain.Road) != 0) joined |= 1 << side;
            }
            bool isOverMud = (map.TerrainAt(at.X, at.Y) & Terrain.Floodplain) != 0;
            return new GameImage("Pharaoh_Terrain", Roads[joined] + (isOverMud ? ToFloodplainRoad : 0));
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
