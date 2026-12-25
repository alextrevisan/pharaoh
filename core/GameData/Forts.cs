using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>The forts of the three kinds of company. All look the same, with a ground for the soldiers beside them.</summary>
    public static class Forts
    {
        /// <summary>What the player chooses to build.</summary>
        public const int Charioteers = 40, Archers = 44, Infantry = 45;
        /// <summary>What there is on the map, whatever the company.</summary>
        public const int Fort = 57, Ground = 54;
        /// <summary>A city has no more than these.</summary>
        public const int Most = 6;

        public const int Size = 3, GroundSize = 4;
        /// <summary>From the north corner of the fort to that of the ground.</summary>
        internal static readonly (int X, int Y) ToGround = (3, -1);

        internal static readonly GameImage Image = new("Pharaoh_General", 1314), GroundImage = new("Pharaoh_General", 1315);

        public static bool Has(int type) => type is Charioteers or Archers or Infantry;

        /// <summary>The fort first, and then the ground, from the north corner of the fort.</summary>
        internal static IEnumerable<(int X, int Y)> Cells =>
            Square((0, 0), Size).Concat(Square(ToGround, GroundSize));

        /// <summary>The north corner of the fort that the cell belongs to, or null.</summary>
        internal static (int X, int Y)? Find(CityMap map, int x, int y)
        {
            if (!map.Contains(x, y) || map.ImageAt(x, y) is not { } image || image != Image && image != GroundImage) return null;
            var cell = map.CellAt(x, y);
            var (left, top) = (x - cell.PieceX, y - cell.PieceY);
            return image == Image ? (left, top) : (left - ToGround.X, top - ToGround.Y);
        }

        private static IEnumerable<(int X, int Y)> Square((int X, int Y) north, int size) =>
            Enumerable.Range(0, size * size).Select(i => (north.X + i % size, north.Y + i / size));
    }
}
