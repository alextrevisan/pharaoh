using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.Simulation;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// The water between two ferry landings that face each other. While people may cross, the map keeps it as a road over
    /// the water, with nothing to be seen.
    /// </summary>
    internal static class FerryLanes
    {
        public const int LandingSize = 2;
        private const int FarthestBank = 40, WidestTurn = 5;

        /// <summary>From one berth to the other, always sideways, or null if there is no way. It keeps a cell away from everything else.</summary>
        public static (int X, int Y)[]? Find(CityMap map, (int X, int Y) from, (int X, int Y) to)
        {
            var distances = Paths.DistancesFrom(map, from, CanPass);
            if (distances[to.X, to.Y] == 0) return null;

            var lane = new List<(int X, int Y)> { to };
            int back = -1;
            while (lane[^1] != from)
            {
                // Among equals the last one wins, as in the original.
                var at = lane[^1];
                int best = -1, least = distances[at.X, at.Y];
                for (int side = 0; side < Paths.Directions.Length; side += 2)
                {
                    if (side == back) continue;
                    var (x, y) = (at.X + Paths.Directions[side].X, at.Y + Paths.Directions[side].Y);
                    if (map.Contains(x, y) && distances[x, y] is > 0 and var distance && distance <= least) (best, least) = (side, distance);
                }
                if (best < 0) return null;
                lane.Add((at.X + Paths.Directions[best].X, at.Y + Paths.Directions[best].Y));
                back = (best + 4) % Paths.Directions.Length;
            }
            return lane.ToArray();

            bool CanPass(int x, int y)
            {
                if ((x, y) == from || (x, y) == to) return true;
                if (!map.CanSail(x, y) || IsRoad(x, y)) return false;
                foreach (var side in Paths.Directions)
                {
                    var near = (X: x + side.X, Y: y + side.Y);
                    if (IsRoad(near.X, near.Y)) return false;
                    if (near == from || near == to) return true;
                    if (!map.CanSail(near.X, near.Y)) return false;
                }
                return true;
            }

            bool IsRoad(int x, int y) => map.Contains(x, y) && (map.TerrainAt(x, y) & Terrain.Road) != 0;
        }

        /// <summary>The same between two landings.</summary>
        public static (int X, int Y)[]? Between(CityMap map, (int X, int Y) one, (int X, int Y) other) =>
            Shore.BerthOf(map, one.X, one.Y, LandingSize) is { } from && Shore.BerthOf(map, other.X, other.Y, LandingSize) is { } to ? Find(map, from, to) : null;

        public static void Close(CityMap map)
        {
            map.OpenLanes.Clear();
            for (int y = 0; y < map.Size; y++)
                for (int x = 0; x < map.Size; x++)
                    if (map.IsFerryLane(x, y)) map.SetCell(x, y, map.CellAt(x, y) with { Terrain = map.TerrainAt(x, y) & ~Terrain.Road });
        }

        /// <summary>Lets people cross: everybody, or only those who come to live in the city or leave it.</summary>
        public static void Open(CityMap map, IEnumerable<(int X, int Y)> lane, bool toEverybody)
        {
            foreach (var at in lane)
            {
                map.SetCell(at.X, at.Y, map.CellAt(at.X, at.Y) with { Terrain = map.TerrainAt(at.X, at.Y) | Terrain.Road, Bridge = 0 });
                if (toEverybody) map.OpenLanes.Add(at);
            }
        }

        /// <summary>
        /// Where the other landing of this one might be: in front of it, more to the sides the farther away it is, and
        /// turned to it.
        /// </summary>
        public static IEnumerable<(int X, int Y)> Opposite(CityMap map, (int X, int Y) landing, int side)
        {
            var ahead = Paths.Directions[side * 2];
            int depth = 2 * ReachOf(map, landing, ahead);
            for (int away = 0; away <= depth; away++)
                for (int turn = -Math.Min(away, WidestTurn); turn <= Math.Min(away, WidestTurn); turn++)
                {
                    var at = (X: landing.X + ahead.X * away + ahead.Y * turn, Y: landing.Y + ahead.Y * away + ahead.X * turn);
                    if (map.Contains(at.X, at.Y) && Shore.SideAt(map, at.X, at.Y, LandingSize) == (side + 2) % Shore.Sides) yield return at;
                }
        }

        // Trees and bridges in the way shorten it.
        private static int ReachOf(CityMap map, (int X, int Y) landing, (int X, int Y) ahead)
        {
            for (int away = 2; away <= FarthestBank; away++)
            {
                var (x, y) = (landing.X + ahead.X * away, landing.Y + ahead.Y * away);
                if (!map.Contains(x, y)) break;
                var terrain = map.TerrainAt(x, y);
                if ((terrain & Terrain.Tree) != 0 || map.BridgeAt(x + ahead.X, y + ahead.Y) != 0) return away;
                if ((terrain & Terrain.Water) == 0) break;
            }
            return FarthestBank;
        }
    }
}
