using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// The walls of the city. They are part of the ground, and not buildings: each cell is drawn according to which of
    /// its neighbors are walls too.
    /// </summary>
    internal static class Walls
    {
        public const Terrain Ground = Terrain.Wall | Terrain.Brick;

        private const string Archive = "Pharaoh_General";
        private const int First = 2341, LastShape = 2368, Last = 2371;

        // For each arrangement, the image. The neighbors go clockwise from the north: 1 if there is no wall, 0 if there is,
        // and a dot where it does not matter. The first one that fits counts.
        private static readonly (string Neighbors, int Image)[] Shapes =
        [
            ("1.1.1.1.", 26), ("1.1.1.0.", 15), ("0.1.1.1.", 16), ("1.0.1.1.", 5), ("1.1.0.1.", 10), ("1.0.1.0.", 1),
            ("0.1.0.1.", 4), ("1.1.000.", 10), ("0.1.1.00", 12), ("000.1.1.", 5), ("1.000.1.", 7), ("1.1.010.", 10),
            ("0.1.1.01", 12), ("010.1.1.", 5), ("1.010.1.", 22), ("1.00000.", 3), ("0.1.0000", 4), ("000.1.00", 1),
            ("00000.1.", 2), ("1.01000.", 22), ("0.1.0100", 4), ("000.1.01", 1), ("01000.1.", 24), ("1.00010.", 25),
            ("0.1.0001", 4), ("010.1.00", 1), ("00010.1.", 22), ("1.01010.", 22), ("0.1.0101", 4), ("010.1.01", 1),
            ("01010.1.", 22), ("01010101", 22), ("01010100", 22), ("00010101", 22), ("01000101", 23), ("01010001", 22),
            ("01000100", 17), ("00010001", 18), ("01010000", 22), ("00010100", 22), ("00000101", 19), ("01000001", 21),
            ("01000000", 21), ("00010000", 22), ("00000100", 19), ("00000001", 20), ("00000000", 0),
        ];

        // Clockwise from the north.
        private static readonly (int X, int Y)[] Around = [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];

        /// <summary>A wall with nobody around it.</summary>
        public static readonly GameImage Alone = new(Archive, First + Shapes[0].Image);

        public static IEnumerable<GameImage> Images => Enumerable.Range(First, Last - First + 1).Select(index => new GameImage(Archive, index));

        public static bool Has(CityMap map, int x, int y) =>
            map.Contains(x, y) && (map.TerrainAt(x, y) & (Terrain.Wall | Terrain.Building)) == Terrain.Wall;

        public static bool Is(GameImage image) => image is { Archive: Archive, Index: >= First and < LastShape };

        /// <param name="turn">How many quarters to the right the view is turned.</param>
        public static GameImage ImageFor(CityMap map, (int X, int Y) at, int turn = 0)
        {
            var isWall = Around.Select((_, i) => Around[(i + 2 * turn) % Around.Length]).Select(side => Is(map, at.X + side.X, at.Y + side.Y, Terrain.Wall)).ToArray();
            return new GameImage(Archive, First + Shapes.First(shape => shape.Neighbors.Select((c, i) => c == '.' || c == '0' == isWall[i]).All(fits => fits)).Image);
        }

        /// <summary>The walls that are beside these cells, or in them.</summary>
        public static IEnumerable<(int X, int Y)> Beside(CityMap map, IEnumerable<(int X, int Y)> cells) =>
            cells.SelectMany(at => Around.Select(side => (X: at.X + side.X, Y: at.Y + side.Y)).Append(at)).Distinct().Where(at => Has(map, at.X, at.Y));

        /// <summary>The walls in these cells and beside them that are not drawn as they should.</summary>
        public static IEnumerable<((int X, int Y) At, GameImage Image)> Outdated(CityMap map, IEnumerable<(int X, int Y)> cells) =>
            Beside(map, cells).Select(at => (at, ImageFor(map, at))).Where(each => map.ImageAt(each.at.X, each.at.Y) != each.Item2);

        /// <summary>Guards can stand there: in towers and gatehouses, and over the walls that are two cells thick.</summary>
        public static bool IsWalkable(CityMap map, int x, int y) => Is(map, x, y, Terrain.Gate)
            || Is(map, x, y, Terrain.Wall) && Is(map, x + 1, y, Any) && Is(map, x, y + 1, Any) && Is(map, x + 1, y + 1, Any);

        private const Terrain Any = Terrain.Wall | Terrain.Gate;

        /// <summary>There is a wall touching the square, even if only at a corner.</summary>
        public static bool IsBeside(CityMap map, int x, int y, int size) =>
            Enumerable.Range(0, (size + 2) * (size + 2)).Any(i => Is(map, x - 1 + i % (size + 2), y - 1 + i / (size + 2), Terrain.Wall));

        /// <summary>The mouse draws strips of walls no more than two cells thick.</summary>
        public static (int X, int Y) EndOf((int X, int Y) from, (int X, int Y) to) => Math.Abs(to.X - from.X) > Math.Abs(to.Y - from.Y)
            ? (to.X, Math.Clamp(to.Y, from.Y - 1, from.Y + 1)) : (Math.Clamp(to.X, from.X - 1, from.X + 1), to.Y);

        private static bool Is(CityMap map, int x, int y, Terrain what) => map.Contains(x, y) && (map.TerrainAt(x, y) & what) != 0;
    }
}
