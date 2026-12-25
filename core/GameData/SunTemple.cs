using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>What a part of a sun temple is, with the numbers of the original.</summary>
    internal enum TemplePart
    {
        Obelisk, Vestibule, NorthCorner, EastCorner, SouthCorner, WestCorner, SideWall, Wall, Yard, Path, Garden, Palm, Foretemple,
    }

    /// <summary>What is ready of a sun temple. Each thing waits for some of the others.</summary>
    [Flags]
    internal enum TempleWorks : byte
    {
        None = 0, Obelisk = 1, ClearedYard = 2, Vestibule = 4, Walls = 8, Yard = 16, Foretemple = 32,
    }

    /// <summary>
    /// A sun temple: a great obelisk of sandstone in a yard with gardens, with a wall around it and a second temple before its
    /// gate. The obelisk takes most of the sandstone at once, and the walls ask for the rest as they are built.
    /// </summary>
    public static class SunTemple
    {
        public const int Type = 213, Number = 24, Points = 4;
        /// <summary>The sandstone that it takes to begin, and for each piece of the walls afterwards.</summary>
        public const int Sandstone = 22000, SandstoneForPart = 400;
        internal const int ObeliskSize = 5;

        /// <summary>The parts, from the cell under the mouse. The first one is the obelisk, and stands for the whole.</summary>
        internal static IReadOnlyList<(TemplePart Kind, int X, int Y, int Size)> Parts { get; } = PartsInOrder().ToArray();
        /// <summary>From the cell in the north corner of the ground around it to that under the mouse.</summary>
        internal static (int X, int Y) Handle { get; } = (-Parts.Min(part => part.X), -Parts.Min(part => part.Y));

        private static IEnumerable<(TemplePart Kind, int X, int Y, int Size)> PartsInOrder()
        {
            const int west = -6, east = 4, north = -9;
            yield return (TemplePart.Obelisk, -3, -8, ObeliskSize);
            yield return (TemplePart.Vestibule, 0, 0, 2);
            foreach (int x in new[] { -1, 2, -2, 3, -3, -4, -5 }) yield return (TemplePart.Wall, x, 0, 1);
            yield return (TemplePart.SouthCorner, east, 0, 1);
            yield return (TemplePart.WestCorner, west, 0, 1);
            for (int y = -1; y > north; y--)
                foreach (int x in new[] { east, west }) yield return (TemplePart.SideWall, x, y, 1);
            yield return (TemplePart.EastCorner, east, north, 1);
            yield return (TemplePart.NorthCorner, west, north, 1);
            foreach (int x in new[] { 3, -5, 2, -4, 1, -3, 0, -2, -1 }) yield return (TemplePart.Wall, x, north, 1);

            foreach (int x in new[] { -4, 2 })
                foreach (int y in new[] { -8, -6, -4 }) yield return (TemplePart.Palm, x, y, 1);
            foreach (int y in new[] { -7, -5 })
                foreach (var (outer, inner) in new[] { (-5, -4), (3, 2) })
                {
                    yield return (TemplePart.Yard, outer, y - 1, 1);
                    yield return (TemplePart.Yard, outer, y, 1);
                    yield return (TemplePart.Garden, inner, y, 1);
                }
            (int X, int Y)[] yard =
            [
                (-5, -4), (-5, -3), (-4, -3), (3, -4), (3, -3), (2, -3), (-3, -3), (-2, -3), (-1, -3), (0, -3), (-5, -2), (-4, -2), (-3, -2), (-2, -2),
                (-1, -2), (0, -2), (2, -2), (3, -2), (3, -1), (2, -1), (-5, -1), (-4, -1), (-3, -1), (-2, -1), (-1, -1), (0, -1),
            ];
            foreach (var (x, y) in yard) yield return (TemplePart.Yard, x, y, 1);
            for (int y = -3; y < 0; y++) yield return (TemplePart.Path, 1, y, 1);
            for (int y = 2; y < 9; y++)
                for (int x = 0; x < 2; x++) yield return (TemplePart.Path, x, y, 1);
            yield return (TemplePart.Foretemple, -1, 9, 3);
        }

        internal static bool IsWall(TemplePart kind) => kind is >= TemplePart.NorthCorner and <= TemplePart.Wall;
        /// <summary>The yard, with its gardens and the path to it, which peasants make by themselves.</summary>
        internal static bool IsYard(TemplePart kind) => kind is >= TemplePart.Yard and <= TemplePart.Palm;

        /// <summary>The stage at which a part is ready.</summary>
        internal static int LastStage(TemplePart kind) => kind switch
        {
            TemplePart.Obelisk    => Tasks.Length,
            TemplePart.Foretemple => 4,
            _                     => 2,
        };
        /// <summary>All the stages of all the parts.</summary>
        internal static int AllStages => Parts.Sum(part => LastStage(part.Kind));

        // ---- Images.

        private const string Extra = "sun_temple_extra";
        private const int FirstImage = 200;
        internal const string RoughFile = "SUNTEMPLE1";

        /// <summary>The obelisk as it is put on the ground.</summary>
        public static GameImage Rough => new(RoughFile, FirstImage);
        internal static string FileAt(int stage) => stage < 9 ? RoughFile : stage < Tasks.Length ? "SUNTEMPLE2" : "SUNTEMPLE3";

        /// <summary>A part that is ready, other than the obelisk.</summary>
        internal static GameImage ImageOf(TemplePart kind) => new(Extra, FirstImage + (kind == TemplePart.Vestibule ? 0 : (int)kind));

        /// <summary>All that the works on it may show on the map.</summary>
        public static IEnumerable<GameImage> ImagesFor(IEnumerable<int> asked) => !asked.Contains(Number) ? []
            : Enumerable.Range(0, Tasks.Length + 1).Select(stage => new GameImage(FileAt(stage), FirstImage))
                .Concat(Parts.Skip(1).Select(part => ImageOf(part.Kind))).Distinct();

        // ---- The works on the obelisk, one person at a time.

        private static readonly (int X, int Y)[]
            LeftGround  = [(-88, -44), (-67, -34)], RightGround = [(65, -33), (87, -44)],
            LeftFloor   = [(-85, -107), (-61, -123), (-41, -113), (-69, -101)], RightFloor = [(46, -115), (64, -122), (85, -109), (66, -101)],
            LeftTop     = [(-62, -175), (-46, -183), (-32, -177), (-48, -169)], RightTop   = [(37, -181), (50, -187), (66, -179), (49, -173)];

        // The carpenters make the scaffold, and take it down from the top as the masons finish each piece.
        private static readonly (bool IsForCarpenter, int Time, int Scaffolds, (int X, int Y)[] Floor)[] Tasks =
        [
            (true, 260, 0, LeftGround), (true, 260, 1, RightGround), (true, 450, 2, LeftFloor), (true, 450, 3, RightFloor),
            (false, 360, 4, RightTop), (true, 520, 4, RightFloor), (false, 360, 3, LeftTop), (true, 520, 3, LeftFloor),
            (false, 300, 2, RightFloor), (true, 290, 2, RightGround), (false, 270, 1, LeftFloor), (true, 310, 1, LeftGround),
            (false, 380, 0, RightGround),
        ];

        /// <summary>The next task of an obelisk at this stage is for a carpenter, and not for a mason.</summary>
        internal static bool IsForCarpenter(int stage) => Tasks[stage].IsForCarpenter;
        /// <summary>The steps of the clock that it takes.</summary>
        internal static int TimeFor(int stage) => Tasks[stage].Time;

        /// <summary>The pieces of the scaffold, in pixels from the corner of the cell on the left.</summary>
        internal static IEnumerable<(GameImage Image, int X, int Y)> ScaffoldAt(int stage)
        {
            const int left = 13, right = 14;
            (int X, int Y)[] places = [(60, -29), (187, -29), (82, -96), (170, -100)];
            return stage >= Tasks.Length ? [] : places.Take(Tasks[stage].Scaffolds).Select((at, i) => (new GameImage(Extra, FirstImage + (i % 2 == 0 ? left : right)), at.X, at.Y));
        }

        /// <summary>Where the one at work is after some steps, and the side he looks to if he is on his way to another place.</summary>
        internal static (int X, int Y, int? Side) PlaceIn(int stage, int step)
        {
            const int middle = 145, ground = 94;
            var (x, y, side) = Obelisk.Along(Tasks[stage].Floor, step);
            return (middle + x, ground + y, side);
        }
        /// <summary>The side to look to while working there.</summary>
        internal static int SideOf(int stage) => Tasks[stage].Floor[0].X < 0 ? 0 : 6;
    }
}
