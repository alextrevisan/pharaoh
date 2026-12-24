using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>Walking paths across the map, on or off the roads.</summary>
    internal static class Paths
    {
        private const Terrain Obstacles = Terrain.Tree | Terrain.Rock | Terrain.Water | Terrain.Building | Terrain.Dune;

        /// <summary>The eight directions in the original's order, clockwise from north.</summary>
        public static readonly (int X, int Y)[] Directions =
            [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];

        public static bool CanWalk(CityMap map, int x, int y)
        {
            if (!map.Contains(x, y)) return false;
            var terrain = map.TerrainAt(x, y);
            return (terrain & Terrain.Road) != 0 || (terrain & Obstacles) == 0;
        }

        /// <summary>
        /// Distance from each cell to <paramref name="from"/>, which counts as 1, walking only sideways. Zero where it
        /// cannot be reached.
        /// </summary>
        public static int[,] DistancesFrom(CityMap map, (int X, int Y) from)
        {
            var distances = new int[map.Size, map.Size];
            if (!map.Contains(from.X, from.Y)) return distances;

            distances[from.X, from.Y] = 1;
            var queue = new Queue<(int X, int Y)>([from]);
            while (queue.TryDequeue(out var at))
                for (int side = 0; side < Directions.Length; side += 2)
                {
                    var (x, y) = (at.X + Directions[side].X, at.Y + Directions[side].Y);
                    if (!CanWalk(map, x, y) || distances[x, y] != 0) continue;
                    distances[x, y] = distances[at.X, at.Y] + 1;
                    queue.Enqueue((x, y));
                }
            return distances;
        }

        /// <summary>
        /// Directions of the path to <paramref name="to"/>, or null if there is none. As in the original, it is
        /// retraced from the end to the start, always through the neighbor closest to the start, so it goes straight
        /// before cutting diagonally.
        /// </summary>
        public static byte[]? Find(CityMap map, (int X, int Y) from, (int X, int Y) to)
        {
            var distances = DistancesFrom(map, from);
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

        /// <summary>The road closest to a building, or null if there is none within reach.</summary>
        public static (int X, int Y)? RoadNear(CityMap map, int x, int y, int size)
        {
            for (int reach = 1; reach <= Construction.RoadReach; reach++)
                for (int row = y - reach; row < y + size + reach; row++)
                    for (int column = x - reach; column < x + size + reach; column++)
                        if (map.Contains(column, row) && (map.TerrainAt(column, row) & Terrain.Road) != 0) return (column, row);
            return null;
        }
    }
}
