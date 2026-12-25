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
        protected const int StakeImage = 379;
        private const int EntryImage = 2438, FirstDirt = 201;
        protected const int FirstBase = 359, InnerBase = 371, BlankImages = 8, ImagesPerLayer = 8;

        internal static IEnumerable<MonumentPlan> All => [.. Mastaba.All, .. Pyramid.All];

        /// <summary>The file with its images, which also tells the kinds apart in a city.</summary>
        public abstract string Archive { get; }
        /// <summary>The resources of its blocks.</summary>
        public abstract IReadOnlyList<int> Materials { get; }
        /// <summary>The guilds whose people lay them.</summary>
        public IEnumerable<int> Guilds => Materials.Select(GuildFor).Distinct();
        /// <summary>Who lays the blocks of a material.</summary>
        public static int GuildFor(int material) => material == BuildingCatalog.Bricks ? BuildingCatalog.BricklayersGuild : BuildingCatalog.StonemasonsGuild;
        /// <summary>What the block at this height of a part is made of.</summary>
        public virtual int MaterialOf(int part, int height) => Materials[0];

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

        public virtual GameImage Stake => StakeIn(Archive);
        internal static GameImage StakeIn(string archive) => new(archive, StakeImage);
        public static readonly GameImage Entry = new("Pharaoh_General", EntryImage);

        // The height of a part counts six layers for each step under its last one, as saved games do, even if there are fewer.
        /// <summary>The height of the part in the end.</summary>
        public abstract int HeightOf(int part);
        /// <summary>The blocks to lay, and for some pyramids those to smooth afterwards.</summary>
        public int Blocks => Parts.Select((_, part) => LayersBelow(LastStepOf(part)) + HeightOf(part) - LastStepOf(part) * Layers + (IsSmoothed ? LayersOf(LastStepOf(part)) : 0)).Sum();
        /// <summary>Once it is as high as it goes, the masons smooth its sides from the top down.</summary>
        public virtual bool IsSmoothed => false;
        /// <summary>The layers of blocks of a step, counted from zero.</summary>
        public virtual int LayersOf(int step) => Layers;
        /// <summary>The layers of blocks under a step.</summary>
        public int LayersBelow(int step) => Enumerable.Range(0, step).Sum(LayersOf);
        /// <summary>The height of a part with one more layer.</summary>
        public int NextHeight(int height) => height > 0 && (height - 1) % Layers + 1 == LayersOf((height - 1) / Layers) ? ((height - 1) / Layers + 1) * Layers + 1 : height + 1;
        /// <summary>The part still needs blocks of this material from this height on.</summary>
        public bool Needs(int part, int height, int material)
        {
            for (int next = NextHeight(height); next <= HeightOf(part); next = NextHeight(next))
                if (MaterialOf(part, next) == material) return true;
            return false;
        }

        /// <summary>The number of the last step of a part, from zero.</summary>
        public int LastStepOf(int part) => (HeightOf(part) - 1) / Layers;

        /// <summary>A part at this height, from 1. Only the step on the top is in the image.</summary>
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

        /// <summary>How many layers of blocks there may be under this image of a part, or how high the top of a cliff is. None for any other image.</summary>
        public static IEnumerable<int> LayersUnder(GameImage image) => Cliffs.IsTop(image) ? [Cliffs.Layers] : All.OfType<Pyramid>().Where(plan => plan.IsStep(image))
            .SelectMany(plan => Enumerable.Range(1, plan.LastStepOf(0)).Select(plan.LayersBelow)).Distinct();

        /// <summary>The images of the works of the monuments in a file.</summary>
        public static IEnumerable<GameImage> ImagesOf(string archive) =>
            All.Where(each => each.Archive == archive).SelectMany(each => each.OwnImages.Append(each.Stake))
                .Concat(Enumerable.Range(0, BlankImages).Select(Dirt)).Append(Entry).Distinct();
    }
}
