using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>How the trees look: the more fertile the ground, or the deeper in the woods, the taller they are. Those that were cut are stumps and shoots.</summary>
    internal static class Woods
    {
        private const int FirstTree = 1367, FirstCut = 1431, Looks = 8; // each kind has some images, chosen by the cell
        private const int BestLand = 100, LandStep = 34; // percentage of fertility
        private const int KindsPerLand = 2, FirstDeep = 6, Deep = 2, Deepest = 3;

        /// <summary>Of every kind, grown and cut.</summary>
        public static IEnumerable<GameImage> Images =>
            Enumerable.Range(FirstTree, (FirstDeep + Deepest - Deep + 1) * Looks).Concat(Enumerable.Range(FirstCut, (BestLand / LandStep + 1) * Looks))
                .Select(index => new GameImage("Pharaoh_Terrain", index));

        public static GameImage ImageFor(CityMap map, int land, (int X, int Y) at, bool isGrown)
        {
            int look  = map.RandomAt(at.X, at.Y) % Looks;
            int step  = Math.Min(land, BestLand) / LandStep;
            int depth = isGrown ? DepthOf(map, at) : 0;
            int kind  = !isGrown ? step : depth >= Deep ? FirstDeep + depth - Deep : step * KindsPerLand + depth;
            return new GameImage("Pharaoh_Terrain", (isGrown ? FirstTree : FirstCut) + kind * Looks + look);
        }

        /// <summary>The distance of the farthest ring of cells with nothing but trees and rocks.</summary>
        private static int DepthOf(CityMap map, (int X, int Y) at)
        {
            for (int reach = Deepest; reach > 0; reach--)
                if (Ring(at, reach).All(cell => !map.Contains(cell.X, cell.Y) || (map.TerrainAt(cell.X, cell.Y) & (Terrain.Tree | Terrain.Rock)) != 0)) return reach;
            return 0;
        }

        private static IEnumerable<(int X, int Y)> Ring((int X, int Y) at, int reach) =>
            from y in Enumerable.Range(-reach, 2 * reach + 1) from x in Enumerable.Range(-reach, 2 * reach + 1)
            where Math.Max(Math.Abs(x), Math.Abs(y)) == reach select (at.X + x, at.Y + y);
    }
}
