using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>A mastaba, of bricks. Its first part has the door, and a single layer.</summary>
    public sealed class Mastaba : MonumentPlan
    {
        private const int NorthEnd = 207, SouthEnd = 205, Side = 296, Door = 310;

        /// <summary>Four by ten cells.</summary>
        public static readonly Mastaba Small = new(0, 18, BuildingCatalog.Monument, 2, 2, [], 0);
        /// <summary>Six by fourteen: the small one, with more parts on every side but the east.</summary>
        public static readonly Mastaba Medium = new(1, 19, BuildingCatalog.MediumMonument, 3, 3,
            [(0, 0), (2, 0), (4, 0), (0, 2), (0, 4), (0, 6), (0, 8), (0, 10), (0, 12), (2, 12), (4, 12)], 2);

        internal static new IEnumerable<Mastaba> All => [Small, Medium];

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

        public override string Archive => "mastaba";
        public override int Material => BuildingCatalog.Bricks;
        public override int Guild => BuildingCatalog.BricklayersGuild;

        public override int HeightOf(int part) => part == 0 ? 1 : Layers;

        /// <summary>The paved ground before the first bricks. The images of the border go clockwise from the north side.</summary>
        public GameImage Base(int x, int y, int random)
        {
            int last = Columns - 1, bottom = Rows - 1;
            bool isWest = x == 0, isEast = x == last, isNorth = y == 0, isSouth = y == bottom;
            int index = isNorth ? isWest ? 7 : isEast ? 1 : 0
                : isSouth ? isWest ? 5 : isEast ? 3 : 4
                : isEast ? 2 : isWest ? 6
                : InnerBase - FirstBase + random % BlankImages;
            return new GameImage(Archive, FirstBase + index);
        }

        /// <summary>The parts in the middle have two kinds of walls.</summary>
        public override GameImage BlocksOf(int part, int height, int random)
        {
            if (part == 0) return new(Archive, Door);
            int y = Parts[part].Y;
            return new(Archive, y == 0 ? NorthEnd + (height - 1) * ImagesPerLayer
                : y == Rows - PartSize ? SouthEnd + (height - 1) * ImagesPerLayer
                : Side + random % 2 * Layers + height - 1);
        }

        protected override IEnumerable<GameImage> OwnImages =>
            (from y in Enumerable.Range(0, Rows) from x in Enumerable.Range(0, Columns) from random in Enumerable.Range(0, BlankImages) select Base(x, y, random))
                .Concat(from part in Enumerable.Range(0, Parts.Count) from height in Enumerable.Range(1, HeightOf(part)) from random in Enumerable.Range(0, 2) select BlocksOf(part, height, random));
    }
}
