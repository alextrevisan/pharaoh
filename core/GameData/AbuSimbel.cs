using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>A part of Abu Simbel: its place from the cell that it is built with, its size, and its first image, with a step after it for each time that it changes.</summary>
    internal readonly record struct CliffPart(int X, int Y, int Size, int Image);

    /// <summary>
    /// The temple of Abu Simbel, which is cut into a cliff. Everything goes in one order, a piece of work after the other:
    /// carpenters put up twelve scaffolds in three columns, and masons cut the giants behind them while other carpenters take
    /// the scaffolds down again.
    /// </summary>
    public static class AbuSimbel
    {
        public const int Type = 230, Number = 37, Points = 48;
        internal const string Archive = "AbuSimbel";
        internal const int Scaffolds = 12, Columns = 3;
        /// <summary>Its images, two for each look: the other one is for a map that is turned.</summary>
        private const int FirstImage = 200, Images = 70, Turns = 2;

        /// <summary>The first one stands for the whole.</summary>
        internal static IReadOnlyList<CliffPart> Parts { get; } =
        [
            new(1, 7, 3, 258), new(1, -11, 3, 261), new(-5, 4, 3, 262), new(-5, 1, 3, 262), new(-5, -2, 3, 262), new(-5, -5, 3, 262), new(-5, -8, 3, 262), new(-2, 7, 3, 264),
            new(-2, -11, 3, 263), new(-5, 7, 3, 259), new(-5, -11, 3, 260), new(-2, -2, 3, 224), new(1, -2, 3, 238), new(4, -2, 3, 252), new(-2, 1, 6, 204), new(-2, -8, 6, 204),
        ];
        /// <summary>The part before the cliff, on free ground.</summary>
        internal const int Terrace = 13;
        private const int Gate = 11, Steps = 12, SouthGiants = 14, NorthGiants = 15;
        /// <summary>Where the workers come to, from the cell that it is built with.</summary>
        internal static (int X, int Y) Door => (7, -1);

        internal static GameImage ImageOf(int part, int step) => new(Archive, Parts[part].Image + Turns * step);
        public static GameImage Rough => ImageOf(SouthGiants, 0);
        /// <summary>All that it may show on the map.</summary>
        public static IEnumerable<GameImage> ImagesFor(IEnumerable<int> asked) =>
            !asked.Contains(Number) ? [] : Enumerable.Range(FirstImage, Images).Select(index => new GameImage(Archive, index)).Concat(Cliffs.Images);

        // ---- The works, with the numbers of the original.

        /// <summary>
        /// A piece of work for one person, who puts up or takes down a scaffold, or gives a part its next look. There is one
        /// for each stage of the whole.
        /// </summary>
        /// <param name="Time">In steps of the clock.</param>
        /// <param name="Column">The one that he climbs.</param>
        /// <param name="From">The level where he starts.</param>
        /// <param name="Level">The level where he works.</param>
        private readonly record struct Task(int Scaffold, bool IsForCarpenter, bool Raises, int Part, int Time, int Column, int From, int Level, Round Round);

        /// <summary>What someone does while he goes to a place, and how long it takes.</summary>
        /// <param name="Up">Levels over the one where he works.</param>
        private readonly record struct Leg(int Up, int Place, CliffAct Act, int Time);

        /// <summary>All that someone does where he works. From some leg on he does it again and again.</summary>
        private sealed record Round(int Again, params Leg[] Legs);

        private static readonly Round
            LowScaffold  = new(0, new(0, 0, CliffAct.Build, 80), new(0, 0, CliffAct.Join, 80)),
            HighScaffold = new(0, new(0, 0, CliffAct.Build, 80), new(0, 0, CliffAct.Join, 100)),
            Along  = new(1, new(0, 0, CliffAct.Measure, 40), new(0, 1, CliffAct.Measure, 40), new(0, 2, CliffAct.Measure, 70), new(0, 0, CliffAct.Carve, 40)),
            Back   = new(1, new(0, 0, CliffAct.Measure, 40), new(0, 2, CliffAct.Measure, 40), new(0, 1, CliffAct.Measure, 70), new(0, 0, CliffAct.Carve, 40)),
            Short  = new(1, new(0, 0, CliffAct.Measure, 40), new(0, 1, CliffAct.Measure, 40), new(0, 1, CliffAct.Measure, 70), new(0, 0, CliffAct.Carve, 40)),
            Far    = new(1, new(0, 0, CliffAct.Measure, 40), new(0, 2, CliffAct.Measure, 40), new(0, 5, CliffAct.Measure, 70), new(0, 0, CliffAct.Carve, 40)),
            Inside = new(2, new(0, 3, CliffAct.Walk, 30), new(0, 3, CliffAct.Measure, 40), new(0, 4, CliffAct.Measure, 40), new(0, 3, CliffAct.Carve, 70)),
            Above  = new(2, new(1, 3, CliffAct.Walk, 30), new(1, 3, CliffAct.Measure, 40), new(1, 4, CliffAct.Measure, 40), new(1, 3, CliffAct.Carve, 70)),
            Ledge  = new(1, new(1, 0, CliffAct.Measure, 40), new(1, 1, CliffAct.Measure, 40), new(1, 0, CliffAct.Carve, 40)),
            Niche  = new(1, new(1, 3, CliffAct.Measure, 40), new(1, 4, CliffAct.Measure, 40), new(1, 3, CliffAct.Carve, 40)),
            Foot   = new(0, new(0, 0, CliffAct.Measure, 40), new(0, 0, CliffAct.Carve, 40)),
            Floor  = new(0, new(1, 0, CliffAct.Carve, 50), new(0, 0, CliffAct.Carve, 50));

        private const int Ground = -1;
        // The scaffolds of a column stand one on top of the other, and all but the lowest are two levels high.
        private static int LevelOf(int row) => row <= 0 ? row : row * 2 - 1;
        private static Task Lower(int scaffold, int time)
        {
            var (row, column) = ((scaffold - 1) / Columns, (scaffold - 1) % Columns);
            return new(scaffold, true, false, 0, time, column, Ground, LevelOf(row), row == 0 ? LowScaffold : HighScaffold);
        }
        // Whoever puts one up is already on the one below.
        private static Task Raise(int scaffold, int time) => Lower(scaffold, time) with { Raises = true, From = LevelOf((scaffold - 1) / Columns - 1) };
        private static Task Cut(int part, int time, int column, int level, Round round) => new(0, false, false, part, time, column, Ground, level, round);

        private static readonly Task[] Tasks =
        [
            Raise(1, 200), Raise(4, 200), Raise(7, 250), Raise(10, 300), Raise(2, 170), Raise(5, 200), Raise(8, 250), Raise(11, 300), Raise(3, 300), Raise(6, 300), Raise(9, 350), Raise(12, 400),
            Cut(SouthGiants, 1550, 0, 7, Along), Cut(Steps, 1000, 1, 7, Along), Cut(Gate, 950, 1, 6, Above), Cut(NorthGiants, 1050, 2, 7, Along),
            Lower(10, 500), Cut(SouthGiants, 1050, 0, 6, Back), Lower(11, 500), Cut(Steps, 1200, 1, 5, Short),
            Lower(8, 400), Cut(Gate, 1100, 1, 3, Inside), Lower(12, 500), Cut(NorthGiants, 1000, 2, 5, Back),
            Lower(7, 400), Cut(SouthGiants, 1000, 0, 3, Back), Cut(Steps, 900, 1, 2, Back), Lower(9, 300), Cut(NorthGiants, 1000, 2, 3, Back), Cut(SouthGiants, 1200, 0, 2, Far),
            Cut(Gate, 900, 1, 2, Inside with { Again = 1 }), Cut(NorthGiants, 400, 2, 2, Back), Lower(4, 300), Cut(SouthGiants, 500, 0, 1, Back), Lower(5, 300), Cut(Steps, 800, 1, 1, Back),
            Lower(6, 300), Cut(NorthGiants, 900, 2, 1, Back), Lower(1, 300), Cut(SouthGiants, 900, 0, 0, Foot), Lower(2, 200), Cut(Gate, 500, 1, 0, Above), Cut(Steps, 500, 1, 0, Ledge),
            Cut(Terrace, 400, 1, Ground, Floor), Cut(Gate, 350, 1, 0, Above), Lower(3, 200), Cut(NorthGiants, 700, 2, 0, Foot), Cut(SouthGiants, 300, 0, 0, Foot),
            Cut(Steps, 400, 1, 0, Niche), Cut(Gate, 300, 1, 0, Above), Cut(NorthGiants, 500, 2, 0, Foot), Cut(SouthGiants, 400, 0, 0, Foot), Cut(NorthGiants, 300, 2, 0, Foot),
            Cut(SouthGiants, 300, 0, 0, Foot), Cut(NorthGiants, 600, 2, 0, Foot), Cut(Terrace, 400, 1, Ground, Floor),
        ];
        internal static int Finished => Tasks.Length;
        /// <summary>From 0 to 100.</summary>
        public static int ProgressOf(int stage) => stage * 100 / Finished;
        internal static bool IsForCarpenter(int stage) => Tasks[stage].IsForCarpenter;
        internal static int TimeFor(int stage) => Tasks[stage].Time;
        /// <summary>The scaffold that a stage changes, from 0, and whether it stands after that. Null if it changes a part.</summary>
        internal static (int Scaffold, bool Stands)? ScaffoldOf(int stage) => Tasks[stage] is { Scaffold: > 0 } task ? (task.Scaffold - 1, task.Raises) : null;
        /// <summary>The part that a stage changes, if it does not change a scaffold.</summary>
        internal static int PartOf(int stage) => Tasks[stage].Part;

        // ---- Where things are, in pixels from the corner of the first part.

        private static readonly (int X, int Y)[] ColumnPlaces = [(0, 0), (158, -79), (297, -145)], RowPlaces = [(0, 0), (0, -60), (-15, -170), (-35, -285)],
            LevelPlaces  = [(272, -7), (272, -68), (272, -132), (259, -177), (249, -237), (239, -287), (229, -347), (199, -397)],
            Boards       = [(0, 0), (-40, 20), (40, -20), (-80, -30), (-120, -10), (-40, -50)];
        private static readonly (int X, int Y) FreeGround = (512, -30);

        internal static RampImage ScaffoldAt(int scaffold)
        {
            const int straight = 266, leaning = 268, lowRows = 2, left = 243, top = -99, rowsBefore = 0;
            var (column, row) = (ColumnPlaces[scaffold % Columns], RowPlaces[scaffold / Columns]);
            return new RampImage(new GameImage(Archive, scaffold / Columns < lowRows ? straight : leaning), left + column.X + row.X, top + column.Y + row.Y, rowsBefore);
        }

        // From the west, from the corner of the part across the door. From the other sides the cliff hides them.
        private static readonly (int X, int Y)[] PlacesFromWest = [(-411, -247), (-253, -171), (-114, -101), (-411, -307), (-253, -231), (-114, -161), (-396, -417), (-238, -341), (-99, -271), (-376, -532), (-218, -456), (-79, -386)];

        /// <summary>The same when the view is turned, and the part whose corner it is from. Null if it is out of sight.</summary>
        internal static (int Part, RampImage Image)? ScaffoldAt(int scaffold, int turn)
        {
            const int fromWest = 3;
            var usual = ScaffoldAt(scaffold);
            return turn switch
            {
                0        => (0, usual),
                fromWest => (1, usual with { Image = usual.Image with { Index = usual.Image.Index + 1 }, X = PlacesFromWest[scaffold].X, Y = PlacesFromWest[scaffold].Y }),
                _        => null,
            };
        }

        private static (int X, int Y) PlaceAt(int column, int level, int place) => level == Ground ? FreeGround
            : (LevelPlaces[level].X + ColumnPlaces[column].X + Boards[place].X, LevelPlaces[level].Y + ColumnPlaces[column].Y + Boards[place].Y);

        /// <summary>Where the one who works on a stage is after some steps, what he does there and the side that he looks to.</summary>
        internal static (int X, int Y, CliffAct Act, int Side) PlaceIn(int stage, int step)
        {
            const int south = 5, west = 6, east = 2, carpenterClimb = 60, masonClimb = 50, middleWalk = 30;
            var task  = Tasks[stage];
            var at    = PlaceAt(task.Column, task.From, 0);
            int climb = task.IsForCarpenter ? carpenterClimb : masonClimb;
            for (int level = task.From + 1; level <= task.Level; level++)
            {
                bool isWalk = level == 0;
                if (Go(PlaceAt(task.Column, level, 0), isWalk && task.Column == 1 ? middleWalk : climb) is { } there) return (there.X, there.Y, isWalk ? CliffAct.Walk : CliffAct.Climb, isWalk ? south + task.Column : 0);
            }
            for (int i = 0; ; i = i + 1 < task.Round.Legs.Length ? i + 1 : task.Round.Again)
            {
                var leg = task.Round.Legs[i];
                if (Go(PlaceAt(task.Column, task.Level + leg.Up, leg.Place), leg.Time) is { } there) return (there.X, there.Y, leg.Act, task.Level + leg.Up == Ground ? east : west);
            }

            // Where he is on the way there, or null if he has arrived.
            (int X, int Y)? Go((int X, int Y) to, int time)
            {
                var from = at;
                if (step < time) return (from.X + (to.X - from.X) * step / time, from.Y + (to.Y - from.Y) * step / time);
                step -= time;
                at    = to;
                return null;
            }
        }
    }

    /// <summary>What the workers of Abu Simbel and of the monuments of Alexandria do.</summary>
    internal enum CliffAct { Walk, Climb, Build, Join, Measure, Carve, Wait }
}
