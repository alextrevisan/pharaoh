using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// The shape and the images of a small mastaba: ten square parts of two cells, each one a building. The numbers of
    /// the parts, and what they store, are those of the original.
    /// </summary>
    public static class Mastaba
    {
        public const int Columns = 4, Rows = 10, PartSize = 2, Layers = 6;
        /// <summary>Number of a small mastaba among the monuments a scenario asks for.</summary>
        public const int Small = 18;

        private const string Archive = "mastaba";
        private const int StakeImage = 379, FirstBase = 359, InnerBase = 371, InnerBases = 8;
        private const int NorthEnd = 207, SouthEnd = 205, ImagesPerLayer = 8, Side = 296, Door = 310;
        private const int FirstDirt = 2747, DirtImages = 8, EntryImage = 2438;

        /// <summary>The part with the door. The mouse holds the mastaba by it.</summary>
        public static readonly (int X, int Y) Handle = (2, 4);

        /// <summary>North corners of the parts. The first one has the door, and a single layer.</summary>
        public static readonly IReadOnlyList<(int X, int Y)> Parts =
            [Handle, (0, 0), (2, 0), (0, 2), (2, 2), (0, 4), (0, 6), (2, 6), (0, 8), (2, 8)];

        public static readonly GameImage Stake = new(Archive, StakeImage), Entry = new("Pharaoh_General", EntryImage);

        public static int LayersOf(int part) => part == 0 ? 1 : Layers;
        public static int Blocks => Parts.Select((_, part) => LayersOf(part)).Sum();

        /// <summary>The ground a peasant has worked on.</summary>
        public static GameImage Dirt(int random) => new("Pharaoh_General", FirstDirt + random % DirtImages);

        /// <summary>The paved ground before the first bricks. The images of the border go clockwise from the north side.</summary>
        public static GameImage Base(int x, int y, int random)
        {
            const int last = Columns - 1, bottom = Rows - 1;
            int index = (x, y) switch
            {
                (0, 0)         => 7,
                (last, 0)      => 1,
                (last, bottom) => 3,
                (0, bottom)    => 5,
                (_, 0)         => 0,
                (last, _)      => 2,
                (_, bottom)    => 4,
                (0, _)         => 6,
                _              => InnerBase - FirstBase + random % InnerBases,
            };
            return new GameImage(Archive, FirstBase + index);
        }

        /// <summary>A part with this many layers of bricks, from 1.</summary>
        public static GameImage Bricks(int part, int layers) => new(Archive, part switch
        {
            0      => Door,
            1 or 2 => NorthEnd + (layers - 1) * ImagesPerLayer,
            8 or 9 => SouthEnd + (layers - 1) * ImagesPerLayer,
            _      => Side + layers - 1,
        });

        public static bool IsCorner(int x, int y) => x is 0 or Columns - 1 && y is 0 or Rows - 1;

        public static IEnumerable<GameImage> Images =>
            Enumerable.Range(0, DirtImages).Select(Dirt)
                .Concat(from y in Enumerable.Range(0, Rows) from x in Enumerable.Range(0, Columns) from random in Enumerable.Range(0, InnerBases) select Base(x, y, random))
                .Concat(from part in Enumerable.Range(0, Parts.Count) from layer in Enumerable.Range(1, LayersOf(part)) select Bricks(part, layer))
                .Append(Stake).Append(Entry).Distinct();
    }
}
