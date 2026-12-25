using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>How the ground of a pyramid is prepared, with the numbers of the original.</summary>
    internal enum GroundStage : byte { Laying = 0, Finished = 1, Marked = 2, Staked = 3, Cleared = 4, Paved = 5, Trenched = 6, Flooded = 7, Drained = 8, Filled = 9, Smooth = 10, Tomb = 11 }

    /// <summary>A ramp the carpenters build: against which part, at which height, and which part next to it shares it.</summary>
    internal readonly record struct Ramp(int Part, int Height, int? Partner = null);

    /// <summary>
    /// What a ramp looks like: its image, its corner from that of the part, in pixels, and how many rows of cells in
    /// front of the part it covers.
    /// </summary>
    public readonly record struct RampImage(GameImage Image, int X, int Y, int Rows);

    /// <summary>
    /// A stepped pyramid, of plain stone: rings of parts around four in the middle, each ring one step higher than the
    /// one around it. The parts are numbered from the middle, and row by row in each ring.
    /// </summary>
    public sealed class SteppedPyramid : MonumentPlan
    {
        private const string File = "stepped_pyramid";
        private const int FirstType = 20183, TypesApart = 10000;
        private const int FirstNumber = 8, Entrance = 2, CenterParts = 4;
        private const int OuterBlocks = 192, InnerBlocks = 295, FirstTomb = 416;
        private const int FirstTrench = 380, FirstWater = 389, FirstFilled = 398, FirstSmooth = 407;
        private const int FirstInnerCorner = 8; // of the paving, after the eight of the border

        // The direction of a part, which orders its images and those of the ramps.
        internal const int NorthWest = 0, SouthWest = 1, SouthEast = 2, NorthEast = 3, West = 4, South = 5, East = 6, North = 7;

        private static readonly int[] TombImages = [2, 0, 1, 3];

        private static readonly Ramp[][] RampsBySize =
        [
            [new(13, 1), new(14, 2, 15), new(11, 3), new(9, 4, 7), new(6, 5), new(5, 6)],
            [new(31, 1), new(32, 2), new(33, 3), new(34, 4, 35), new(29, 5), new(27, 6), new(9, 7, 7), new(6, 8), new(5, 9), new(8, 10), new(10, 11, 12), new(13, 12)],
            [new(57, 1), new(58, 2), new(59, 3), new(60, 4), new(61, 5), new(62, 6), new(29, 7), new(27, 8), new(25, 9), new(23, 10, 21), new(20, 11), new(19, 12),
                new(5, 13, 4), new(8, 14), new(10, 15), new(13, 16), new(14, 17, 15), new(11, 18)],
        ];

        // The larger ones also have a temple by their side, which cannot be built yet.
        internal static new readonly SteppedPyramid[] All = [new(0, 3), new(1, 9), new(2, 20)];
        public static SteppedPyramid Medium => All[1];

        private readonly int _rings; // around the middle

        private SteppedPyramid(int size, int points)
        {
            _rings = size + 1;
            (Size, Number, Type, Points, EntryColumn) = (size, FirstNumber + size, FirstType + size * TypesApart, points, Entrance);
            Columns = Rows = (_rings + 1) * 2 * PartSize;
            Handle  = (_rings * PartSize, _rings * PartSize);
            Parts   = Enumerable.Range(0, _rings + 1).SelectMany(RingAt).ToArray();
        }

        private IEnumerable<(int X, int Y)> RingAt(int ring)
        {
            int first = (_rings - ring) * PartSize, last = (_rings + ring + 1) * PartSize;
            for (int y = first; y <= last; y += PartSize)
                for (int x = first; x <= last; x += PartSize)
                    if (x == first || x == last || y == first || y == last) yield return (x, y);
        }

        public override string Archive => File;
        public override int Material => BuildingCatalog.Stone;
        public override int Guild => BuildingCatalog.StonemasonsGuild;

        // From the middle, whose four parts are the ring zero.
        private int RingOf(int part)
        {
            var (x, y) = Parts[part];
            int From(int at) => at < Handle.X ? (Handle.X - at) / PartSize : (at - Handle.X) / PartSize - 1;
            return Math.Max(0, Math.Max(From(x), From(y)));
        }

        public override int HeightOf(int part) => (_rings - RingOf(part) + 1) * Layers;

        /// <summary>The side of its ring that the part is on.</summary>
        internal int DirectionOf(int part)
        {
            var (x, y) = Parts[part];
            int ring = RingOf(part), first = (_rings - ring) * PartSize, last = (_rings + ring + 1) * PartSize;
            return x == first ? y == first ? NorthWest : y == last ? SouthWest : West
                : x == last ? y == first ? NorthEast : y == last ? SouthEast : East
                : y == first ? North : South;
        }

        /// <summary>From the lowest.</summary>
        internal IReadOnlyList<Ramp> Ramps => RampsBySize[Size];

        /// <summary>The corner to the northeast. The trenches are dug from it, and drained toward it.</summary>
        internal int Pivot => Parts.ToList().IndexOf((Columns - PartSize, 0));

        public override GameImage BlocksOf(int part, int height, int random)
        {
            int layer = (height - 1) % Layers + 1;
            bool isInside = height <= HeightOf(part) - Layers; // the step above will hide it
            return new(Archive, isInside ? InnerBlocks + layer + (random & 1) * Layers : OuterBlocks + layer * ImagesPerLayer + DirectionOf(part));
        }

        /// <summary>The image is one of a part with blocks.</summary>
        internal static bool IsStep(GameImage image) => image is { Archive: File, Index: >= OuterBlocks + ImagesPerLayer and < OuterBlocks + (Layers + 1) * ImagesPerLayer or > InnerBlocks and <= InnerBlocks + 2 * Layers };

        internal static bool IsOverTomb(int part) => part < CenterParts;
        internal GameImage TombUnder(int part) => new(Archive, FirstTomb + TombImages[part]);

        /// <summary>The ground of a cell after a stage, or null if that stage leaves it as it was.</summary>
        internal GameImage? Ground(GroundStage stage, int x, int y, int random, Func<int, int, bool> isPaved) => stage switch
        {
            GroundStage.Cleared => Dirt(random),
            GroundStage.Paved   => new(Archive, FirstBase + Paving(x, y, random, isPaved)),
            GroundStage.Trenched or GroundStage.Drained => new(Archive, FirstTrench + PlaceOf(x, y)),
            GroundStage.Flooded => new(Archive, FirstWater + PlaceOf(x, y)),
            GroundStage.Filled  => new(Archive, FirstFilled + PlaceOf(x, y)),
            GroundStage.Smooth  => new(Archive, FirstSmooth + PlaceOf(x, y)),
            _                   => null,
        };

        private static int Paving(int x, int y, int random, Func<int, int, bool> isPaved)
        {
            bool north = isPaved(x, y - 1), east = isPaved(x + 1, y), south = isPaved(x, y + 1), west = isPaved(x - 1, y);
            if (!north) return !west ? 7 : !east ? 1 : 0;
            if (!south) return !west ? 5 : !east ? 3 : 4;
            if (!east) return 2;
            if (!west) return 6;
            return !isPaved(x + 1, y - 1) ? FirstInnerCorner
                : !isPaved(x + 1, y + 1) ? FirstInnerCorner + 1
                : !isPaved(x - 1, y + 1) ? FirstInnerCorner + 2
                : !isPaved(x - 1, y - 1) ? FirstInnerCorner + 3
                : InnerBase - FirstBase + random % BlankImages;
        }

        // The order of the images of the later stages: the corners, the sides and the rest.
        private int PlaceOf(int x, int y)
        {
            int last = Columns - 1;
            return x == 0 ? y == last ? 0 : y == 0 ? 1 : 4
                : x == last ? y == 0 ? 2 : y == last ? 3 : 6
                : y == 0 ? 5 : y == last ? 7 : 8;
        }

        // ---- The images of the ramps, and where they go. There is a pair of places for each direction, for the lower
        // and the higher half of a step, and each image has its own shift.

        private const int FirstRamp = 309, SideRamps = 3;
        private static readonly int[] RampsOfDirection = [0, 315, 319, 323, 0, FirstRamp, 312, 0];
        private static readonly (int X, int Y)[] RampPlaces =
            [(0, -42), (0, -57), (-49, -18), (13, -63), (0, 10), (0, -68), (51, -18), (-12, -62), (-22, -31), (11, -61), (-28, -5), (4, -66), (28, -6), (-4, -66)];
        private static readonly (int X, int Y)[] RampShifts =
            [(-16, 36), (-20, 18), (-16, 0), (3, 20), (-1, 2), (-5, -15), (-8, 10), (2, 6), (-8, 10), (-8, -10), (-47, 3), (-43, -15), (-15, 20), (-11, 2), (-24, 11), (-26, 7), (6, 11), (0, -10)];

        /// <summary>What saved games keep of a ramp: its first image and its place. Null on the sides that are out of sight.</summary>
        internal (GameImage First, int X, int Y)? RampAt(int part, int height)
        {
            int direction = DirectionOf(part);
            if (RampsOfDirection[direction] == 0) return null;
            var place = RampPlaces[direction * 2 + (height - 1) % Layers / SideRamps];
            return (new GameImage(Archive, RampsOfDirection[direction]), place.X, place.Y);
        }

        /// <summary>The ramp of a part at this height, or null if it is out of sight.</summary>
        internal RampImage? RampOf(int part, int height)
        {
            if (RampAt(part, height) is not var (first, x, y)) return null;
            bool isCorner = DirectionOf(part) < West;
            int index = first.Index + (isCorner ? (height % Layers) switch { 2 => 1, 4 => 2, 5 => 3, _ => 0 } : (height - 1) % SideRamps);
            var shift = RampShifts[index - FirstRamp];
            int rows = DirectionOf(part) == SouthEast ? 2 * PartSize : PartSize;
            return new RampImage(first with { Index = index }, x + shift.X, y + shift.Y, rows);
        }

        protected override IEnumerable<GameImage> OwnImages =>
            Enumerable.Range(FirstBase, InnerBase - FirstBase + BlankImages)
                .Concat(Enumerable.Range(FirstTrench, FirstTomb + CenterParts - FirstTrench))
                .Concat(Enumerable.Range(OuterBlocks + ImagesPerLayer, Layers * ImagesPerLayer))
                .Concat(Enumerable.Range(InnerBlocks + 1, 2 * Layers)).Select(index => new GameImage(Archive, index));
    }
}
