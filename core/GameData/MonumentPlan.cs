using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// The shape and the images of a monument, made of square parts of two cells, each one a building. The numbers of
    /// the parts, and what they store, are those of the original.
    /// </summary>
    public abstract class MonumentPlan
    {
        public const int PartSize = 2;
        /// <summary>Layers of blocks in each step.</summary>
        public const int Layers = 6;

        // Every file of monuments has these at the same places.
        private const int StakeImage = 379, EntryImage = 2438, FirstDirt = 201;
        protected const int FirstBase = 359, InnerBase = 371, BlankImages = 8, ImagesPerLayer = 8;

        internal static IEnumerable<MonumentPlan> All => [.. Mastaba.All, .. SteppedPyramid.All];

        /// <summary>The file with its images, which also tells the kinds apart in a city.</summary>
        public abstract string Archive { get; }
        /// <summary>The resource of its blocks.</summary>
        public abstract int Material { get; }
        /// <summary>The guild whose people lay them.</summary>
        public abstract int Guild { get; }

        /// <summary>Its number among the sizes, in saved games.</summary>
        public int Size { get; protected init; }
        /// <summary>Its number among the monuments a scenario asks for, and among their names.</summary>
        public int Number { get; protected init; }
        /// <summary>What the menus call it.</summary>
        public int Type { get; protected init; }
        /// <summary>What it is worth for the rating of the monuments.</summary>
        public int Points { get; protected init; }
        public int Columns { get; protected init; }
        public int Rows { get; protected init; }
        /// <summary>The way in is on the south side, this many cells from the west corner.</summary>
        public int EntryColumn { get; protected init; }
        /// <summary>Where the first part is. The mouse holds the monument by it.</summary>
        public (int X, int Y) Handle { get; protected init; }
        /// <summary>North corners of the parts. The first one stands for the whole.</summary>
        public IReadOnlyList<(int X, int Y)> Parts { get; protected init; } = [];

        public GameImage Stake => new(Archive, StakeImage);
        public static readonly GameImage Entry = new("Pharaoh_General", EntryImage);

        /// <summary>Layers of blocks that the part has in the end, those of all its steps.</summary>
        public abstract int HeightOf(int part);
        public int Blocks => Parts.Select((_, part) => HeightOf(part)).Sum();

        /// <summary>The number of the last step of a part, from zero.</summary>
        public int LastStepOf(int part) => (HeightOf(part) - 1) / Layers;

        /// <summary>A part with this many layers of blocks, from 1. Only the step on the top is in the image.</summary>
        public abstract GameImage BlocksOf(int part, int height, int random);

        /// <summary>The ground a peasant has cleared.</summary>
        public static GameImage Dirt(int random) => new("Pharaoh_Terrain", FirstDirt + random % BlankImages);

        public bool IsCorner(int x, int y) => (x == 0 || x == Columns - 1) && (y == 0 || y == Rows - 1);

        /// <summary>All that its works may show.</summary>
        protected abstract IEnumerable<GameImage> OwnImages { get; }

        /// <summary>The monument with this number in the menus, or null.</summary>
        public static MonumentPlan? OfType(int type) => All.FirstOrDefault(each => each.Type == type);
        /// <summary>The monument a scenario asks for with this number, or null if it cannot be built yet.</summary>
        public static MonumentPlan? Numbered(int number) => All.FirstOrDefault(each => each.Number == number);
        /// <summary>The monument a saved building is a part of, or null if it is not known.</summary>
        public static MonumentPlan? Of(string archive, int size) => All.FirstOrDefault(each => each.Archive == archive && each.Size == size);

        /// <summary>The most steps there may be under this image of a part, or zero for any other image.</summary>
        public static int MostStepsUnder(GameImage image) => SteppedPyramid.IsStep(image) ? All.OfType<SteppedPyramid>().Max(plan => plan.LastStepOf(0)) : 0;

        /// <summary>The images of the works of the monuments in a file.</summary>
        public static IEnumerable<GameImage> ImagesOf(string archive) =>
            All.Where(each => each.Archive == archive).SelectMany(each => each.OwnImages.Append(each.Stake))
                .Concat(Enumerable.Range(0, BlankImages).Select(Dirt)).Append(Entry).Distinct();
    }
}
