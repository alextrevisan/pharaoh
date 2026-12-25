using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// The shape and the images of a mastaba, made of square parts of two cells, each one a building. The numbers of
    /// the parts, and what they store, are those of the original.
    /// </summary>
    public sealed class Mastaba
    {
        public const int PartSize = 2, Layers = 6;

        private const string Archive = "mastaba";
        private const int StakeImage = 379, FirstBase = 359, InnerBase = 371, InnerBases = 8;
        private const int NorthEnd = 207, SouthEnd = 205, ImagesPerLayer = 8, Side = 296, Door = 310;
        private const int FirstDirt = 201, DirtImages = 8, EntryImage = 2438;

        /// <summary>Four by ten cells.</summary>
        public static readonly Mastaba Small = new(0, 18, BuildingCatalog.Monument, 2, 2, [], 0);
        /// <summary>Six by fourteen: the small one, with more parts on every side but the east.</summary>
        public static readonly Mastaba Medium = new(1, 19, BuildingCatalog.MediumMonument, 3, 3,
            [(0, 0), (2, 0), (4, 0), (0, 2), (0, 4), (0, 6), (0, 8), (0, 10), (0, 12), (2, 12), (4, 12)], 2);

        private static readonly Mastaba[] All = [Small, Medium];

        // Where the parts of the small one are, from the one with the door.
        private static IEnumerable<(int X, int Y)> Core =>
            [(0, 0), (-2, -4), (0, -4), (-2, -2), (0, -2), (-2, 0), (-2, 2), (0, 2), (-2, 4), (0, 4)];

        private Mastaba(int size, int number, int type, int points, int partsAcross, (int X, int Y)[] others, int entryColumn)
        {
            (Size, Number, Type, Points, EntryColumn) = (size, number, type, points, entryColumn);
            Columns = partsAcross * PartSize;
            Rows    = (partsAcross * 2 + 1) * PartSize;
            Handle  = (Columns - PartSize, partsAcross * PartSize);
            Parts   = Core.Select(part => (Handle.X + part.X, Handle.Y + part.Y)).Concat(others).ToArray();
        }

        /// <summary>Its number among the sizes, in saved games.</summary>
        public int Size { get; }
        /// <summary>Its number among the monuments a scenario asks for, and among their names.</summary>
        public int Number { get; }
        /// <summary>What the menus call it.</summary>
        public int Type { get; }
        /// <summary>What it is worth for the rating of the monuments.</summary>
        public int Points { get; }
        public int Columns { get; }
        public int Rows { get; }
        /// <summary>The way in is on the south side, this many cells from the west corner.</summary>
        public int EntryColumn { get; }

        /// <summary>The part with the door. The mouse holds the mastaba by it.</summary>
        public (int X, int Y) Handle { get; }

        /// <summary>North corners of the parts. The first one has the door, and a single layer.</summary>
        public IReadOnlyList<(int X, int Y)> Parts { get; }

        public static readonly GameImage Stake = new(Archive, StakeImage), Entry = new("Pharaoh_General", EntryImage);

        /// <summary>The mastaba with this number in the menus, or null.</summary>
        public static Mastaba? OfType(int type) => All.FirstOrDefault(each => each.Type == type);
        /// <summary>The mastaba a scenario asks for with this number, or null if it is another monument.</summary>
        public static Mastaba? Numbered(int number) => All.FirstOrDefault(each => each.Number == number);
        /// <summary>The mastaba a saved building is a part of, or null for the sizes that are not known.</summary>
        public static Mastaba? OfSize(int size) => size >= 0 && size < All.Length ? All[size] : null;

        public static int LayersOf(int part) => part == 0 ? 1 : Layers;
        public int Blocks => Parts.Select((_, part) => LayersOf(part)).Sum();

        /// <summary>The ground a peasant has worked on.</summary>
        public static GameImage Dirt(int random) => new("Pharaoh_Terrain", FirstDirt + random % DirtImages);

        /// <summary>The paved ground before the first bricks. The images of the border go clockwise from the north side.</summary>
        public GameImage Base(int x, int y, int random)
        {
            int last = Columns - 1, bottom = Rows - 1;
            bool isWest = x == 0, isEast = x == last, isNorth = y == 0, isSouth = y == bottom;
            int index = isNorth ? isWest ? 7 : isEast ? 1 : 0
                : isSouth ? isWest ? 5 : isEast ? 3 : 4
                : isEast ? 2 : isWest ? 6
                : InnerBase - FirstBase + random % InnerBases;
            return new GameImage(Archive, FirstBase + index);
        }

        /// <summary>A part with this many layers of bricks, from 1. Those in the middle have two kinds of walls.</summary>
        public GameImage Bricks(int part, int layers, int random)
        {
            if (part == 0) return new(Archive, Door);
            int y = Parts[part].Y;
            return new(Archive, y == 0 ? NorthEnd + (layers - 1) * ImagesPerLayer
                : y == Rows - PartSize ? SouthEnd + (layers - 1) * ImagesPerLayer
                : Side + random % 2 * Layers + layers - 1);
        }

        public bool IsCorner(int x, int y) => (x == 0 || x == Columns - 1) && (y == 0 || y == Rows - 1);

        public static IEnumerable<GameImage> Images =>
            Enumerable.Range(0, DirtImages).Select(Dirt)
                .Concat(from y in Enumerable.Range(0, Small.Rows) from x in Enumerable.Range(0, Small.Columns) from random in Enumerable.Range(0, InnerBases) select Small.Base(x, y, random))
                .Concat(from part in Enumerable.Range(0, Small.Parts.Count) from layer in Enumerable.Range(1, LayersOf(part)) from random in Enumerable.Range(0, 2) select Small.Bricks(part, layer, random))
                .Append(Stake).Append(Entry).Distinct();
    }
}
