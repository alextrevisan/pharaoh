using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>Images of empty ground: grass in 11 levels, with 3 variations each, full grass and sand.</summary>
    internal static class Ground
    {
        private const string Archive = "Pharaoh_Terrain";
        private const int Grass = 217, GrassLevels = 12, FullGrass = 253, LastGrass = 320;
        private const int NoGrass = -1;
        private const int GrassSearch = 8;

        public static IEnumerable<GameImage> Images =>
            Enumerable.Range(Grass, FullGrass - Grass)
                .Concat(Enumerable.Range(FullGrass + 12, 12))
                .Concat(Enumerable.Range(0, 8).Select(Sand))
                .Select(index => new GameImage(Archive, index));

        /// <summary>The ground a cell shows when what was on it goes away.</summary>
        public static GameImage For(CityMap map, (int X, int Y) at)
        {
            int random = map.RandomAt(at.X, at.Y);
            int level  = GrassAround(map, at);
            return new GameImage(Archive, level switch
            {
                NoGrass       => Sand(random & 7),
                < GrassLevels => Grass + GrassLevels * (random % 3) + level,
                _             => FullGrass + 12 + random % 12,
            });
        }

        private static int Sand(int random) => ((random & 1) == 0 ? 321 : 491) + random;

        /// <summary>
        /// How much grass the cell should have, by the average of the nearest empty ones. Only standalone maps
        /// store that level, so it comes from the images. Far from any empty ground, full grass.
        /// </summary>
        private static int GrassAround(CityMap map, (int X, int Y) at)
        {
            if (GrassAt(map, at) is { } own) return own;
            for (int distance = 1; distance <= GrassSearch; distance++)
            {
                var levels = (from y in Enumerable.Range(at.Y - distance, 2 * distance + 1)
                    from x in Enumerable.Range(at.X - distance, 2 * distance + 1)
                    where map.Contains(x, y)
                    select GrassAt(map, (x, y))).OfType<int>().ToArray();
                if (levels.Length > 0) return (int)Math.Round(levels.Average());
            }
            return GrassLevels;
        }

        private static int? GrassAt(CityMap map, (int X, int Y) at)
        {
            if ((map.TerrainAt(at.X, at.Y) & ~(Terrain.Groundwater | Terrain.Watered)) != 0
                || map.ImageAt(at.X, at.Y) is not { Archive: Archive } image) return null;
            return image.Index switch
            {
                >= Grass and < FullGrass      => (image.Index - Grass) % GrassLevels,
                >= FullGrass and <= LastGrass => GrassLevels,
                _                             => NoGrass,
            };
        }
    }
}
