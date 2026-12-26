using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// The grass that touches the floodplain, even by a corner. Nothing goes there but the roads that cross it straight ahead,
    /// where the edge is straight, and with no other road beside them on it.
    /// </summary>
    internal static class PlainEdge
    {
        private const string Archive = "Pharaoh_Terrain";
        private const int FirstGrass = 916, GrassImages = 12, FirstRoad = 952, Corners = 8;

        // Clockwise from the north. The odd ones are the corners.
        private static readonly (int X, int Y)[] Around = [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];

        public static IEnumerable<GameImage> Images =>
            Enumerable.Range(FirstGrass, GrassImages).Concat(Enumerable.Range(FirstRoad, 4)).Select(index => new GameImage(Archive, index));

        public static bool IsRoad(GameImage? image) => image is { Archive: Archive, Index: >= FirstRoad and < FirstRoad + 4 };

        public static bool Has(CityMap map, (int X, int Y) at) => map.Contains(at.X, at.Y)
            && (map.TerrainAt(at.X, at.Y) & (Terrain.Floodplain | Terrain.Water)) == 0 && Around.Any(side => IsPlain(map, at, side));

        /// <summary>The ground of an edge, or null if it is not one.</summary>
        public static GameImage? GroundAt(CityMap map, (int X, int Y) at)
        {
            if (!Has(map, at)) return null;
            var sides = SidesOf(map, at);
            int corner = Enumerable.Range(0, 4).FirstOrDefault(i => IsPlain(map, at, Around[2 * i + 1]));
            // The first of two sides that follow each other, or the only one.
            int first = sides.Where(side => !sides.Contains((side + 3) % 4)).DefaultIfEmpty(0).First();
            return new GameImage(Archive, FirstGrass + (sides.Length == 0 ? Corners + corner : 2 * first + (sides.Contains((first + 1) % 4) ? 1 : 0)));
        }

        /// <summary>The road over an edge, or null where there cannot be one.</summary>
        public static GameImage? RoadAt(CityMap map, (int X, int Y) at) =>
            StraightAt(map, at) is { } side && !HasRoadAlong(map, at, side) ? new GameImage(Archive, FirstRoad + side) : null;

        /// <summary>Whether a road may go from a cell to the next one, as far as the edges are concerned.</summary>
        public static bool CanStep(CityMap map, (int X, int Y) from, (int X, int Y) to)
        {
            bool isVertical = from.X == to.X;
            return Allows(from) && Allows(to);

            bool Allows((int X, int Y) at) => (map.TerrainAt(at.X, at.Y) & Terrain.Road) != 0 || !Has(map, at) || StraightAt(map, at) is { } side && side % 2 == 0 == isVertical;
        }

        /// <summary>On which side the floodplain is: north, east, south or west. Null if it is not only one of them.</summary>
        private static int? StraightAt(CityMap map, (int X, int Y) at) => Has(map, at) && SidesOf(map, at) is [var side] ? side : null;

        private static bool HasRoadAlong(CityMap map, (int X, int Y) at, int side)
        {
            var (x, y) = side % 2 == 0 ? (1, 0) : (0, 1);
            return new[] { (X: at.X + x, Y: at.Y + y), (X: at.X - x, Y: at.Y - y) }.Any(next => map.Contains(next.X, next.Y) && (map.TerrainAt(next.X, next.Y) & Terrain.Road) != 0);
        }

        private static int[] SidesOf(CityMap map, (int X, int Y) at) => Enumerable.Range(0, 4).Where(i => IsPlain(map, at, Around[2 * i])).ToArray();

        private static bool IsPlain(CityMap map, (int X, int Y) at, (int X, int Y) side) =>
            map.Contains(at.X + side.X, at.Y + side.Y) && (map.TerrainAt(at.X + side.X, at.Y + side.Y) & Terrain.Floodplain) != 0;
    }
}
