using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// The great sphinx. It is cut from the rock where it lies, so it takes no material: there are three pieces in a row, all of
    /// them there from the start, that masons and a few carpenters bring through sixteen stages.
    /// </summary>
    public static class Sphinx
    {
        public const int Type = 210, Number = 21, Points = 10;
        internal const int PieceSize = 6, Pieces = 3, Finished = 16;
        private const int WholeImage = 201; // the other one is for a map that is turned

        /// <summary>The head is on the last piece, to the east.</summary>
        internal static GameImage PieceAt(int piece, int stage) => new(FileAt(piece, stage), WholeImage);
        /// <summary>Which one it is, from the west. Saved games add three if the map was turned when it was built.</summary>
        internal static int PieceOf(Simulation.Building piece) => piece.Level % Pieces;
        /// <summary>A piece on the map, whatever its stage.</summary>
        internal static GameImage OnSite(int piece) => GameImage.OfSite(piece, WholeImage);
        // The pieces change one at a time, from the west.
        internal static string FileAt(int piece, int stage) => $"sphinx{1 + (Math.Max(1, stage) - 1 + Pieces - 1 - piece) / Pieces}{"abc"[piece]}";

        public static GameImage Rough => PieceAt(0, 1);
        /// <summary>All that the works on it may show on the map.</summary>
        public static IEnumerable<GameImage> ImagesFor(IEnumerable<int> asked) => !asked.Contains(Number) ? []
            : Enumerable.Range(1, Finished).SelectMany(stage => Enumerable.Range(0, Pieces).Select(piece => PieceAt(piece, stage))).Distinct();

        /// <summary>From 0 to 100.</summary>
        public static int ProgressOf(int stage) => stage * 100 / Finished;

        // ---- The works, with the numbers of the original. Those of a stage may go on at the same time.

        /// <summary>Someone works in a place and then goes to the next one, in steps of the clock.</summary>
        private readonly record struct Stop(int X, int Y, int Work, int Walk);

        private static readonly Stop[]
            Paws       = [new(-403, -207, 100, 0)],
            Side       = [new(-258, -142, 100, 50), new(-238, -133, 100, 50), new(-221, -144, 100, 50), new(-197, -169, 100, 50), new(-175, -191, 100, 0)],
            Front      = [new(-81, -96, 100, 50), new(-57, -90, 100, 50), new(-42, -95, 100, 0)],
            BackClimb  = [new(-403, -207, 0, 100), new(-403, -299, 0, 30), new(-388, -310, 0, 40), new(-386, -337, 0, 30), new(-363, -352, 100, 50), new(-342, -338, 0, 8), new(-349, -227, 200, 0)],
            SideClimb  = [new(-250, -138, 100, 100), new(-249, -228, 0, 40), new(-237, -235, 0, 40), new(-230, -250, 0, 40), new(-213, -266, 0, 40), new(-213, -277, 0, 40), new(-204, -300, 200, 0)],
            FrontClimb = [new(-71, -93, 100, 100), new(-69, -126, 0, 100), new(-64, -142, 100, 100), new(-41, -129, 100, 0)],
            BackBoards = [new(-482, -263, 50, 50), new(-448, -244, 50, 50), new(-411, -239, 50, 50), new(-388, -253, 50, 50), new(-425, -270, 50, 50), new(-453, -289, 50, 0)],
            Ridge      = [new(-250, -138, 0, 100), new(-249, -228, 0, 40), new(-237, -235, 0, 40), new(-230, -250, 0, 40), new(-213, -266, 0, 40), new(-213, -277, 0, 40), new(-204, -300, 0, 70),
                          new(-221, -296, 70, 70), new(-199, -319, 70, 70), new(-141, -355, 70, 70), new(-112, -373, 70, 70), new(-115, -413, 70, 0)],
            Chest      = [new(-126, -141, 35, 60), new(-42, -101, 35, 35), new(5, -65, 50, 50), new(65, -100, 50, 35), new(-7, -145, 35, 60), new(-74, -194, 35, 0)],
            Tail       = [new(-497, -271, 35, 70), new(-363, -200, 35, 25), new(-342, -230, 35, 30), new(-388, -253, 50, 50), new(-390, -306, 35, 25), new(-415, -333, 35, 25), new(-420, -359, 35, 0)],
            Neck       = [new(-260, -179, 40, 50), new(-201, -151, 40, 50), new(-133, -189, 60, 40), new(-127, -242, 40, 40), new(-155, -291, 40, 60), new(-138, -383, 40, 30), new(-88, -326, 40, 8), new(-84, -202, 60, 0)],
            Beard      = [new(-74, -194, 50, 35), new(-126, -141, 50, 40), new(-42, -101, 50, 30), new(5, -65, 50, 30), new(65, -100, 50, 40), new(-33, -160, 50, 0)],
            Haunch     = [new(-501, -260, 50, 30), new(-463, -241, 50, 30), new(-416, -221, 50, 40), new(-373, -265, 50, 50), new(-460, -303, 0, 20), new(-436, -325, 50, 0)],
            Base       = [new(-194, -104, 0, 80), new(-191, -270, 0, 10), new(-161, -266, 80, 10), new(-178, -274, 80, 0)],
            Paint      = [new(-157, -91, 50, 50), new(-88, -59, 50, 50), new(-7, -76, 0, 40), new(24, -110, 50, 40), new(16, -141, 0, 10), new(3, -150, 80, 30), new(48, -172, 0, 0)];

        /// <summary>A piece of work for one person.</summary>
        private readonly record struct Task(int Stage, bool IsForCarpenter, Stop[] Way, int Time);

        private static readonly Task[] Tasks =
        [
            new(1, true, Paws, 500), new(2, true, Side, 700), new(3, true, Front, 400),
            new(4, false, SideClimb, 600), new(4, false, FrontClimb, 800), new(4, false, BackClimb, 400),
            new(5, false, SideClimb, 600), new(5, false, FrontClimb, 800), new(5, false, Ridge, 1200),
            new(6, false, FrontClimb, 800),
            new(7, false, Ridge, 1200), new(7, false, Chest, 650), new(7, true, BackBoards, 600),
            new(8, false, Chest, 650), new(8, false, Ridge, 1200),
            new(9, false, Chest, 650), new(10, false, Tail, 650), new(11, false, Neck, 900), new(12, false, Beard, 500), new(13, false, Haunch, 400),
            new(14, true, Base, 540), new(15, false, Paint, 450),
        ];

        /// <summary>The numbers of the tasks of a stage.</summary>
        internal static IEnumerable<int> TasksOf(int stage) => Enumerable.Range(0, Tasks.Length).Where(task => Tasks[task].Stage == stage);
        internal static bool IsForCarpenter(int task) => Tasks[task].IsForCarpenter;
        internal static int TimeFor(int task) => Tasks[task].Time;

        /// <summary>
        /// Where the one with this task is after some steps, in pixels from the corner of the cell on the left of the last piece,
        /// and the side he looks to if he is on his way to another place. He goes to the end of his way and back.
        /// </summary>
        internal static (int X, int Y, int? Side) PlaceIn(int task, int step)
        {
            const int left = 189, top = 123;
            var way = Tasks[task].Way;
            if (way.Length == 1) return (left + way[0].X, top + way[0].Y, null);
            for (int at = 0, turn = 1; ; at += turn)
            {
                var from = way[at];
                if (step < from.Work) return (left + from.X, top + from.Y, null);
                step -= from.Work;
                if (at + turn < 0 || at + turn >= way.Length) turn = -turn;
                var to   = way[at + turn];
                int walk = way[Math.Min(at, at + turn)].Walk;
                if (step < walk) return (left + from.X + (to.X - from.X) * step / walk, top + from.Y + (to.Y - from.Y) * step / walk, Obelisk.SideTo(to.X - from.X, to.Y - from.Y));
                step -= walk;
            }
        }
    }
}
