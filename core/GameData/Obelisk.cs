using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// An obelisk. It stands in one piece from the start, rough, and takes all of its granite from the storage yards. Carpenters
    /// put a scaffold around it and then masons carve it from the top down, taking a piece of the scaffold away as they finish.
    /// </summary>
    public sealed class Obelisk
    {
        public const int Unbuilt = 33, Raised = 66, Carved = 100;

        public static readonly Obelisk Small = new(207, 22, 3, 1, 100, 10, "obelisk3x3", "abcd", (90, 18, 1, 2), [320, 600, 580, 520, 340],
            [[(-26, -40), (-16, -23), (-7, -29), (-39, -40)], [(39, -42), (48, -26), (58, -33), (25, -39)],
             [(-26, -97), (-16, -79), (-7, -86), (-39, -95)], [(32, -99), (48, -81), (58, -88), (25, -95)],
             [(-26, -147), (-16, -140), (-7, -157), (-39, -155)], [(31, -157), (48, -140), (58, -147), (25, -149)]], (-8, 61));
        public static readonly Obelisk Large = new(208, 23, 5, 3, 200, 18, "obelisk5x5", "abcdef", (152, 14, 6, 4), [320, 610, 680, 750, 740, 670, 500, 530, 340],
            [[(-45, -68), (-36, -49), (-25, -58), (-69, -56)], [(28, -69), (37, -50), (48, -59), (4, -57)],
             [(-45, -126), (-36, -107), (-25, -116), (-69, -114)], [(28, -129), (37, -109), (48, -118), (4, -116)],
             [(-45, -187), (-36, -167), (-25, -177), (-69, -174)], [(28, -190), (37, -170), (48, -180), (4, -177)],
             [(-45, -247), (-36, -228), (-25, -237), (-69, -234)], [(28, -248), (37, -231), (48, -238), (4, -236)],
             [(-45, -307), (-36, -288), (-25, -298), (-69, -296)], [(28, -308), (37, -290), (48, -299), (4, -297)]], (7, 78));

        public static IReadOnlyList<Obelisk> All { get; } = [Small, Large];
        public static Obelisk? OfType(int type) => All.FirstOrDefault(each => each.Type == type);
        /// <summary>The one a scenario asks for with this number, or null.</summary>
        public static Obelisk? Numbered(int number) => All.FirstOrDefault(each => each.Number == number);

        private const int WholeImage = 200, BlockLoad = 100;
        private static readonly GameImage Scaffold = new("obelisk_extra", WholeImage);

        private readonly string _file, _stages;
        private readonly (int X, int Y, int Slant, int Rows) _scaffold;
        private readonly int[] _times;
        private readonly (int X, int Y)[][] _floors; // four places on each, the left and the right side in turns
        private readonly (int X, int Y) _corner;

        private Obelisk(int type, int number, int size, int points, int blocks, int tasks, string file, string stages,
            (int X, int Y, int Slant, int Rows) scaffold, int[] times, (int X, int Y)[][] floors, (int X, int Y) corner)
        {
            (Type, Number, Size, Points, Blocks, Tasks) = (type, number, size, points, blocks, tasks);
            (_file, _stages, _scaffold, _times, _floors, _corner) = (file, stages, scaffold, times, floors, corner);
        }

        public int Type { get; }
        /// <summary>Its number in scenarios and texts.</summary>
        public int Number { get; }
        public int Size { get; }
        /// <summary>What it is worth for the rating of the monuments.</summary>
        public int Points { get; }
        /// <summary>The granite it takes, in blocks.</summary>
        public int Blocks { get; }
        public int Granite => Blocks * BlockLoad;
        /// <summary>One person does each of these, one after the other.</summary>
        public int Tasks { get; }

        /// <summary>How it looks when it is just put on the ground.</summary>
        public GameImage Rough => new(FileAt(Unbuilt), WholeImage);
        private IEnumerable<string> Files => _stages.Select(stage => _file + stage);
        internal string FileAt(int progress) =>
            _file + _stages[Math.Min(_stages.Length - 1, Math.Max(0, (progress - Raised) * 3) * _stages.Length / 100)];

        /// <summary>All that the works on it may show on the map.</summary>
        public static IEnumerable<GameImage> ImagesFor(IEnumerable<int> asked) =>
            asked.Select(Numbered).OfType<Obelisk>().Distinct().SelectMany(each => each.Files).Select(file => new GameImage(file, WholeImage));

        /// <summary>The task to do now, from zero.</summary>
        public int TaskAt(int progress) => Math.Min(Tasks - 1, (progress - Unbuilt) * Tasks / Raised);
        /// <summary>The first tasks are for carpenters and the others for masons.</summary>
        public bool IsForCarpenter(int task) => task < Tasks - _floors.Length;
        /// <summary>The steps of the clock that it takes.</summary>
        public int TimeFor(int task) => _times[task / 2];
        public int AfterTask(int progress) => Math.Min(Carved, progress + (int)(67.0 / Tasks + 0.5));

        /// <summary>The pieces of the scaffold, from the bottom up, in pixels from the corner of the cell on the left.</summary>
        public IEnumerable<(GameImage Image, int X, int Y)> ScaffoldAt(int progress)
        {
            const int width = 60, height = 60;
            int raised = progress < Raised ? (progress - Unbuilt) * 3 : Math.Min(100, (Carved - progress) * 3);
            int pieces = (raised * _scaffold.Rows * 2 + 99) / 100;
            for (int i = 0; i < pieces; i++)
                yield return (Scaffold, _scaffold.X + (i % 2 == 0 ? -width - _scaffold.Slant : _scaffold.Slant), _scaffold.Y - _scaffold.Slant / 2 - (i / 2 + 1) * height);
        }

        /// <summary>Where the one with this task is after some steps, and the side he looks to if he is on his way to another place.</summary>
        public (int X, int Y, int? Side) PlaceIn(int task, int step)
        {
            var (x, y, side) = Along(_floors[IsForCarpenter(task) ? task : Tasks - 1 - task], step);
            return (_scaffold.X + _corner.X + x, _scaffold.Y + _corner.Y + y, side);
        }

        /// <summary>Someone works for a while in each place of a floor, and walks to the next one.</summary>
        internal static (int X, int Y, int? Side) Along((int X, int Y)[] floor, int step)
        {
            const int working = 30, walking = 20;
            var (turn, passed) = (step / (working + walking) % floor.Length, step % (working + walking) - working);
            var (from, to) = (floor[turn], floor[(turn + 1) % floor.Length]);
            if (passed < 0) return (from.X, from.Y, null);
            return (from.X + (to.X - from.X) * passed / walking, from.Y + (to.Y - from.Y) * passed / walking, SideTo(to.X - from.X, to.Y - from.Y));
        }
        /// <summary>The side to look to on the way to somewhere, given in pixels. Cells are twice as wide as they are high, and north is up and to the right.</summary>
        internal static int SideTo(int x, int y)
        {
            const int sides = 8;
            return ((int)Math.Round(Math.Atan2(y * 2, x) / Math.Tau * sides) + 1 + sides) % sides;
        }

        /// <summary>The side to look to while working there.</summary>
        public int SideOf(int task) => (IsForCarpenter(task) ? task : Tasks - 1 - task) % 2 == 0 ? 0 : 6;
    }
}
