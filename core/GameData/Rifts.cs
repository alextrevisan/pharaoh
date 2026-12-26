using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>The crack that an earthquake leaves on the ground. It is like rock: nobody crosses it or builds on it.</summary>
    internal static class Rifts
    {
        private const string Archive = "Pharaoh_Terrain";
        private const int First = 459, Last = First + 29;

        // The first image and how many there are, by the sides where the crack goes on: north 1, east 2, south 4 and west 8.
        private static readonly (int Shape, int Kinds)[] Shapes =
            [(24, 1), (16, 2), (20, 2), (8, 2), (18, 2), (0, 4), (10, 2), (25, 1), (22, 2), (14, 2), (4, 4), (28, 1), (12, 2), (27, 1), (26, 1), (29, 1)];

        // North, east, south, west.
        private static readonly (int X, int Y)[] Sides = [(0, -1), (1, 0), (0, 1), (-1, 0)];

        private const Terrain Solid = Terrain.Rock | Terrain.Water | (Terrain)0x200;

        public static IEnumerable<GameImage> Images => Enumerable.Range(First, Last - First + 1).Select(index => new GameImage(Archive, index));

        public static bool Has(CityMap map, (int X, int Y) at) =>
            map.Contains(at.X, at.Y) && (map.TerrainAt(at.X, at.Y) & Terrain.Rock) != 0 && map.ImageAt(at.X, at.Y) is { Archive: Archive, Index: >= First and <= Last };

        public static bool CanOpen(CityMap map, (int X, int Y) at) => map.Contains(at.X, at.Y) && (map.TerrainAt(at.X, at.Y) & Solid) == 0;

        /// <summary>The ground there as part of the crack.</summary>
        public static CityCell Open(CityMap map, (int X, int Y) at)
        {
            int joined = Enumerable.Range(0, Sides.Length).Where(side => Has(map, (at.X + Sides[side].X, at.Y + Sides[side].Y))).Sum(side => 1 << side);
            var (shape, kinds) = Shapes[joined];
            return new CityCell(map.NumberOf(new GameImage(Archive, First + shape + map.RandomAt(at.X, at.Y) % kinds)), CityMap.SingleCell, Terrain.Rock);
        }

        /// <summary>The cells beside it, whose images may change.</summary>
        public static IEnumerable<(int X, int Y)> Beside(CityMap map, (int X, int Y) at) =>
            Sides.Select(side => (X: at.X + side.X, Y: at.Y + side.Y)).Where(next => Has(map, next));
    }
}
