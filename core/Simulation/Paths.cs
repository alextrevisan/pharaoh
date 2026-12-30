using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;

namespace Pharaoh.Core.Simulation
{
    /// <summary>How someone gets over the river where there are ferries: not at all, in the boat of a landing at work, or in a boat of their own.</summary>
    internal enum Crossing { None, Ferry, OwnBoat }

    /// <summary>Walking paths across the map, on or off the roads.</summary>
    internal static class Paths
    {
        // Trees and dunes are not among them: everybody walks through the woods and over the sand.
        private const Terrain Obstacles = Terrain.Rock | Terrain.Water | Terrain.Building | Terrain.Wall;

        /// <summary>Maximum distance, in cells, between a plot and a road.</summary>
        public const int RoadReach = 2;

        /// <summary>The eight directions in the original's order, clockwise from north.</summary>
        public static readonly (int X, int Y)[] Directions =
            [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];

        public static bool CanWalk(CityMap map, int x, int y, bool onRoads = false, Crossing by = Crossing.None)
        {
            if (!map.Contains(x, y)) return false;
            if (map.IsFerryLane(x, y)) return by == Crossing.OwnBoat || by == Crossing.Ferry && map.OpenLanes.Contains((x, y));
            if (by != Crossing.None && map.IsLanding(x, y)) return true;
            var terrain = map.TerrainAt(x, y);
            return (terrain & Terrain.Road) != 0 || !onRoads && ((terrain & Obstacles) == 0 || (terrain & Obstacles) == Terrain.Building && map.ImageAt(x, y) == Forts.GroundImage);
        }

        /// <summary>
        /// Distance from each cell to <paramref name="from"/>, which counts as 1, walking only sideways. Zero where it
        /// cannot be reached.
        /// </summary>
        public static int[,] DistancesFrom(CityMap map, (int X, int Y) from, bool onRoads = false, Crossing by = Crossing.None) =>
            DistancesFrom(map, from, (x, y) => CanWalk(map, x, y, onRoads, by));

        /// <summary>The same through the cells that whoever walks can pass, no farther than some cell if it is given.</summary>
        public static int[,] DistancesFrom(CityMap map, (int X, int Y) from, Func<int, int, bool> canPass, (int X, int Y)? until = null)
        {
            var distances = new int[map.Size, map.Size];
            if (!map.Contains(from.X, from.Y)) return distances;

            distances[from.X, from.Y] = 1;
            var queue = new Queue<(int X, int Y)>([from]);
            while (queue.TryDequeue(out var at) && at != until)
                for (int side = 0; side < Directions.Length; side += 2)
                {
                    var (x, y) = (at.X + Directions[side].X, at.Y + Directions[side].Y);
                    if (!map.Contains(x, y) || distances[x, y] != 0 || !canPass(x, y)) continue;
                    distances[x, y] = distances[at.X, at.Y] + 1;
                    queue.Enqueue((x, y));
                }
            return distances;
        }

        /// <summary>The first of the cells that one gets to walking only sideways, besides where it starts, or null.</summary>
        public static (int X, int Y)? FirstOf(CityMap map, (int X, int Y) from, IReadOnlyCollection<(int X, int Y)> cells, Crossing by = Crossing.None)
        {
            if (cells.Count == 0 || !map.Contains(from.X, from.Y)) return null;
            var seen = new bool[map.Size, map.Size];
            seen[from.X, from.Y] = true;
            var queue = new Queue<(int X, int Y)>([from]);
            while (queue.TryDequeue(out var at))
                for (int side = 0; side < Directions.Length; side += 2)
                {
                    var (x, y) = (at.X + Directions[side].X, at.Y + Directions[side].Y);
                    if (!map.Contains(x, y) || seen[x, y] || !CanWalk(map, x, y, by: by)) continue;
                    if (cells.Contains((x, y))) return (x, y);
                    seen[x, y] = true;
                    queue.Enqueue((x, y));
                }
            return null;
        }

        /// <summary>
        /// Directions of the path to <paramref name="to"/>, or null if there is none. As in the original, it is
        /// retraced from the end to the start, always through the neighbor closest to the start, so it goes straight
        /// before cutting diagonally.
        /// </summary>
        public static byte[]? Find(CityMap map, (int X, int Y) from, (int X, int Y) to, bool onRoads = false, Crossing by = Crossing.None) =>
            Find(map, from, to, (x, y) => CanWalk(map, x, y, onRoads, by));

        public static byte[]? Find(CityMap map, (int X, int Y) from, (int X, int Y) to, Func<int, int, bool> canPass)
        {
            return Retrace(map, DistancesFrom(map, from, canPass, until: to), from, to);
        }

        /// <summary>The same, when some cells take longer to pass than others. The cost of a cell is at least 1, or null if it cannot be passed.</summary>
        public static byte[]? FindCheapest(CityMap map, (int X, int Y) from, (int X, int Y) to, Func<int, int, int?> costOf)
        {
            if (!map.Contains(from.X, from.Y)) return null;
            var distances = new int[map.Size, map.Size];
            var queue     = new PriorityQueue<(int X, int Y), int>([(from, 1)]);
            distances[from.X, from.Y] = 1;
            while (queue.TryDequeue(out var at, out _) && at != to)
                for (int side = 0; side < Directions.Length; side += 2)
                {
                    var (x, y) = (at.X + Directions[side].X, at.Y + Directions[side].Y);
                    if (!map.Contains(x, y) || distances[x, y] != 0 || costOf(x, y) is not { } cost) continue;
                    distances[x, y] = distances[at.X, at.Y] + cost;
                    queue.Enqueue((x, y), distances[x, y]);
                }
            return Retrace(map, distances, from, to);
        }

        private static byte[]? Retrace(CityMap map, int[,] distances, (int X, int Y) from, (int X, int Y) to)
        {
            if (!map.Contains(to.X, to.Y) || distances[to.X, to.Y] == 0) return null;

            var path = new List<byte>();
            for (var at = to; at != from;)
            {
                int best = Enumerable.Range(0, Directions.Length).MinBy(direction =>
                {
                    var (x, y) = (at.X + Directions[direction].X, at.Y + Directions[direction].Y);
                    return map.Contains(x, y) && distances[x, y] > 0 ? distances[x, y] : int.MaxValue;
                });
                at = (at.X + Directions[best].X, at.Y + Directions[best].Y);
                path.Add((byte)((best + 4) % Directions.Length)); // the walker takes the opposite step
            }
            path.Reverse();
            return path.ToArray();
        }

        /// <summary>Ships need water in the cell and all around it.</summary>
        public static bool CanSail(this CityMap map, int x, int y) => map.Contains(x, y) && (map.TerrainAt(x, y) & (Terrain.Water | Terrain.Unmapped)) == Terrain.Water && !Bridges.StopsShips(map.BridgeAt(x, y))
            && Directions.All(side => !map.Contains(x + side.X, y + side.Y) || (map.TerrainAt(x + side.X, y + side.Y) & Terrain.Water) != 0);

        /// <summary>The cells that touch a side of the building, clockwise from its north corner.</summary>
        public static IEnumerable<(int X, int Y)> Around(int x, int y, int size) => Enumerable.Range(0, size).Select(i => (X: x + i, Y: y - 1))
            .Concat(Enumerable.Range(0, size).Select(i => (x + size, y + i)))
            .Concat(Enumerable.Range(0, size).Select(i => (x + size - 1 - i, y + size)))
            .Concat(Enumerable.Range(0, size).Select(i => (x - 1, y + size - 1 - i)));

        /// <summary>The first road touching a side of the building, clockwise from its north corner, or null. Roadblocks do not count.</summary>
        public static (int X, int Y)? RoadBeside(CityMap map, int x, int y, int size) => RoadBeside(map, x, y, size, new int[map.Size, map.Size]);

        /// <summary>The same, preferring what is in the largest network of roads, so that a loose piece does not cut the building off.</summary>
        public static (int X, int Y)? RoadBeside(CityMap map, int x, int y, int size, int[,] networks) => RoadAlong(map, Around(x, y, size), networks);

        /// <summary>The road that is in the largest network, among the cells around something.</summary>
        public static (int X, int Y)? RoadAlong(CityMap map, IEnumerable<(int X, int Y)> around, int[,] networks) =>
            around.Where(at => CanWalk(map, at.X, at.Y, onRoads: true) && !map.IsRoadblock(at.X, at.Y) && (map.TerrainAt(at.X, at.Y) & Terrain.Water) == 0)
                .OrderByDescending(at => networks[at.X, at.Y]).FirstOrNull();

        /// <summary>For each road, how many cells can be reached from it by road, itself included. Zero for everything else.</summary>
        public static int[,] RoadNetworks(CityMap map)
        {
            var sizes = new int[map.Size, map.Size];
            for (int row = 0; row < map.Size; row++)
                for (int column = 0; column < map.Size; column++)
                {
                    if (sizes[column, row] != 0 || !CanWalk(map, column, row, onRoads: true)) continue;
                    var network = new List<(int X, int Y)> { (column, row) };
                    sizes[column, row] = 1;
                    for (int next = 0; next < network.Count; next++)
                        for (int side = 0; side < Directions.Length; side += 2)
                        {
                            var (x, y) = (network[next].X + Directions[side].X, network[next].Y + Directions[side].Y);
                            if (!CanWalk(map, x, y, onRoads: true) || sizes[x, y] != 0) continue;
                            sizes[x, y] = 1;
                            network.Add((x, y));
                        }
                    foreach (var (x, y) in network) sizes[x, y] = network.Count;
                }
            return sizes;
        }

        /// <summary>The road closest to a house, or null if there is none within reach.</summary>
        public static (int X, int Y)? RoadNear(CityMap map, int x, int y, int size) =>
            ClosestRoad(map, x, y, size, RoadReach);

        /// <summary>There is a road in a straight line of up to 2 cells. It is enough for a shrine, where nobody works.</summary>
        public static bool HasRoadInLine(CityMap map, (int X, int Y) from)
        {
            return Enumerable.Range(1, 2).Any(far => IsRoad(0, -far) || IsRoad(far, 0) || IsRoad(0, far) || IsRoad(-far, 0));

            bool IsRoad(int right, int down) =>
                map.Contains(from.X + right, from.Y + down) && (map.TerrainAt(from.X + right, from.Y + down) & Terrain.Road) != 0;
        }

        public static (int X, int Y)? ClosestRoad(CityMap map, int x, int y, int size, int most)
        {
            for (int reach = 1; reach <= most; reach++)
                for (int row = y - reach; row < y + size + reach; row++)
                    for (int column = x - reach; column < x + size + reach; column++)
                        if (map.Contains(column, row) && (map.TerrainAt(column, row) & (Terrain.Road | Terrain.Water)) == Terrain.Road) return (column, row);
            return null;
        }
    }
}
