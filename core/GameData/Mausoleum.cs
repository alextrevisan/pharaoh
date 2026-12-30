using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>What a part of a mausoleum is, with the numbers of the original.</summary>
    internal enum MausoleumPart
    {
        /// <summary>One of the four pieces of the building, from the first one on.</summary>
        Wall = 0,
        Floor = 4, Mosaic, Garden, Palm, NorthStatue, SouthStatue,
        /// <summary>Each lion lies on two cells.</summary>
        NorthLion, NorthLionEnd, SouthLion, SouthLionEnd,
    }

    /// <summary>What is ready of a mausoleum. Each thing waits for some of the others.</summary>
    [Flags]
    internal enum MausoleumWorks : byte
    {
        None = 0, LowerHalf = 1, Walls = 2, ClearedYard = 4, Yard = 8,
        /// <summary>That of the first piece. Those of the others are the next bits.</summary>
        Scaffold = 16, AllScaffolds = 240,
    }

    /// <summary>A part of a mausoleum, from the cell in the north corner of the whole.</summary>
    /// <param name="Piece">Of the walls that masons and carpenters work on from here, or null.</param>
    /// <param name="Corner">The one of that piece, which says what stones of it are laid from here.</param>
    internal readonly record struct MausoleumCell(MausoleumPart Kind, int X, int Y, int Size = 1, int? Piece = null, int Corner = 0, bool IsStaked = false);

    /// <summary>
    /// A mausoleum: four pieces in a row in a yard with statues, lions and gardens. It takes sandstone to begin, and more for
    /// each of the sixteen stones of a piece. When the lower half of all the pieces is up, carpenters put a scaffold on each one
    /// for the rest. At last the yard is paved.
    /// </summary>
    public sealed class Mausoleum
    {
        internal const int Pieces = 4, PieceSize = 4, StonesOfPiece = 16;
        /// <summary>The sandstone that it takes to begin.</summary>
        public const int Sandstone = 24000;
        internal const int Points = 5;
        /// <summary>The numbers in the menu of those that the saved games tell apart by the scenario only.</summary>
        private const int OtherKinds = 10000;

        public static IReadOnlyList<Mausoleum> All { get; } = [new(25), new(26), new(27)];
        /// <summary>The one with this number in the menu, or null.</summary>
        public static Mausoleum? OfType(int type) => All.FirstOrDefault(each => each.Type == type);
        /// <summary>The one a scenario asks for with this number, or null.</summary>
        public static Mausoleum? Numbered(int number) => All.FirstOrDefault(each => each.Number == number);
        internal static bool Has(int number) => Numbered(number) != null;
        /// <summary>Which of the three has this place among the monuments of a scenario. Only the scenario tells.</summary>
        internal static Mausoleum? Of(IReadOnlyList<int> asked, int place) =>
            All.FirstOrDefault(each => each.Number == asked.ElementAtOrDefault(place)) ?? All.FirstOrDefault(each => asked.Contains(each.Number));

        private Mausoleum(int number) => Number = number;

        /// <summary>Its number in scenarios and texts.</summary>
        public int Number { get; }
        private int Kind => Number - 25;
        public int Type  => BuildingCatalog.Mausoleum + Kind * OtherKinds;

        // ---- The parts.

        internal static IReadOnlyList<MausoleumCell> Parts { get; } = PartsInOrder().ToArray();

        private static IEnumerable<MausoleumCell> PartsInOrder()
        {
            const int first = 2, last = first + Pieces * PieceSize, south = 7;
            const MausoleumPart floor = MausoleumPart.Floor, mosaic = MausoleumPart.Mosaic;
            int[] pieces = [.. Enumerable.Range(0, Pieces)], courts = [last + 1, last + 2, last + 3];

            foreach (int i in pieces) yield return new(MausoleumPart.Wall, West(i), 2, PieceSize);
            for (int y = 0; y <= south; y++)
                for (int x = 0; x < first; x++) yield return new(floor, x, y, IsStaked: x == 0 && (y is 0 or south));
            foreach (int i in pieces)
            {
                yield return new(floor, West(i), 1, Piece: i, Corner: 0);
                yield return new(floor, West(i) + 1, 1);
                yield return new(floor, West(i), 6, Piece: i, Corner: 2);
                yield return new(floor, West(i) + 1, 6);
            }
            foreach (int y in new[] { 1, 2, 5, 6 }) yield return new(floor, last, y);
            foreach (int i in pieces)
                foreach (int y in new[] { 0, 1, 6, 7 })
                {
                    yield return new(mosaic, West(i) + 2, y);
                    yield return y is 1 or 6 ? new(mosaic, West(i) + 3, y, Piece: i, Corner: y == 1 ? 1 : 3) : new(mosaic, West(i) + 3, y);
                }
            for (int y = 3; y < 5; y++)
                for (int x = last; x < last + 4; x++) yield return new(mosaic, x, y);
            foreach (int x in courts)
            {
                yield return new(MausoleumPart.NorthLion, x, 1);
                yield return new(MausoleumPart.NorthLionEnd, x, 2);
            }
            foreach (int x in courts)
            {
                yield return new(MausoleumPart.SouthLion, x, 5);
                yield return new(MausoleumPart.SouthLionEnd, x, 6);
            }
            foreach (var (kind, y) in new[] { (MausoleumPart.NorthStatue, 0), (MausoleumPart.SouthStatue, south) })
                foreach (int i in pieces)
                    for (int x = 0; x < 2; x++) yield return new(kind, West(i) + x, y);
            foreach (int y in new[] { 0, south })
                foreach (int x in new[] { 0, 2 }) yield return new(MausoleumPart.Garden, last + x, y);
            foreach (int y in new[] { 0, south })
                foreach (int x in new[] { 1, 3 }) yield return new(MausoleumPart.Palm, last + x, y, IsStaked: x == 3);

            static int West(int piece) => first + piece * PieceSize;
        }

        /// <summary>The second cell of a lion, which is always as the first one.</summary>
        internal static bool IsLionEnd(MausoleumPart kind) => kind is MausoleumPart.NorthLionEnd or MausoleumPart.SouthLionEnd;

        /// <summary>The scaffold of a piece.</summary>
        internal static MausoleumWorks ScaffoldOf(int piece) => (MausoleumWorks)((int)MausoleumWorks.Scaffold << piece);

        /// <summary>The stones that are laid from a corner, in their order. Each one is a bit of what the piece keeps.</summary>
        internal static IEnumerable<int> StonesFrom(int corner) => [corner * 2, corner * 2 + 1, corner * 2 + 8, corner * 2 + 9];
        internal const uint LowerStones = 0xff, AllStones = 0xffff;

        /// <summary>From 0 to 100. The original counts the second cell of each lion as done from the start.</summary>
        internal static int ProgressOf(int stones, int stages) => (Parts.Count(part => IsLionEnd(part.Kind)) * 2 + stones + stages) * 100 / (Pieces * StonesOfPiece + (Parts.Count - Pieces) * 2);

        // ---- Images.

        private const int FirstImage = 200;

        /// <summary>How far a piece is: 0 its floor, 1 its lower half with the scaffold and 2 all of it.</summary>
        internal static int StageOf(uint stones, bool hasScaffold) => stones < LowerStones || !hasScaffold ? 0 : stones < AllStones ? 1 : 2;

        internal string FileAt(int piece, int stage) => $"maus{Kind}_{stage + 1}{"abcd"[piece]}";
        /// <summary>The walls of one from a mission before, with two images for each piece.</summary>
        internal const string InheritedFile = "MausCarryover";
        internal string Extra => $"mausoleum{Kind}_extra";

        /// <param name="isTurned">It goes from north to south, as when the map was turned when it was built.</param>
        internal static GameImage OnSite(int piece, bool isTurned = false) => GameImage.OfSite(piece, FirstImage + (isTurned ? 0 : 1));
        /// <summary>A part of the yard that is ready.</summary>
        internal GameImage ImageOf(MausoleumPart kind, bool isTurned = false) => new(Extra, FirstImage + kind switch
        {
            MausoleumPart.NorthStatue  => isTurned ? 7 : 4,
            MausoleumPart.SouthStatue  => isTurned ? 5 : 6,
            MausoleumPart.NorthLion    => isTurned ? 11 : 13,
            MausoleumPart.NorthLionEnd => isTurned ? 10 : 12,
            MausoleumPart.SouthLion    => isTurned ? 14 : 8,
            MausoleumPart.SouthLionEnd => isTurned ? 15 : 9,
            _                          => kind - MausoleumPart.Floor,
        });

        /// <summary>The first piece as it is put on the ground.</summary>
        public GameImage Rough => PieceAt(0, 0);
        internal GameImage PieceAt(int piece, int stage) => new(FileAt(piece, stage), FirstImage + 1);

        /// <summary>All that the works on it may show on the map.</summary>
        public static IEnumerable<GameImage> ImagesFor(IEnumerable<int> asked) => All.Where(each => asked.Contains(each.Number)).SelectMany(each =>
            Enumerable.Range(0, 3).SelectMany(stage => Enumerable.Range(0, Pieces).Select(piece => each.PieceAt(piece, stage)))
                .Concat(Parts.Skip(Pieces).Select(part => each.ImageOf(part.Kind)).Distinct()));
    }
}
