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
        public const int Sides = 4, MostDocks = 10, MostWarshipWharves = 6;
        private const string Archive = "Pharaoh_Terrain";
        // The first image of each kind. The other sides follow.
        private static readonly (int Type, int First)[] Kinds =
            [(BuildingCatalog.Dock, 846), (BuildingCatalog.FishingWharf, 826), (BuildingCatalog.Shipwright, 834),
                (BuildingCatalog.TransportWharf, 830), (BuildingCatalog.WarshipWharf, 838), (BuildingCatalog.Ferry, 822)];

        // The water must go on past both ends of the building.
        private static (int X, int Y)[] EndsOf(int side, int size) => side switch
        {
            0 => [(-1, 0), (size, 0)],
            1 => [(size - 1, -1), (size - 1, size)],
            2 => [(size, size - 1), (-1, size - 1)],
            _ => [(0, -1), (0, size)],
        };

        public static GameImage ImageOf(int type, int side) => new(Archive, Kinds.First(kind => kind.Type == type).First + side);
        public static IEnumerable<GameImage> Images => Kinds.SelectMany(kind => Enumerable.Range(kind.First, Sides)).Select(image => new GameImage(Archive, image));

        /// <summary>The building drawn with this image and the side of its water, or null if it is something else.</summary>
        public static (int Type, int Side)? Find(GameImage? image) => image is not { Archive: Archive } known ? null
            : Kinds.Where(kind => known.Index >= kind.First && known.Index < kind.First + Sides).Select(kind => ((int, int)?)(kind.Type, known.Index - kind.First)).FirstOrDefault();

        /// <summary>The side the building would have there, or null if that is not a straight shore.</summary>
        public static int? SideAt(CityMap map, int x, int y, int size)
        {
            for (int side = 0; side < Sides; side++)
                if (Cells(x, y, size).All(at => map.Contains(at.X, at.Y) && Fits(map.TerrainAt(at.X, at.Y), IsOnWater(at.X - x, at.Y - y, side, size)))
                    && EndsOf(side, size).All(end => map.Contains(x + end.X, y + end.Y) && (map.TerrainAt(x + end.X, y + end.Y) & Terrain.Water) != 0))
                    return side;
            return null;
        }

        private static bool Fits(Terrain terrain, bool isOnWater) => isOnWater
            ? (terrain & Terrain.Water) != 0
            : (terrain & (Terrain.Water | Terrain.Floodplain)) == 0;

        public static bool IsOnWater(int column, int row, int side, int size) =>
            side switch { 0 => row == 0, 1 => column == size - 1, 2 => row == size - 1, _ => column == 0 };

        private static IEnumerable<(int X, int Y)> Cells(int x, int y, int size) => Enumerable.Range(0, size * size).Select(i => (x + i % size, y + i / size));

        /// <summary>Where a ship stops at the building: the first cell beside it that ships can get into. Null if there is none.</summary>
        public static (int X, int Y)? BerthOf(CityMap map, int x, int y, int size) =>
            Paths.Around(x, y, size).Where(((int X, int Y) at) => map.CanSail(at.X, at.Y)).Select(at => ((int X, int Y)?)at).FirstOrDefault();

        /// <summary>Where other ships wait in front of the dock, some cells away from it.</summary>
        public static (int X, int Y) QueueOf(int x, int y, int side, int away, int size) => side switch
        {
            0 => (x + 1, y - 1 - away),
            1 => (x + size + away, y + 1),
            2 => (x + 1, y + size + away),
            _ => (x - 1 - away, y + 1),
        };

        /// <summary>
        /// The water that comes back when what was on it goes away. It looks like the closest one with land on the same sides.
        /// </summary>
        public static CityCell WaterAt(CityMap map, (int X, int Y) at)
        {
            int land    = LandAround(map, at.X, at.Y);
            var terrain = map.TerrainAt(at.X, at.Y) & ~(Terrain.Building | Terrain.Road | Terrain.OpenSite);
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
