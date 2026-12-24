using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// Gardens and plazas. They are part of the ground and not buildings, and those that are together are drawn as larger
    /// ones where they fit.
    /// </summary>
    internal static class Beautification
    {
        public const int FirstGarden = 1086, FirstPlaza = 2430;

        private const string Archive = "Pharaoh_General";
        // From the first image: a cell alone, in four kinds, and then the larger ones.
        private const int Singles = 4, LargeGarden = 7, Gardens = 8, LargePlaza = 6, Plazas = 8;
        private const int LargeSize = 3;

        public static IEnumerable<GameImage> Images =>
            Enumerable.Range(FirstGarden, Gardens).Concat(Enumerable.Range(FirstPlaza, Plazas)).Select(index => new GameImage(Archive, index));

        public static bool IsPlaza(GameImage? image) => image is { Archive: Archive, Index: >= FirstPlaza and < FirstPlaza + Plazas };

        /// <summary>What each garden of the map looks like.</summary>
        public static IEnumerable<((int X, int Y) At, GameImage Image, byte Edge)> DrawGardens(CityMap map) =>
            Draw(map, (x, y) => (map.TerrainAt(x, y) & (Terrain.Garden | Terrain.Building)) == Terrain.Garden, FirstGarden, (x, y) =>
                (map.RandomAt(x, y) % 4) switch
                {
                    0 or 1 => 6,
                    2      => 5,
                    _      => 4,
                }, (x, y) => y % 2 * 2 + x % 2, hasLarge: true);

        /// <summary>What each plaza of the map looks like.</summary>
        public static IEnumerable<((int X, int Y) At, GameImage Image, byte Edge)> DrawPlazas(CityMap map) =>
            Draw(map, (x, y) => IsPlaza(map.ImageAt(x, y)), FirstPlaza, (x, y) => LargePlaza + map.RandomAt(x, y) % 2,
                (x, y) => (x % 2 + y % 2) switch
                {
                    0 => 0,
                    1 => 2,
                    _ => 1,
                }, hasLarge: false);

        private static IEnumerable<((int X, int Y) At, GameImage Image, byte Edge)> Draw(CityMap map, Func<int, int, bool> has, int first,
            Func<int, int, int> medium, Func<int, int, int> single, bool hasLarge)
        {
            var left = new HashSet<(int X, int Y)>();
            var all  = new List<(int X, int Y)>();
            for (int y = 0; y < map.Size; y++)
                for (int x = 0; x < map.Size; x++)
                    if (map.Contains(x, y) && has(x, y))
                    {
                        left.Add((x, y));
                        all.Add((x, y));
                    }

            foreach (var (x, y) in all)
            {
                if (!left.Contains((x, y))) continue;
                int size = hasLarge && Fits(LargeSize) ? LargeSize : Fits(2) ? 2 : 1;
                var image = new GameImage(Archive, first + size switch
                {
                    LargeSize => LargeGarden,
                    2         => medium(x, y),
                    _         => single(x, y),
                });
                for (int i = 0; i < size * size; i++)
                {
                    var (column, row) = (i % size, i / size);
                    left.Remove((x + column, y + row));
                    yield return ((x + column, y + row), image, size == 1 ? CityMap.SingleCell : CityMap.EdgeOf(column, row, size));
                }

                bool Fits(int side) => Enumerable.Range(0, side * side).All(i => left.Contains((x + i % side, y + i / side)));
            }
        }
    }
}
