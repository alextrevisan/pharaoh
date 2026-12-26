using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// The greatest place of worship, and there is only one in a city: three halls in a row with a paved yard around them.
    /// An oracle may be added to the hall in the middle, and an altar to the last one.
    /// </summary>
    public static class TempleComplex
    {
        /// <summary>What is added to a complex, by the number each one has among the buildings.</summary>
        public const int Altar = 211, Oracle = 212;
        /// <summary>The same in the record of the complex, which has the sum of them.</summary>
        internal const byte HasAltar = 1, HasOracle = 2;

        internal const int Halls = 3, HallSize = 3, Length = 13, Width = 7;
        /// <summary>The side of a complex that goes to the south, and not to the east.</summary>
        internal const int Standing = 6;
        // The yard begins this far to the side of the first hall.
        private const int Margin = 2;

        private const int FirstHall = 200, HallStep = 6, WithOracle = 218, WithAltar = 220, FirstOfYard = 222, Turn = 3;

        // The images of the yard, from its first one. The first row is on the north, or on the west if the complex goes to the south.
        private static readonly string[] Lying =
        [
            "eebeebeeacdcd",
            "aabaabaaaannn",
            ".........ammm",
            ".........bbbb",
            ".........ajjj",
            "aabaabaaaaiii",
            "ggbggbggacdcd",
        ];
        private static readonly string[] Upright =
        [
            "hhbhhbhhacdcd",
            "aabaabaaaakkk",
            ".........alll",
            ".........bbbb",
            ".........aooo",
            "aabaabaaaappp",
            "ffbffbffacdcd",
        ];

        public static bool Has(int type) => type is >= BuildingCatalog.FirstComplex and < BuildingCatalog.FirstComplex + BuildingCatalog.Gods;
        public static bool IsUpgrade(int type) => type is Altar or Oracle;

        internal static IEnumerable<GameImage> Images => GameImage.Complexes.SelectMany(file => Enumerable.Range(FirstHall, 38).Select(index => new GameImage(file, index)));

        internal static (int X, int Y) HallAt(int hall, bool isStanding) => isStanding ? (0, hall * HallSize) : (hall * HallSize, 0);

        /// <summary>The cells of all of it, from the north corner of the first hall.</summary>
        internal static IEnumerable<(int X, int Y)> CellsOf(bool isStanding) =>
            from row in Enumerable.Range(-Margin, Width)
            from column in Enumerable.Range(0, Length)
            select isStanding ? (row, column) : (column, row);

        /// <summary>The cells that touch a side of it, from the north corner of the first hall.</summary>
        internal static IEnumerable<(int X, int Y)> AroundOf((int X, int Y) hall, bool isStanding)
        {
            var (x, y)       = isStanding ? (hall.X - Margin, hall.Y) : (hall.X, hall.Y - Margin);
            var (wide, tall) = isStanding ? (Width, Length) : (Length, Width);
            return Enumerable.Range(x, wide).Select(column => (column, y - 1)).Concat(Enumerable.Range(y, tall).Select(row => (x + wide, row)))
                .Concat(Enumerable.Range(x, wide).Reverse().Select(column => (column, y + tall))).Concat(Enumerable.Range(y, tall).Reverse().Select(row => (x - 1, row)));
        }

        /// <summary>The first hall answers for the others, which have no workers nor priests.</summary>
        internal static bool IsAnotherHall(Simulation.Building building) => Has(building.Type) && building.Previous != 0;

        /// <summary>What is around the halls, with the image of each cell.</summary>
        internal static IEnumerable<(int X, int Y, GameImage Image)> YardOf(int god, bool isStanding)
        {
            var yard = isStanding ? Upright : Lying;
            for (int row = 0; row < Width; row++)
                for (int column = 0; column < Length; column++)
                    if (yard[row][column] is not '.' and var look)
                        yield return isStanding ? (row - Margin, column, At(god, look)) : (column, row - Margin, At(god, look));
        }

        private static GameImage At(int god, char look) => new(GameImage.Complexes[god], FirstOfYard + look - 'a');

        internal static GameImage HallOf(int god, int hall, bool isStanding, int upgrades) => new(GameImage.Complexes[god],
            hall == Halls - 1 && (upgrades & HasAltar) != 0 ? WithAltar + (isStanding ? 1 : 0)
            : hall == 1 && (upgrades & HasOracle) != 0 ? WithOracle + (isStanding ? 1 : 0)
            : FirstHall + hall * HallStep + (isStanding ? Turn : 0));

        /// <summary>The hall that an upgrade goes to.</summary>
        internal static int HallFor(int upgrade) => upgrade == Altar ? Halls - 1 : 1;
        internal static byte FlagOf(int upgrade) => upgrade == Altar ? HasAltar : HasOracle;

        /// <summary>The complex that has something in the cell: the corner of its first hall, whose it is and how it lies.</summary>
        internal static (int X, int Y, int God, bool IsStanding)? Find(CityMap map, int x, int y)
        {
            if (!IsPart(map, x, y)) return null;
            foreach (bool isStanding in new[] { false, true })
                foreach (var cell in CellsOf(isStanding))
                {
                    var (west, north) = (x - cell.X, y - cell.Y);
                    if (IsPart(map, west, north) && map.CellAt(west, north) is { PieceX: 0, PieceY: 0 } && map.ImageAt(west, north) is { } image && image.Index == FirstHall + (isStanding ? Turn : 0))
                        return (west, north, Array.IndexOf(GameImage.Complexes, image.Archive), isStanding);
                }
            return null;
        }

        private static bool IsPart(CityMap map, int x, int y) => map.Contains(x, y) && (map.TerrainAt(x, y) & Terrain.Building) != 0
            && map.ImageAt(x, y) is { } image && GameImage.Complexes.Contains(image.Archive);

        /// <summary>What was added to the complex, by the look of its halls.</summary>
        internal static byte UpgradesOf(CityMap map, (int X, int Y, int God, bool IsStanding) complex)
        {
            byte upgrades = 0;
            foreach (int upgrade in new[] { Altar, Oracle })
            {
                var (x, y) = HallAt(HallFor(upgrade), complex.IsStanding);
                if (map.ImageAt(complex.X + x, complex.Y + y) == HallOf(complex.God, HallFor(upgrade), complex.IsStanding, FlagOf(upgrade))) upgrades |= FlagOf(upgrade);
            }
            return upgrades;
        }
    }
}
