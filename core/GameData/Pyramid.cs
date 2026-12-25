using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>How the ground of a pyramid is prepared, with the numbers of the original.</summary>
    internal enum GroundStage : byte { Laying = 0, Finished = 1, Marked = 2, Staked = 3, Cleared = 4, Paved = 5, Trenched = 6, Flooded = 7, Drained = 8, Filled = 9, Smooth = 10, Tomb = 11 }

    /// <summary>With the numbers of the original.</summary>
    internal enum PyramidKind { Bent = 1, Mudbrick = 2, Stepped = 3, Smooth = 4 }

    /// <summary>A ramp the carpenters build: against which part, at which height, and which part next to it shares it.</summary>
    internal readonly record struct Ramp(int Part, int Height, int? Partner = null);

    /// <summary>
    /// What a ramp looks like: its image, its corner from that of the part, in pixels, and how many rows of cells in
    /// front of the part it covers.
    /// </summary>
    public readonly record struct RampImage(GameImage Image, int X, int Y, int Rows);

    /// <summary>
    /// A pyramid: rings of parts around four in the middle, each ring one step higher than the one around it. The parts
    /// are numbered from the middle, and row by row in each ring. A stepped one is of plain stone, and the others have a
    /// last step of limestone in each part, which is smoothed in the end.
    /// </summary>
    public sealed class Pyramid : MonumentPlan
    {
        private const int Entrance = 2, CenterParts = 4, FirstWithCauseway = 3;
        // The smoothed sides come right after the blocks, and the pyramids that bend have other blocks for the flatter part.
        private const int OuterBlocks = 192, InnerBlocks = 295, FirstTomb = 416, FlatBlocks = 303, FlatLayers = Layers / 2;
        private const int WithoutFlatBlocks = -32; // where the ground is in the only file that leaves no place for them
        private const int FirstTrench = 380, FirstWater = 389, FirstFilled = 398, FirstSmooth = 407, FirstTemple = 420;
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
            [new(91, 1), new(92, 2), new(93, 3), new(94, 4), new(95, 5), new(96, 6), new(62, 7, 63), new(55, 8), new(53, 9), new(51, 10), new(49, 11), new(47, 12),
                new(20, 13), new(19, 14), new(18, 15), new(17, 16, 16), new(22, 17), new(24, 18), new(10, 19, 12), new(13, 20), new(14, 21), new(11, 22), new(9, 23, 7), new(6, 24)],
            [new(133, 1), new(134, 2), new(135, 3), new(136, 4), new(137, 5), new(138, 6), new(96, 7), new(97, 8), new(98, 9), new(89, 10), new(87, 11), new(85, 12),
                new(51, 13), new(49, 14), new(47, 15), new(45, 16, 43), new(42, 17), new(41, 18), new(19, 19), new(18, 20), new(17, 21), new(22, 22), new(24, 23), new(26, 24),
                new(13, 25), new(14, 26, 15), new(11, 27), new(9, 28, 7), new(6, 29), new(5, 30)],
        ];

        // The two larger ones of each kind but the bent also have a causeway.
        internal static new readonly Pyramid[] All =
        [
            new(PyramidKind.Bent, 0, 1, 4, 50183), new(PyramidKind.Bent, 1, 2, 10, 60183),
            new(PyramidKind.Mudbrick, 0, 3, 4, 70183), new(PyramidKind.Mudbrick, 1, 4, 12, 80183), new(PyramidKind.Mudbrick, 2, 5, 26, 90183), new(PyramidKind.Mudbrick, 3, 6, 48, 130183), new(PyramidKind.Mudbrick, 4, 7, 80, 140183),
            new(PyramidKind.Stepped, 0, 8, 3, 20183), new(PyramidKind.Stepped, 1, 9, 9, 30183), new(PyramidKind.Stepped, 2, 10, 20, 40183), new(PyramidKind.Stepped, 3, 11, 36, 150183), new(PyramidKind.Stepped, 4, 12, 60, 160183),
            new(PyramidKind.Smooth, 0, 13, 4, 100183), new(PyramidKind.Smooth, 1, 14, 12, 110183), new(PyramidKind.Smooth, 2, 15, 26, 120183), new(PyramidKind.Smooth, 3, 16, 48, 170183), new(PyramidKind.Smooth, 4, 17, 80, 180183),
        ];

        private readonly int _rings; // around the middle
        private readonly PyramidKind _kind;
        private readonly int _ground; // how far the images of the ground are from those of the others

        private Pyramid(PyramidKind kind, int size, int number, int points, int type)
        {
            _kind   = kind;
            Materials = kind == PyramidKind.Stepped ? [BuildingCatalog.Stone] : [kind == PyramidKind.Mudbrick ? BuildingCatalog.Bricks : BuildingCatalog.Stone, BuildingCatalog.Limestone];
            _ground = kind == PyramidKind.Mudbrick ? WithoutFlatBlocks : 0;
            _rings  = size + 1;
            (Size, Number, Type, Points, EntryColumn) = (size, number, type, points, Entrance);
            Columns = Rows = (_rings + 1) * 2 * PartSize;
            Handle  = (_rings * PartSize, _rings * PartSize);
            Parts   = Enumerable.Range(0, _rings + 1).SelectMany(RingAt).ToArray();
            Ramps   = kind == PyramidKind.Stepped ? RampsBySize[size]
                : [.. RampsBySize[size].Where(ramp => (ramp.Height - 1) % Layers < LayersOf((ramp.Height - 1) / Layers)).Select(ramp => ramp with { Partner = null })];
        }

        private IEnumerable<(int X, int Y)> RingAt(int ring)
        {
            int first = (_rings - ring) * PartSize, last = (_rings + ring + 1) * PartSize;
            for (int y = first; y <= last; y += PartSize)
                for (int x = first; x <= last; x += PartSize)
                    if (x == first || x == last || y == first || y == last) yield return (x, y);
        }

        public override string Archive => _kind switch { PyramidKind.Bent => "bent_pyramid", PyramidKind.Mudbrick => "mudbrick_pyramid", PyramidKind.Stepped => "stepped_pyramid", _ => "Pyramid" };
        public override IReadOnlyList<int> Materials { get; }
        public override int MaterialOf(int part, int height) => (height - 1) / Layers < LastStepOf(part) ? Materials[0] : Materials[^1];
        public override bool IsSmoothed => _kind != PyramidKind.Stepped;
        public override GameImage Stake => new(Archive, StakeImage + _ground);

        /// <summary>A pyramid that bends has steps half as high from the middle up.</summary>
        public override int LayersOf(int step) => IsFlat(step) ? FlatLayers : Layers;
        private bool IsFlat(int step) => _kind == PyramidKind.Bent && step >= (_rings + 1) / 2;

        // From the middle, whose four parts are the ring zero.
        private int RingOf(int part)
        {
            var (x, y) = Parts[part];
            int From(int at) => at < Handle.X ? (Handle.X - at) / PartSize : (at - Handle.X) / PartSize - 1;
            return Math.Max(0, Math.Max(From(x), From(y)));
        }

        public override int HeightOf(int part) => LastStep(part) * Layers + LayersOf(LastStep(part));
        private int LastStep(int part) => _rings - RingOf(part);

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
        internal IReadOnlyList<Ramp> Ramps { get; }

        /// <summary>Where the causeway starts, from the west corner, or null if it has none.</summary>
        internal (int X, int Y)? Causeway => Size >= FirstWithCauseway ? (Columns, Rows / 2 - 1) : null;
        internal GameImage ImageOfCauseway(int type) => new(Archive, FirstTemple + _ground + (type - GameData.Causeway.Temple) * 2);

        /// <summary>The corner to the northeast. The trenches are dug from it, and drained toward it.</summary>
        internal int Pivot => Parts.ToList().IndexOf((Columns - PartSize, 0));

        public override GameImage BlocksOf(int part, int height, int random)
        {
            int layer = (height - 1) % Layers + 1;
            int step  = (height - 1) / Layers;
            if (step < LastStepOf(part)) return new(Archive, InnerBlocks + layer + (random & 1) * Layers); // the step above will hide it
            return new(Archive, (IsFlat(step) ? FlatBlocks : OuterBlocks) + layer * ImagesPerLayer + DirectionOf(part));
        }

        /// <summary>The last step of a part while it is smoothed, with this many layers left.</summary>
        internal GameImage SmoothedOf(int part, int left)
        {
            int step = LastStepOf(part), layers = LayersOf(step);
            return new(Archive, (IsFlat(step) ? FlatBlocks : OuterBlocks) + (2 * layers - left) * ImagesPerLayer + DirectionOf(part));
        }

        /// <summary>The image is one of a part with blocks.</summary>
        internal bool IsStep(GameImage image) => image.Archive == Archive && StepImages.Contains(image.Index);
        private IEnumerable<int> StepImages => Enumerable.Range(OuterBlocks + ImagesPerLayer, (IsSmoothed ? 2 : 1) * Layers * ImagesPerLayer)
            .Concat(Enumerable.Range(InnerBlocks + 1, 2 * Layers))
            .Concat(_kind == PyramidKind.Bent ? Enumerable.Range(FlatBlocks + ImagesPerLayer, 2 * FlatLayers * ImagesPerLayer) : []);

        internal static bool IsOverTomb(int part) => part < CenterParts;
        internal GameImage TombUnder(int part) => new(Archive, FirstTomb + _ground + TombImages[part]);

        /// <summary>The ground of a cell after a stage, or null if that stage leaves it as it was.</summary>
        internal GameImage? Ground(GroundStage stage, int x, int y, int random, Func<int, int, bool> isPaved) => stage switch
        {
            GroundStage.Cleared => Dirt(random),
            GroundStage.Paved   => new(Archive, FirstBase + _ground + Paving(x, y, random, isPaved)),
            GroundStage.Trenched or GroundStage.Drained => new(Archive, FirstTrench + _ground + PlaceOf(x, y)),
            GroundStage.Flooded => new(Archive, FirstWater + _ground + PlaceOf(x, y)),
            GroundStage.Filled  => new(Archive, FirstFilled + _ground + PlaceOf(x, y)),
            GroundStage.Smooth  => new(Archive, FirstSmooth + _ground + PlaceOf(x, y)),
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

        // ---- The images of the ramps, and where they go. In a stepped pyramid there is a pair of places for each direction,
        // for the lower and the higher half of a step, and each image has its own shift. The others have one image for each
        // side in sight, and a shift for each layer.

        private const int FirstRamp = 309, SideRamps = 3;
        private static readonly int[] RampsOfDirection = [0, 315, 319, 323, 0, FirstRamp, 312, 0];
        private static readonly (int X, int Y)[] RampPlaces =
            [(0, -42), (0, -57), (-49, -18), (13, -63), (0, 10), (0, -68), (51, -18), (-12, -62), (-22, -31), (11, -61), (-28, -5), (4, -66), (28, -6), (-4, -66)];
        private static readonly (int X, int Y)[] RampShifts =
            [(-16, 36), (-20, 18), (-16, 0), (3, 20), (-1, 2), (-5, -15), (-8, 10), (2, 6), (-8, 10), (-8, -10), (-47, 3), (-43, -15), (-15, 20), (-11, 2), (-24, 11), (-26, 7), (6, 11), (0, -10)];

        private static readonly Dictionary<int, (int Image, (int X, int Y) Place, (int X, int Y)[] Shifts)> SmoothRamps = new()
        {
            [South] = (FirstRamp, (-17, 29), [(-28, -5), (-17, -25), (-6, -44), (7, -64), (15, -85), (25, -104)]),
            [East]  = (FirstRamp + 1, (-4, 22), [(28, -6), (18, -26), (9, -47), (-4, -66), (-15, -86), (-27, -105)]),
        };

        /// <summary>What saved games keep of a ramp: its first image and its place. Null on the sides that are out of sight.</summary>
        internal (GameImage First, int X, int Y)? RampAt(int part, int height)
        {
            int direction = DirectionOf(part);
            if (IsSmoothed)
            {
                if (!SmoothRamps.TryGetValue(direction, out var side)) return null;
                int layer = (height - 1) % Layers;
                var shift = IsFlat((height - 1) / Layers) ? (side.Shifts[2 * layer].X, Y: side.Shifts[2 * layer].Y / 2) : side.Shifts[layer];
                return (new GameImage(Archive, side.Image), shift.X, shift.Y);
            }
            if (RampsOfDirection[direction] == 0) return null;
            var place = RampPlaces[direction * 2 + (height - 1) % Layers / SideRamps];
            return (new GameImage(Archive, RampsOfDirection[direction]), place.X, place.Y);
        }

        /// <summary>The ramp of a part at this height, or null if it is out of sight.</summary>
        internal RampImage? RampOf(int part, int height)
        {
            if (RampAt(part, height) is not var (first, x, y)) return null;
            if (SmoothRamps.TryGetValue(DirectionOf(part), out var side) && IsSmoothed) return new RampImage(first, x + side.Place.X, y + side.Place.Y, PartSize);
            bool isCorner = DirectionOf(part) < West;
            int index = first.Index + (isCorner ? (height % Layers) switch { 2 => 1, 4 => 2, 5 => 3, _ => 0 } : (height - 1) % SideRamps);
            var shift = RampShifts[index - FirstRamp];
            int rows = DirectionOf(part) == SouthEast ? 2 * PartSize : PartSize;
            return new RampImage(first with { Index = index }, x + shift.X, y + shift.Y, rows);
        }

        protected override IEnumerable<GameImage> OwnImages =>
            Enumerable.Range(FirstBase, InnerBase - FirstBase + BlankImages)
                .Concat(Enumerable.Range(FirstTrench, FirstTomb + CenterParts - FirstTrench)).Select(index => index + _ground)
                .Concat(StepImages).Select(index => new GameImage(Archive, index))
                .Concat(Causeway == null ? [] : new[] { GameData.Causeway.Temple, GameData.Causeway.Road, GameData.Causeway.Landing }.Select(ImageOfCauseway));
    }
}
