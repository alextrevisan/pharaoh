using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>Those who lay the blocks of a pyramid or a mastaba, with the actions and the images of the original.</summary>
    internal sealed record Crew(int Figure, int Guild, int Image, int LayingImage, int LayingFrames, int ExpectingImage, int ExpectingFrames)
    {
        private static readonly Crew Bricklayers = new(Monuments.Bricklayer, BuildingCatalog.BricklayersGuild, 6099, 6203, 23, 6387, 9)
        {
            ToWork = (FigureAction)8, Choosing = (FigureAction)10, Climbing = (FigureAction)7, Expecting = (FigureAction)11, Laying = (FigureAction)12,
            Leaving = (FigureAction)9, GoingHome = (FigureAction)14,
        };
        private static readonly Crew Stonemasons = new(Monuments.Stonemason, BuildingCatalog.StonemasonsGuild, Monuments.StonemasonImage, Monuments.CarvingImage, Monuments.CarvingFrames, Monuments.WaitingMasonImage, 12)
        {
            ToWork = (FigureAction)9, Choosing = (FigureAction)14, Climbing = (FigureAction)7, Expecting = (FigureAction)10, Laying = (FigureAction)11,
            Leaving = (FigureAction)15, GoingHome = (FigureAction)12, Lifting = (Monuments.WaitingMasonImage, 12, 41),
        };

        /// <summary>That of a bricklayer or a stonemason.</summary>
        public static Crew Of(int figure) => figure == Monuments.Bricklayer ? Bricklayers : Stonemasons;
        public static Crew OfGuild(int guild) => guild == BuildingCatalog.BricklayersGuild ? Bricklayers : Stonemasons;

        public required FigureAction ToWork { get; init; }
        public required FigureAction Choosing { get; init; }
        public required FigureAction Climbing { get; init; }
        public required FigureAction Expecting { get; init; }
        public required FigureAction Laying { get; init; }
        public required FigureAction Leaving { get; init; }
        public required FigureAction GoingHome { get; init; }
        /// <summary>The first steps of the work, when the block is lifted, if they have images of their own.</summary>
        public (int Image, int Frames, int Steps) Lifting { get; init; }

        public bool HasPart(Figure figure) => figure.Action == Climbing || figure.Action == Expecting || figure.Action == Laying;
    }
}
