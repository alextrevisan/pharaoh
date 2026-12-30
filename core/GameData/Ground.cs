using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// Images of empty ground. Where there is water under it, grass in 11 levels with 3 variations each, and full grass. Elsewhere,
    /// sand of two kinds, in pieces of up to 4x4 cells.
    /// </summary>
    internal static class Ground
    {
        private const string Archive = "Pharaoh_Terrain";
        private const int Grass = 217, GrassVariations = 3, GrassLevels = 12, FullLevel = GrassLevels - 1, LastGrass = 320;
        // Full grass: beside something else, with nothing around, and with nothing but full grass around.
        private const int CutGrass = 253, DeepGrass = 265, OpenGrass = 277, FullVariations = 12;
        private const int Shoulder = 1133, Shoulders = 14; // grass that ends at once, in dry places
        // Meadows, by how fertile they are and how much water there is. The images start at the least of both.
        private const int Meadow = 1455, PoorMeadow = 1507, DryMeadow = 1491, FullMeadow = 1499, MeadowVariations = 8, MostFertile = 2;
        private const int SandOfEven = 321, SandOfOdd = 491, SandImages = 58;
        private const int NoGrass = -1;
        private const int GrassSearch = 8, GrassReach = 5;
        private const int WaterOfFullGrass = 96, ShoulderFlag = 0x80;

        /// <summary>What does not stop anything from being built on a cell.</summary>
        internal const Terrain Free = Terrain.Groundwater | Terrain.Meadow | Terrain.Watered;
        /// <summary>What stays in the ground whatever is built on it.</summary>
        internal const Terrain Kept = Free | Terrain.Floodplain;

        // What may be under a cell that is still empty.
        private const Terrain Under = Terrain.Groundwater | Terrain.Meadow | Terrain.Watered | Terrain.OpenSite | (Terrain)0x2000;

        // The pieces of sand, from the largest: how wide, where their images start, and how many like it there are.
        private static readonly (int Size, int First, int Count)[] Pieces = [(4, 42, 1), (3, 24, 2), (2, 8, 4)];
        private const int SandMargin = 3;

        private static readonly (int X, int Y)[] Around = [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];

        public static IEnumerable<GameImage> Images =>
            Enumerable.Range(Grass, OpenGrass + FullVariations - Grass)
                .Concat(Enumerable.Range(Shoulder, Shoulders)).Concat(Enumerable.Range(Meadow, PoorMeadow + MeadowVariations - Meadow))
                .Concat(Enumerable.Range(SandOfEven, SandImages)).Concat(Enumerable.Range(SandOfOdd, SandImages))
                .Select(index => new GameImage(Archive, index));

        /// <summary>The ground a cell shows when what was on it goes away.</summary>
        public static GameImage For(CityMap map, (int X, int Y) at)
        {
            if (PlainEdge.GroundAt(map, at) is { } edge) return edge;
            int random = map.RandomAt(at.X, at.Y), water = map.GroundwaterAt(at.X, at.Y);
            if ((map.TerrainAt(at.X, at.Y) & Terrain.Meadow) != 0 && map.KnowsGroundwater) return MeadowOf(map.FertilityAt(at.X, at.Y), Math.Min(water, 100), random);
            if (water >= ShoulderFlag) return new GameImage(Archive, Shoulder + Math.Min(water - ShoulderFlag, Shoulders - 1));

            int level = water > 0 ? Math.Min(water * GrassLevels / WaterOfFullGrass, FullLevel) : GrassAround(map, at);
            return new GameImage(Archive, level switch
            {
                NoGrass     => Sand(random) + (random & 7),
                < FullLevel => Grass + GrassLevels * (random % GrassVariations) + level,
                _           => FullGrassAt(map, at) + random % FullVariations,
            });
        }

        /// <summary>
        /// The ground around cells that changed: grass looks different beside something else. Those that were cleared also get new sand.
        /// </summary>
        public static IReadOnlyDictionary<(int X, int Y), GameImage> Lay(CityMap map, IReadOnlyCollection<(int X, int Y)> changed, bool isCleared)
        {
            var ground = new Dictionary<(int X, int Y), GameImage>();
            foreach (var at in Near(map, changed, GrassReach))
                if (IsEmpty(map, at) && (map.TerrainAt(at.X, at.Y) & Terrain.Groundwater) != 0 && (map.TerrainAt(at.X, at.Y) & Terrain.Meadow) == 0
                    && !IsBesideFloodplain(map, at)) ground[at] = For(map, at);
            foreach (var at in Near(map, changed, 1))
                if (IsEmpty(map, at) && (map.TerrainAt(at.X, at.Y) & Terrain.Meadow) != 0 && map.KnowsGroundwater) ground[at] = For(map, at);
            if (!isCleared) return ground;

            var bare = changed.Where(at => map.Contains(at.X, at.Y) && IsEmpty(map, at) && (map.TerrainAt(at.X, at.Y) & (Terrain.Groundwater | Terrain.Meadow)) == 0).ToHashSet();
            var left = bare.OrderBy(at => at.Y).ThenBy(at => at.X).ToArray();
            foreach (var at in left.Where(at => map.RandomAt(at.X, at.Y) < 0x10)) Put(at, 1, 0);
            foreach (var at in left.Where(bare.Contains))
            {
                int random = map.RandomAt(at.X, at.Y);
                var (size, first, count) = Pieces.FirstOrDefault(piece => Fits(at, piece.Size));
                if (size == 0) Put(at, 1, random & 7);
                else Put(at, size, first + random % count * size * size);
            }
            return ground;

            bool Fits((int X, int Y) at, int size) => Square(at, size).All(cell => bare.Contains(cell) && Cells.Sides.All(side =>
                map.Contains(cell.X + side.X * SandMargin, cell.Y + side.Y * SandMargin)));

            void Put((int X, int Y) at, int size, int image)
            {
                int random = map.RandomAt(at.X, at.Y);
                if (size == 1) image = random & 7;
                foreach (var cell in Square(at, size))
                {
                    ground[cell] = new GameImage(Archive, Sand(random) + image++);
                    bare.Remove(cell);
                }
            }
        }

        private static IEnumerable<(int X, int Y)> Square((int X, int Y) at, int size) =>
            Enumerable.Range(0, size * size).Select(i => (at.X + i % size, at.Y + i / size));

        private static IEnumerable<(int X, int Y)> Near(CityMap map, IEnumerable<(int X, int Y)> cells, int reach) =>
            cells.SelectMany(at => Square((at.X - reach, at.Y - reach), 2 * reach + 1)).Distinct().Where(at => map.Contains(at.X, at.Y));

        private static int Sand(int random) => (random & 1) == 0 ? SandOfEven : SandOfOdd;

        // The open site of a monument keeps its own ground.
        private static bool IsEmpty(CityMap map, (int X, int Y) at) => HasNothing(map, at) && (map.TerrainAt(at.X, at.Y) & Terrain.OpenSite) == 0;
        private static bool HasNothing(CityMap map, (int X, int Y) at) => (map.TerrainAt(at.X, at.Y) & ~Under) == 0;

        private static bool IsBesideFloodplain(CityMap map, (int X, int Y) at) => NeighborsOf(map, at).Any(next => (map.TerrainAt(next.X, next.Y) & Terrain.Floodplain) != 0);

        private static IEnumerable<(int X, int Y)> NeighborsOf(CityMap map, (int X, int Y) at) =>
            Around.Select(side => (X: at.X + side.X, Y: at.Y + side.Y)).Where(next => map.Contains(next.X, next.Y));

        private static bool IsAlone(CityMap map, (int X, int Y) at) => Around.All(side => map.Contains(at.X + side.X, at.Y + side.Y) && HasNothing(map, (at.X + side.X, at.Y + side.Y)));

        private static GameImage MeadowOf(int fertility, int water, int random)
        {
            int soil = Math.Max(0, fertility - 1) * 3 / 99, level = Math.Max(0, water - 1) * GrassLevels / WaterOfFullGrass, any = random % MeadowVariations;
            return new GameImage(Archive, (soil, level) switch
            {
                (0, 0)                   => PoorMeadow + any,
                (MostFertile, 0)         => DryMeadow + any,
                (MostFertile, FullLevel) => FullMeadow + any,
                _                        => Meadow + soil * GrassLevels + level,
            });
        }

        private static int FullGrassAt(CityMap map, (int X, int Y) at) =>
            !IsAlone(map, at) ? CutGrass
            : NeighborsOf(map, at).All(next => map.GroundwaterAt(next.X, next.Y) * GrassLevels / WaterOfFullGrass == FullLevel
                && (map.TerrainAt(next.X, next.Y) & Terrain.Meadow) == 0 && IsAlone(map, next)) ? DeepGrass
            : OpenGrass;

        /// <summary>
        /// How much grass the cell should have, by the average of the nearest empty ones, where the file does not tell it.
        /// Far from any empty ground, full grass.
        /// </summary>
        private static int GrassAround(CityMap map, (int X, int Y) at)
        {
            if (GrassAt(map, at) is { } own) return own;
            if (map.KnowsGroundwater && (map.TerrainAt(at.X, at.Y) & Terrain.Groundwater) == 0) return NoGrass;
            for (int distance = 1; distance <= GrassSearch; distance++)
            {
                var levels = (from y in Enumerable.Range(at.Y - distance, 2 * distance + 1)
                    from x in Enumerable.Range(at.X - distance, 2 * distance + 1)
                    where map.Contains(x, y)
                    select GrassAt(map, (x, y))).OfType<int>().ToArray();
                if (levels.Length > 0) return (int)Math.Round(levels.Average());
            }
            return FullLevel;
        }

        private static int? GrassAt(CityMap map, (int X, int Y) at)
        {
            if ((map.TerrainAt(at.X, at.Y) & ~(Terrain.Groundwater | Terrain.Watered)) != 0
                || map.ImageAt(at.X, at.Y) is not { Archive: Archive } image) return null;
            return image.Index switch
            {
                >= Grass and < CutGrass      => (image.Index - Grass) % GrassLevels,
                >= CutGrass and <= LastGrass => FullLevel,
                _                            => NoGrass,
            };
        }
    }
}
