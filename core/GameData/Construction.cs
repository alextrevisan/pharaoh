using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    public enum BuildTool { House, Road, Clear }

    public enum BuildResult { Done, Blocked, OutOfCredit, PlotsTooFar }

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

        private static readonly GameImage Lot  = new("Pharaoh_General", 792);
        private static readonly GameImage Grid = new("Pharaoh_Terrain", 581); // plots, while dragging

        // Road image by which neighbors are also roads: north 1, east 2, south 4 and west 8.
        private const int FirstRoad = 1005, LastRoad = 1022;
        private static readonly int[] Roads =
            [1017, 1013, 1014, 1009, 1015, 1005, 1010, 1018, 1016, 1012, 1006, 1021, 1011, 1020, 1019, 1022];

        // Empty ground: grass in 11 levels, with 3 variations each, full grass and sand.
        private const int Grass = 217, GrassLevels = 12, FullGrass = 253, LastGrass = 320;
        private const int NoGrass = -1;
        private const int GrassSearch = 8;

        // North, east, south, west.
        private static readonly (int X, int Y)[] Sides = [(0, -1), (1, 0), (0, 1), (-1, 0)];

        /// <summary>Every image that building can put on the map.</summary>
        public static IEnumerable<GameImage> Images =>
            Enumerable.Range(FirstRoad, LastRoad - FirstRoad + 1)
                .Concat(Enumerable.Range(Grass, 36))
                .Concat(Enumerable.Range(265, 12))
                .Concat(Enumerable.Range(0, 8).Select(Sand))
                .Select(index => new GameImage("Pharaoh_Terrain", index))
                .Append(Lot).Append(Grid);

        private readonly CityMap _map;
        private readonly CityMap _original;
        private readonly BuildingCosts _costs;
        private readonly ITreasury _treasury;

        // What the cells changed by the preview were like.
        private Dictionary<(int X, int Y), CityCell> _before = new();
        private readonly HashSet<(int X, int Y)> _touched = new();
        private BuildTool _tool;
        private (Dictionary<(int X, int Y), CityCell> Before, int Cost)? _undo;

        public Construction(CityMap map, BuildingCosts costs, ITreasury treasury)
        {
            _map      = map;
            _original = map.Copy();
            _costs    = costs;
            _treasury = treasury;
        }

        /// <summary>Price of what the preview shows.</summary>
        public int Cost { get; private set; }

        public bool CanUndo => _undo != null;

        /// <summary>Cells whose image changed.</summary>
        public event Action<IReadOnlyCollection<(int X, int Y)>>? Changed;

        /// <summary>Image shown under the mouse, or null if the tool has none.</summary>
        public static GameImage? GhostOf(BuildTool tool) => tool switch
        {
            BuildTool.House => Lot,
            BuildTool.Road  => new GameImage("Pharaoh_Terrain", FirstRoad),
            _               => null,
        };

        /// <summary>A new building fits in the cell. A plot still in preview counts as free.</summary>
        public bool IsFree(int x, int y) => _map.Contains(x, y)
            && (HasNothing(_map.TerrainAt(x, y)) || _tool == BuildTool.House && _before.ContainsKey((x, y)));

        public void Preview(BuildTool tool, (int X, int Y) from, (int X, int Y) to)
        {
            Revert();
            _tool = tool;
            switch (tool)
            {
                case BuildTool.Road:
                    foreach (var at in Route(from, to).Where(at => HasNothing(_map.TerrainAt(at.X, at.Y))))
                    {
                        Place(at, Terrain.Road, new GameImage("Pharaoh_Terrain", FirstRoad));
                        Cost += _costs.Road;
                    }
                    break;
                case BuildTool.House:
                    foreach (var at in Rectangle(from, to).Where(at => HasNothing(_map.TerrainAt(at.X, at.Y))))
                    {
                        Place(at, Terrain.Building, Grid);
                        Cost += _costs.House;
                    }
                    break;
                case BuildTool.Clear:
                    foreach (var at in Rectangle(from, to).Where(CanClear))
                    {
                        ClearCell(at);
                        Cost += _costs.Clear;
                    }
                    break;
            }
            JoinRoads();
            Announce();
        }

        /// <summary>Pays for and keeps what the preview shows. If it cannot, restores the map.</summary>
        public BuildResult Commit()
        {
            if (_before.Count == 0) return BuildResult.Blocked;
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
            _before = new();
            Cost    = 0;
            Announce();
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
        }

        private void Revert()
        {
            foreach (var (at, cell) in _before) Write(at, cell);
            _before.Clear();
            Cost = 0;
        }

        private void Announce()
        {
            if (_touched.Count == 0) return;
            var cells = _touched.ToArray();
            _touched.Clear();
            Changed?.Invoke(cells);
        }

        private static bool HasNothing(Terrain terrain) => (terrain & ~Free) == 0;

        private bool CanClear((int X, int Y) at)
        {
            var rest = _map.TerrainAt(at.X, at.Y) & ~Free;
            return rest switch
            {
                Terrain.Tree     => true,
                Terrain.Road     => IsPlainRoad(at),
                Terrain.Building => _map.ImageAt(at.X, at.Y) == Lot,
                _                => false,
            };
        }

        // Paved roads and bridges have other images.
        private bool IsPlainRoad((int X, int Y) at) => _map.Contains(at.X, at.Y)
            && (_map.TerrainAt(at.X, at.Y) & Terrain.Road) != 0
            && _map.ImageAt(at.X, at.Y) is { Archive: "Pharaoh_Terrain", Index: >= FirstRoad and <= LastRoad };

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
            && (HasNothing(_map.TerrainAt(at.X, at.Y)) || (_map.TerrainAt(at.X, at.Y) & ~Free) == Terrain.Road);

        private void Place((int X, int Y) at, Terrain what, GameImage image)
        {
            SplitPiece(at);
            var kept = _map.TerrainAt(at.X, at.Y) & Free;
            Write(at, new CityCell(_map.NumberOf(image), CityMap.SingleCell, kept | what), remember: true);
        }

        private void ClearCell((int X, int Y) at)
        {
            var original = _original.CellAt(at.X, at.Y);
            // Ground that was there when the map opened goes back to what it was.
            if (HasNothing(original.Terrain) && original.Edge == CityMap.SingleCell)
            {
                Write(at, original, remember: true);
                return;
            }
            var kept = _map.TerrainAt(at.X, at.Y) & Free;
            Write(at, new CityCell(_map.NumberOf(Ground(at)), CityMap.SingleCell, kept), remember: true);
        }

        /// <summary>Empty ground also comes in pieces of several cells; touching one splits them all.</summary>
        private void SplitPiece((int X, int Y) at)
        {
            var cell = _map.CellAt(at.X, at.Y);
            int left = at.X - cell.PieceX, top = at.Y - cell.PieceY;
            var piece = Rectangle((left, top), (left + 7, top + 7)).Where(other =>
            {
                var part = _map.CellAt(other.X, other.Y);
                return part.Image == cell.Image && part.PieceX == other.X - left && part.PieceY == other.Y - top;
            }).ToArray();
            if (piece.Length < 2) return;

            foreach (var part in piece)
                Write(part, new CityCell(_map.NumberOf(Ground(part)), CityMap.SingleCell, _map.TerrainAt(part.X, part.Y)), remember: true);
        }

        private GameImage Ground((int X, int Y) at)
        {
            int random = _map.RandomAt(at.X, at.Y);
            int level  = GrassAround(at);
            return new GameImage("Pharaoh_Terrain", level switch
            {
                NoGrass              => Sand(random & 7),
                < GrassLevels        => Grass + GrassLevels * (random % 3) + level,
                _                    => FullGrass + 12 + random % 12,
            });
        }

        private static int Sand(int random) => ((random & 1) == 0 ? 321 : 491) + random;

        /// <summary>
        /// How much grass the cell should have, by the average of the nearest empty ones. Only standalone maps
        /// store that level, so it comes from the images. Far from any empty ground, full grass.
        /// </summary>
        private int GrassAround((int X, int Y) at)
        {
            if (GrassAt(at) is { } own) return own;
            for (int distance = 1; distance <= GrassSearch; distance++)
            {
                var levels = Rectangle((at.X - distance, at.Y - distance), (at.X + distance, at.Y + distance))
                    .Select(GrassAt).OfType<int>().ToArray();
                if (levels.Length > 0) return (int)Math.Round(levels.Average());
            }
            return GrassLevels;
        }

        private int? GrassAt((int X, int Y) at)
        {
            if ((_map.TerrainAt(at.X, at.Y) & ~Terrain.Groundwater) != 0
                || _map.ImageAt(at.X, at.Y) is not { Archive: "Pharaoh_Terrain" } image) return null;
            return image.Index switch
            {
                >= Grass and < FullGrass      => (image.Index - Grass) % GrassLevels,
                >= FullGrass and <= LastGrass => GrassLevels,
                _                             => NoGrass,
            };
        }

        private void JoinRoads()
        {
            var near = _before.Keys.SelectMany(at => Sides.Select(side => (at.X + side.X, at.Y + side.Y)).Append(at))
                .Distinct().Where(IsPlainRoad).ToArray();
            foreach (var at in near)
            {
                int joined = 0;
                for (int side = 0; side < Sides.Length; side++)
                {
                    var (x, y) = (at.Item1 + Sides[side].X, at.Item2 + Sides[side].Y);
                    if (_map.Contains(x, y) && (_map.TerrainAt(x, y) & Terrain.Road) != 0) joined |= 1 << side;
                }
                SetImage(at, new GameImage("Pharaoh_Terrain", Roads[joined]));
            }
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
