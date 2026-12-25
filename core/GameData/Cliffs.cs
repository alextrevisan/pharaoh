using System;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>The images of the cliffs, which go by the cliffs around each cell.</summary>
    public static class Cliffs
    {
        public const Terrain Kind = Terrain.Rock | Terrain.Cliff;
        // What a cell may have besides without being anything else than a cliff.
        private const Terrain Ignored = (Terrain)0x01002890;

        private const string Archive = "Expansion", Land = "Pharaoh_Terrain";
        private const int First = 740, Top = 48, Tops = 24;
        // What a cell with no wall that suits it shows.
        private const int Rocks = 549, RockLooks = 8;
        /// <summary>How high the top of a cliff stands, in layers of blocks: the ground of its cells is drawn up there.</summary>
        public const int Layers = 10;
        // The walls of one cell have three images, and those along a side six.
        private const int EastCorner = 0, WestCorner = 3, SouthCorner = 6, NorthCorner = 9, Notch = 12, Side = 24, Gap = 72;

        public static bool Has(CityMap map, int x, int y) => map.Contains(x, y) && (map.TerrainAt(x, y) & ~Ignored) == Kind;

        /// <param name="isCliff">Whether a cell counts as a cliff. Those out of the map never do.</param>
        public static GameImage ImageAt(CityMap map, int x, int y, Func<int, int, bool> isCliff)
        {
            bool north = Is(0, -1), northeast = Is(1, -1), east = Is(1, 0), southeast = Is(1, 1), south = Is(0, 1), southwest = Is(-1, 1), west = Is(-1, 0), northwest = Is(-1, -1);
            int random = map.RandomAt(x, y), small = random % 3, large = random % 6;
            int missing = new[] { north, northeast, east, southeast, south, southwest, west, northwest }.Count(each => !each);
            int? shape =
                missing == 0 ? Top + random % Tops
                : missing == 1 && !northeast ? Notch + small
                : missing == 1 && !northwest ? Notch + 3 + small
                : missing == 1 && !southwest ? Notch + 6 + small
                : missing == 1 && !southeast ? Notch + 9 + small
                : missing == 2 && !northwest && !southeast ? Gap + small
                : missing == 2 && !northeast && !southwest ? Gap + 3 + small
                : west && northwest && north && northeast && east ? Side + large
                : south && southwest && west && northwest && north ? Side + 6 + large
                : east && southeast && south && southwest && west ? Side + 12 + large
                : north && northeast && east && southeast && south ? Side + 18 + large
                : north && northeast && east ? EastCorner + small
                : west && northwest && north ? WestCorner + small
                : south && southwest && west ? SouthCorner + small
                : east && southeast && south ? NorthCorner + small
                : null;
            return shape is { } found ? new GameImage(Archive, First + found) : new GameImage(Land, Rocks + random % RockLooks);

            bool Is(int dx, int dy) => map.IsInside(x + dx, y + dy) && isCliff(x + dx, y + dy);
        }

        /// <summary>Whether this is the ground on the top.</summary>
        public static bool IsTop(GameImage image) => image.Archive == Archive && image.Index is >= First + Top and < First + Top + Tops;

        /// <summary>All of them.</summary>
        public static GameImage[] Images { get; } = Enumerable.Range(First, Gap + 6).Select(index => new GameImage(Archive, index))
            .Concat(Enumerable.Range(Rocks, RockLooks).Select(index => new GameImage(Land, index))).ToArray();
    }
}
