using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.Simulation;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// What is built half on land and half on the water. The side is the one with the water: north, east, south or west,
    /// from 0. The water under it stays in the terrain.
    /// </summary>
    internal static class Shore
    {
        public const int Size = 3, Sides = 4, MostDocks = 10;
        private const string Archive = "Pharaoh_Terrain";
        private const int FirstDock = 846;

        // The water must go on past both ends of the building.
        private static readonly (int X, int Y)[][] Ends =
            [[(-1, 0), (Size, 0)], [(Size - 1, -1), (Size - 1, Size)], [(Size, Size - 1), (-1, Size - 1)], [(0, -1), (0, Size)]];

        public static GameImage DockOn(int side) => new(Archive, FirstDock + side);
        public static IEnumerable<GameImage> Images => Enumerable.Range(0, Sides).Select(DockOn);

        /// <summary>The side of the water of the dock drawn with this image, or null if it is something else.</summary>
        public static int? SideOf(GameImage? image) =>
            image is { Archive: Archive, Index: >= FirstDock and < FirstDock + Sides } dock ? dock.Index - FirstDock : null;

        /// <summary>The side the building would have there, or null if that is not a straight shore.</summary>
        public static int? SideAt(CityMap map, int x, int y)
        {
            for (int side = 0; side < Sides; side++)
                if (Cells(x, y).All(at => map.Contains(at.X, at.Y) && Fits(map.TerrainAt(at.X, at.Y), IsOnWater(at.X - x, at.Y - y, side)))
                    && Ends[side].All(end => map.Contains(x + end.X, y + end.Y) && (map.TerrainAt(x + end.X, y + end.Y) & Terrain.Water) != 0))
                    return side;
            return null;
        }

        private static bool Fits(Terrain terrain, bool isOnWater) => isOnWater
            ? (terrain & Terrain.Water) != 0
            : (terrain & (Terrain.Water | Terrain.Floodplain)) == 0;

        public static bool IsOnWater(int column, int row, int side) =>
            side switch { 0 => row == 0, 1 => column == Size - 1, 2 => row == Size - 1, _ => column == 0 };

        private static IEnumerable<(int X, int Y)> Cells(int x, int y) => Enumerable.Range(0, Size * Size).Select(i => (x + i % Size, y + i / Size));

        /// <summary>Where a ship stops at the dock: the first cell beside it that ships can get into. Null if there is none.</summary>
        public static (int X, int Y)? BerthOf(CityMap map, int x, int y) =>
            Paths.Around(x, y, Size).Where(((int X, int Y) at) => map.CanSail(at.X, at.Y)).Select(at => ((int X, int Y)?)at).FirstOrDefault();

        /// <summary>Where other ships wait in front of the dock, some cells away from it.</summary>
        public static (int X, int Y) QueueOf(int x, int y, int side, int away) => side switch
        {
            0 => (x + 1, y - 1 - away),
            1 => (x + Size + away, y + 1),
            2 => (x + 1, y + Size + away),
            _ => (x - 1 - away, y + 1),
        };

        /// <summary>
        /// The water that comes back when what was on it goes away. It looks like the closest one with land on the same sides.
        /// </summary>
        public static CityCell WaterAt(CityMap map, (int X, int Y) at)
        {
            int land    = LandAround(map, at.X, at.Y);
            var terrain = map.TerrainAt(at.X, at.Y) & ~(Terrain.Building | Terrain.Road);
            var like    = (from y in Enumerable.Range(0, map.Size)
                from x in Enumerable.Range(0, map.Size)
                where map.IsInside(x, y) && (map.TerrainAt(x, y) & (Terrain.Water | Terrain.Building | Terrain.Road | Terrain.Floodplain)) == Terrain.Water
                    && map.CellAt(x, y).Edge == CityMap.SingleCell && LandAround(map, x, y) == land
                orderby Math.Max(Math.Abs(x - at.X), Math.Abs(y - at.Y))
                select ((int X, int Y)?)(x, y)).FirstOrDefault();
            return new CityCell(like is { } same ? map.CellAt(same.X, same.Y).Image : map.CellAt(at.X, at.Y).Image, CityMap.SingleCell, terrain);
        }

        private static int LandAround(CityMap map, int x, int y)
        {
            int land = 0;
            for (int i = 0; i < Paths.Directions.Length; i++)
            {
                var (column, row) = (x + Paths.Directions[i].X, y + Paths.Directions[i].Y);
                if (map.Contains(column, row) && (map.TerrainAt(column, row) & Terrain.Water) == 0) land |= 1 << i;
            }
            return land;
        }
    }
}
