using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// A monument of Alexandria: the Pharos lighthouse, the Library or the Caesareum. Each stage of the works shows it from other
    /// files, and takes a mason with some sleds of stone and sometimes a carpenter, one of them at a time. Peasants clear the
    /// ground of the Library before.
    /// </summary>
    public sealed class AlexandrianMonument
    {
        /// <summary>What a trade has to do in a stage. The route is the one of the original.</summary>
        /// <param name="Time">In steps of the clock.</param>
        internal sealed record Task(int Stage, bool IsForCarpenter, int Time, string Route)
        {
            internal IReadOnlyList<Leg> Legs { get; } = LegsOf(Route);
            /// <summary>The legs that he may begin with, after an @ if it is not only the first one.</summary>
            internal IReadOnlyList<int> Starts { get; } = Route[0] == '@' ? Route[1..Route.IndexOf(' ')].Split(',').Select(int.Parse).ToArray() : [0];
        }

        /// <summary>Someone goes from a point to another, or stays there, and then goes on with one of the next legs.</summary>
        internal sealed record Leg(int From, int To, CliffAct Act, int Side, int Time, IReadOnlyList<int> Next);

        public int Type { get; private init; }
        public int Number { get; private init; }
        /// <summary>What it is worth for the rating of the monuments.</summary>
        public int Points { get; private init; }
        /// <summary>The sleds that a mason waits for before he begins.</summary>
        internal int Sleds { get; private init; }
        /// <summary>The start of the name of the messages about it.</summary>
        internal string Message { get; private init; } = "";
        internal bool IsOnRock { get; private init; }
        /// <summary>Its parts, from the cell that it is built with. The first one stands for the whole.</summary>
        internal IReadOnlyList<(int X, int Y, int Size)> Parts { get; private init; } = [];
        /// <summary>Where the workers come to, from the same cell.</summary>
        internal (int X, int Y) Door { get; private init; }
        /// <summary>The door is a cell of the monument, on the ground.</summary>
        internal bool OwnsDoor { get; private init; }
        /// <summary>What it takes from a stage on. It is marble if this does not say.</summary>
        private (int From, int Material)[] Materials { get; init; } = [];
        /// <summary>The first stage for masons. Before it, peasants clear the ground of each part.</summary>
        internal int FirstStage { get; private init; }
        /// <summary>The one of each part when it is put on the map.</summary>
        internal int StartStage => FirstStage == 0 ? 0 : 1;
        /// <summary>The part that the places of the workers are measured from.</summary>
        internal int Anchor { get; private init; }
        private Source[] Sources { get; init; } = [];
        /// <summary>What each part shows, if it is not an image of its own from the first stage on.</summary>
        private Look[]? Looks { get; init; }
        private Task[] Tasks { get; init; } = [];
        private (int X, int Y) Corner { get; init; }
        private (int X, int Y)[] Places { get; init; } = [];

        private const int FirstImage = 200;

        /// <summary>Files with the same images in other stages. Their names end in a number, but the first one may have none.</summary>
        /// <param name="From">The first stage of each one, or null if there is one for every stage.</param>
        private sealed record Source(string Name, int[]? From = null, bool IsFirstBare = false)
        {
            public string At(int stage)
            {
                int file = From == null ? stage + 1 : Math.Max(1, From.Count(first => stage >= first));
                return file == 1 && IsFirstBare ? Name : Name + file;
            }
        }

        /// <param name="From">The first stage that shows the image. Before it there is only bare ground.</param>
        /// <param name="Stake">The cell of the part with a stake until its ground is cleared, if any.</param>
        private sealed record Look(int Source, int Image, int From, (int X, int Y)? Stake = null);

        /// <summary>The last stage, when nobody works there any more.</summary>
        public int Finished => Tasks[^1].Stage + 1;
        /// <summary>From 0 to 100.</summary>
        public int ProgressOf(int stage) => FirstStage > 0 ? stage * 100 / Finished : (stage + 1) * 100 / (Finished + 1);
        public int MaterialAt(int stage) => Materials.LastOrDefault(each => stage >= each.From) is { Material: > 0 } found ? found.Material : BuildingCatalog.Marble;
        public bool Takes(int material) => Enumerable.Range(FirstStage, Finished - FirstStage).Any(stage => MaterialAt(stage) == material);
        internal Task? TaskFor(int stage, bool isForCarpenter) => Tasks.FirstOrDefault(task => task.Stage == stage && task.IsForCarpenter == isForCarpenter);

        // ---- Images.

        /// <summary>The files of a stage. The number of an image is the same in all those with one name, and the map knows which one it is.</summary>
        internal IEnumerable<(string Name, string File)> FilesAt(int stage) => Sources.Select(source => (source.Name, source.At(stage)));
        /// <summary>Null while the part shows only ground.</summary>
        internal GameImage? ImageAt(int part, int stage) => Looks == null ? new(Sources[0].At(stage), FirstImage + part)
            : Looks[part] is var look && stage >= look.From ? new(Sources[look.Source].At(stage), look.Image) : null;
        /// <summary>It marks some corners of the ground to clear.</summary>
        internal GameImage StakeImage => new(Sources[^1].At(0), FirstImage);
        internal bool HasStake(int part, (int X, int Y) cell) => Looks?[part].Stake == cell;
        public GameImage Rough => ImageAt(0, 0) ?? StakeImage;
        /// <summary>The name that its files share, if the file is of one of them.</summary>
        internal static string? SharedFile(string file) => All.SelectMany(each => each.Sources).FirstOrDefault(source => file.StartsWith(source.Name))?.Name;

        /// <summary>All that the works may show on the map.</summary>
        public static IEnumerable<GameImage> ImagesFor(IEnumerable<int> asked) => All.Where(each => asked.Contains(each.Number)).SelectMany(each =>
            Enumerable.Range(0, each.Finished + 1).SelectMany(stage => Enumerable.Range(0, each.Parts.Count).Select(part => each.ImageAt(part, stage))).OfType<GameImage>()
                .Concat(each.Looks == null ? [] : [each.StakeImage]).Distinct());

        // ---- Where the workers are.

        /// <summary>Where the one who does a task is after some steps, in pixels from the left corner of its anchor, and what he does there.</summary>
        internal (int X, int Y, CliffAct Act, int Side) PlaceIn(Task task, int step)
        {
            int leg = task.Starts[task.Stage % task.Starts.Count];
            for (int count = 1; step >= task.Legs[leg].Time; count++)
            {
                step -= task.Legs[leg].Time;
                var next = task.Legs[leg].Next;
                // The original picks any of them. This is the same each time that it is asked.
                leg = next[(count * 7 + count / 3 + task.Stage) % next.Count];
            }
            var (from, to) = (Places[task.Legs[leg].From], Places[task.Legs[leg].To]);
            int time = task.Legs[leg].Time;
            return (Corner.X + from.X + (to.X - from.X) * step / time, Corner.Y + from.Y + (to.Y - from.Y) * step / time, task.Legs[leg].Act, task.Legs[leg].Side);
        }

        /// <summary>Where a mason waits for the stone.</summary>
        internal (int X, int Y, CliffAct Act, int Side) WaitingPlace => (Corner.X + Places[0].X, Corner.Y + Places[0].Y, CliffAct.Wait, 0);

        // Each leg is written as from>to, a letter for what he does, the side that he looks to, *time, and the legs that may follow.
        private static Leg[] LegsOf(string route) => route.Split(' ').Where(leg => leg[0] != '@').Select(leg =>
        {
            var parts = leg.Split('>', '*', ':');
            var act   = parts[1].First(char.IsLetter);
            int at    = parts[1].IndexOf(act);
            return new Leg(int.Parse(parts[0]), int.Parse(parts[1][..at]), act switch
            {
                'w' => CliffAct.Walk,
                'c' => CliffAct.Climb,
                'b' => CliffAct.Build,
                'j' => CliffAct.Join,
                'm' => CliffAct.Measure,
                'x' => CliffAct.Wait,
                _   => CliffAct.Carve,
            }, int.Parse(parts[1][(at + 1)..]), int.Parse(parts[2]), parts[3].Split(',').Select(int.Parse).ToArray());
        }).ToArray();

        // ---- The numbers of the original.

        public static AlexandrianMonument Pharos { get; } = new()
        {
            Type = BuildingCatalog.Pharos, Number = 28, Points = 8, Sleds = 3, Message = "lighthouse", Sources = [new("LtHouse")], IsOnRock = true,
            Parts = [(0, 0, 6)], Door = (2, 6), OwnsDoor = true, Corner = (181, 115),
            Places =
            [
                (-118, -50), (-12, -15), (150, -90), (67, -119), (23, -150), (-161, -94), (-95, -127), (-9, -175), (50, -147), (-55, -128), (0, -149), (38, -138), (38, -88), (65, -53),
                (-7, 13), (54, -22), (-4, -64), (-12, -104), (-93, -55), (-61, -93), (-47, -162), (-21, -154), (-22, -85), (-47, -247), (-20, -231), (-34, -314), (-27, -357), (-59, -227),
                (-5, -207), (18, -61), (14, -53), (21, -111), (-40, -204), (0, -219), (-42, -279), (0, -287), (24, -311), (-42, -262), (-10, -235), (-20, -157), (-61, -173),
            ],
            Tasks =
            [
                new(0, false, 400, "0>1w2*60:1 1>2w0*90:2 2>3w6*40:3 3>3v6*50:4 3>4w6*30:5 4>4v6*50:5"),
                new(1, false, 400, "0>5w6*30:1 5>5v6*50:2 5>6w0*30:3 6>6v0*50:4 6>7w0*30:5 7>7v0*50:6 7>8w2*30:7 8>8v2*50:7"),
                new(2, false, 410, "0>9w0*40:1 9>9m6*50:2 9>10w0*30:3 10>10m0*50:4 10>11w2*25:5 11>11m0*50:6 11>12w3*30:7 12>13w2*30:8 13>13v2*50:8"),
                new(2, true, 300, "0>29w1*50:1,2 29>29j0*50:1,2 29>29b0*50:1,2"),
                new(3, false, 600, "0>14w2*50:1 14>15w0*40:2 15>16w6*30:3 16>17w7*20:4,5,6 17>17m0*50:5,4,6 17>17m6*50:6,4,5 17>17v0*50:7,4,5 17>17v6*50:7,4,5"),
                new(3, true, 350, "0>14w2*50:1 14>15w0*40:2 15>30w6*20:3 30>31c1*50:4,5 31>31j0*50:4,5 31>31b0*50:4,5"),
                new(4, false, 355, "0>18w1*10:1 19>20c1*60:2 20>20m0*50:3 20>21m0*50:4 21>21m0*50:5 21>22c1*60:6 22>22m0*50:6"),
                new(4, true, 600, "0>18w1*10:1 19>32c1*60:2 32>33w0*30:3,5,7 33>33j0*50:4,5,6 33>33b0*50:5,6,7 33>33j6*50:3,6,7 33>33b6*50:3,4,7 33>33j2*50:4,5,7 33>33b2*50:3,6,7"),
                new(5, false, 500, "0>18w1*10:1 19>23c1*100:2,3 23>23m0*50:3,2 23>24m0*50:4 24>24m0*50:4,3"),
                new(5, true, 500, "0>18w1*10:1 19>34c1*110:2 34>35w1*30:3,5,7 35>35j0*50:4,5,6 35>35b0*50:5,6,7 35>35j6*50:3,6,7 35>35b6*50:3,4,7 35>35j2*50:4,5,7 35>35b2*50:3,6,7"),
                new(6, false, 500, "0>18w1*10:1 19>25c1*120:2,3 25>25m0*50:2,3 25>25v0*50:2,3"),
                new(6, true, 500, "0>18w1*10:1 19>25c1*110:2 25>36w1*20:3,4 36>36j6*50:3,4 36>36b6*50:3,4"),
                new(7, false, 500, "0>18w1*10:1 19>26c1*130:2,3 26>26m0*50:2,3 26>26v0*50:2,3"),
                new(7, true, 500, "0>18w1*10:1 19>37c1*100:2 37>37j0*50:3 37>38j0*50:4 38>38j0*50:5 38>39c1*50:6 39>39j0*50:7 39>40j0*50:8 40>40j0*50:8"),
                new(8, false, 400, "0>18w1*10:1 19>27c1*100:2,3 27>27m0*50:3,3 27>27v0*50:4,3 27>28w2*30:5 28>28m0*50:6 28>28v0*50:6"),
            ],
        };

        public static AlexandrianMonument Library { get; } = new()
        {
            Type = BuildingCatalog.GreatLibrary, Number = 29, Points = 12, Sleds = 2, Message = "alex_library", FirstStage = 3, Anchor = 6,
            Materials = [(16, BuildingCatalog.Copper), (20, BuildingCatalog.Marble)],
            Sources =
            [
                new("LibMaina", [4, 7, 10, 13, 17]), new("LibMainb", [5, 8, 11, 14, 18]), new("LibMainc", [6, 9, 12, 15, 19]), new("LibExtra", [16, 20], IsFirstBare: true),
            ],
            Parts =
            [
                (-3, -4, 1), (2, -4, 1), (-3, -3, 6), (-2, 3, 4), (-2, -7, 4), (-3, 3, 1), (2, 3, 1), (-4, -2, 1), (3, -2, 1), (-5, -1, 2), (3, -1, 2), (-4, 1, 1), (3, 1, 1),
                (-5, 4, 3), (2, 4, 3), (-5, -7, 3), (2, -7, 3), (3, 2, 2), (-5, 2, 2), (-5, -4, 2), (3, -4, 2), (-5, 1, 1), (4, 1, 1), (-5, -2, 1), (4, -2, 1),
            ],
            Looks =
            [
                new(3, 223, 16), new(3, 225, 16), new(1, 200, 5), new(0, 200, 4), new(2, 200, 6), new(3, 204, 20), new(3, 204, 20), new(3, 204, 21), new(3, 204, 21),
                new(3, 215, 16), new(3, 217, 16), new(3, 206, 21), new(3, 206, 21), new(3, 201, 21, (0, 2)), new(3, 201, 21, (2, 2)), new(3, 219, 16, (0, 0)), new(3, 221, 16, (2, 0)),
                new(3, 202, 21), new(3, 202, 21), new(3, 211, 16), new(3, 213, 16), new(3, 205, 21), new(3, 205, 21), new(3, 207, 16), new(3, 209, 16),
            ],
            Door = (0, 7), Corner = (-52, 287),
            Places =
            [
                (-95, -230), (-91, -272), (-29, -318), (8, -262), (25, -290), (-61, -305), (62, -378), (101, -306), (133, -404), (225, -368), (-7, -359), (71, -284), (41, -395), (-6, -323), (230, -438), (276, -386),
                (307, -454), (260, -425), (250, -395), (316, -402), (270, -383), (270, -462), (-106, -294), (14, -266), (-1, -297), (-4, -330), (-20, -320), (-35, -228), (-37, -291), (11, -393), (30, -354), (119, -383),
                (119, -454), (122, -319), (162, -350), (174, -396), (243, -399), (253, -399), (269, -336), (112, -268), (342, -401), (346, -445), (289, -471), (254, -487), (209, -450), (391, -420), (-58, -225), (-47, -284),
                (-22, -288), (3, -299), (-23, -305), (125, -267), (123, -330), (169, -336), (211, -351), (-38, -356), (-30, -408), (274, -364), (270, -427), (308, -385), (305, -446), (396, -431), (310, -481), (256, -496),
                (149, -437), (167, -479), (191, -281), (225, -264), (435, -373), (372, -409), (405, -440), (267, -512), (224, -482), (180, -507), (-41, -407), (-12, -388), (-14, -247), (-23, -319), (62, -362), (43, -395),
                (100, -381), (183, -390), (232, -420), (188, -476), (139, -452), (86, -452), (256, -448), (352, -500), (319, -528), (-132, -280), (175, -285), (188, -327), (238, -303), (447, -414), (355, -446), (374, -464),
                (260, -516), (183, -554), (-40, -446), (10, -426), (-156, -281), (-153, -345), (-7, -207), (111, -208), (-18, -221), (-198, -274), (222, -284), (-54, -350), (-238, -329), (62, -174), (474, -387),            ],
            Tasks =
            [
                new(3, false, 500, "0>0x0*50:1 0>1w7*50:2 1>1v0*100:3 1>2w0*50:4 2>2v4*50:5 2>3w2*50:6 3>3v6*50:7 3>1v5*80:8 1>2v7*80:4"),
                new(4, false, 900, "0>0x0*50:1 0>104w1*50:2 104>7w0*75:4,5,4 6>8w0*50:11,7 7>6v7*90:9,9,9 7>9w0*50:12,8 8>6v5*70:9 8>9v4*150:8,8,12 9>7v6*150:10,4 6>6v2*75:3 7>7v7*75:5 8>8v3*50:6,7 9>9v5*50:8"),
                new(5, false, 750, "0>0x0*50:1 0>104w1*50:2 104>106w0*80:3 106>15w7*50:11,11,7 14>15w2*50:11,11,6 14>16w1*50:12,12,7 15>14w6*50:13,4,5 15>16v7*60:12,12,8 16>14v5*60:10,10,4 16>15v4*70:11,11,6 14>14v0*60:13,13,4 15>15v7*60:6,7 16>16v2*60:8,9 14>16v2*100:8,9,12"),
                new(6, false, 600, "0>0x0*50:1,2,2 0>1w7*50:10,15,4 0>104w1*50:3 104>3w0*50:12,17,7 1>5w0*50:14,19,20 2>5w5*30:19,14,20 2>4w2*50:13,18,8 3>4w7*50:18,13,9 4>2w6*50:16,11,5 4>3w4*50:12,12,17 1>1v2*50:4,15,15 2>2m4*50:5,6,16 3>3v6*50:7,17 4>4m4*50:8,18,9 5>5m2*50:19,20 1>5m6*100:14,19 2>5m3*75:19,14 3>4m6*75:8,13,9 4>2m4*75:5,11,6 5>1m2*75:4,10,4 5>2m3*75:16,11,6"),
                new(6, true, 400, "0>0x0*10:1 0>104w1*50:2 104>3w0*50:3 3>3b6*70:4 3>3j4*80:5 3>4w7*30:6 4>2w6*40:7 2>2b4*60:8 2>2j3*60:7"),
                new(7, false, 1100, "0>0x0*50:1 0>104w1*50:2 104>106w0*80:3 106>9m6*100:4 9>8v4*140:5 8>12m3*110:6 12>10m2*100:7 10>13v1*130:8 13>11m0*140:9 11>11x0*50:9"),
                new(7, true, 450, "0>0x0*10:1 0>104w1*50:2 104>106w0*100:3 106>9w7*50:7 9>8w6*50:5 8>8b4*50:6 8>8j4*50:6 9>9b5*50:8 9>9j5*50:4"),
                new(8, false, 900, "0>0x0*50:1 0>104w1*50:2 104>106w0*80:3 106>19w0*60:10 16>17w5*50:8 17>16w1*50:11,4,11 17>14w5*50:7 14>21m2*80:12,13 17>18c1*50:14 18>17c1*50:5,6 19>16m5*80:11,11,11 16>21v0*60:12,13 21>16m0*60:11,11,11 21>14v6*80:7 18>20m0*50:15,9,9 20>18m0*50:14"),
                new(8, true, 500, "0>0x0*10:1 0>104w1*50:2 104>106w0*80:3 106>19w0*60:4 19>19b0*60:5 19>19j0*80:4"),
                new(9, false, 700, "0>0x0*50:1 0>105w6*50:2 105>22w0*50:3 22>22m2*80:4 22>105w4*50:5 105>0w2*80:6 0>23w0*80:7 23>23v2*80:8 23>23m6*80:9 23>28w5*40:10 28>28v4*80:11 28>28m6*80:10"),
                new(9, true, 200, "0>0x0*10:1 0>27w1*30:2 27>27b0*80:3 27>27j0*80:2"),
                new(10, false, 1300, "0>0x0*50:1 0>105w7*40:2 105>29w0*100:3 29>29m2*80:4 29>30w2*30:5 30>30m6*80:6 30>33w2*30:7 33>33m3*100:8 33>31w7*50:9 31>32c1*50:10 32>32m7*80:11 32>31c1*50:12 31>34w2*50:13 34>35c0*50:14 35>35v0*100:15 35>35m0*150:14"),
                new(10, true, 750, "0>0x0*10:1 0>105w6*50:2 105>107w0*80:3 107>107b2*80:4 107>107j2*80:5 107>105w4*80:6 105>27w2*80:7 27>39w0*100:8 39>39b0*80:9 39>39j0*80:8"),
                new(11, false, 900, "0>0x0*50:1 0>104w1*50:2 104>106w0*80:3 106>40w0*60:4 40>40m6*50:5 40>45w0*50:6 45>41w6*50:7 41>41m4*50:8 41>42w6*60:9 42>42m4*50:10 42>43w5*40:11 43>43v2*50:12 43>43m2*50:13 43>44w4*50:14 44>44v2*50:15 44>44m2*50:14"),
                new(11, true, 800, "0>0x0*50:1 0>104w1*50:2 104>106w0*80:3 106>40w0*60:4 40>40b6*50:5 40>40j6*80:6 40>45w0*50:7 45>41w6*50:8 41>42w6*60:9 42>43w6*40:10 43>44w4*50:11 44>44b2*50:12 44>44j2*50:11"),
                new(12, false, 600, "0>0x0*50:1 0>46w1*30:2 46>47c1*50:3 47>48w0*30:4 48>49v0*50:5 49>47w4*30:6 47>50v7*100:7 50>50m0*60:8 50>50v7*60:7"),
                new(13, false, 1200, "0>0x0*50:1 0>104w2*60:2 104>51w0*80:3 51>52c1*80:4 52>53v7*80:5 53>54v7*80:6 54>53m6*80:7 53>52m6*80:8 52>51c1*80:9 51>104w4*80:10 104>0w6*60:11 0>105w6*60:12 105>55w0*80:13 55>56c1*80:14 56>56v1*80:15 56>56m1*80:14"),
                new(14, false, 1000, "0>0x0*50:1 0>104w1*50:2 104>106w0*80:3 106>57w0*60:4 57>58c1*60:5 58>58v6*50:6 58>57c1*60:7 57>59w0*30:8 59>60c1*60:9 60>60v6*50:10 60>59c1*60:11 59>61w0*50:12 61>62w6*50:13 62>62m4*60:14 62>63w6*30:15 63>63m2*40:16 63>64w4*50:17 64>65c0*60:18 65>65v2*50:19 65>65m2*50:18"),
                new(15, false, 1000, "0>0x0*50:1 0>104w1*50:2 104>66w0*80:3 66>66v0*50:4 66>67v2*60:5 67>68v0*200:6 68>69v6*70:6"),
                new(16, false, 760, "0>0x0*50:1 0>89w7*50:2 89>89v0*90:3 89>89m0*90:4 89>76w2*50:5 76>76v4*90:6 76>76m4*90:7 76>77c1*70:8 77>78v6*90:9 78>77v6*90:8"),
                new(17, false, 690, "0>0x0*50:1 0>76w0*50:2 76>77c1*70:3 77>78w0*60:4 78>79w7*30:5 79>80v0*80:6 80>81v7*80:7 81>82v6*80:8 82>83w6*30:9 83>84v6*80:10 84>85v7*80:10"),
                new(18, false, 580, "0>0x0*50:1 0>76w0*50:2 76>77c1*70:3 77>78w0*60:4 78>80w0*30:5 80>81w1*40:6 81>82w0*40:7 82>86w7*40:8 86>87v6*80:9 87>88w6*40:10 88>72v6*80:11 72>72x0*50:11"),
                new(19, false, 600, "0>0x0*50:1 0>104w1*50:2 104>90w0*80:3 90>91c1*50:4 91>92v0*80:5 92>93v6*130:6 93>94v0*80:7 94>95w0*20:8 95>95v4*80:8"),
                new(20, false, 430, "0>0x0*50:1 0>100w6*50:2 100>101v7*90:3 101>100w3*50:4 100>0w2*50:5 0>102w1*50:6 102>103v1*90:6"),
            ],
        };

        public static AlexandrianMonument Caesareum { get; } = new()
        {
            Type = BuildingCatalog.Caesareum, Number = 30, Points = 10, Sleds = 2, Message = "caesareum", Sources = [new("caesareum")], Materials = [(18, BuildingCatalog.Granite)],
            Parts = [(-7, -7, 5), (-7, -2, 5), (-7, 3, 5), (-2, -7, 5), (-2, -2, 5), (-2, 3, 5), (3, -7, 5), (3, -2, 5), (3, 3, 5)], Door = (1, 8), Corner = (154, 397),
            Places =
            [
                (-213, -84), (53, -265), (-19, -253), (68, -227), (45, -239), (-9, -265), (92, -243), (80, -280), (29, -289), (35, -312), (28, -210), (-61, -240), (95, -222), (90, -285),
                (16, -219), (32, -277), (6, -285), (-272, -298), (-203, -323), (-184, -247), (0, -404), (178, -303), (329, -228), (-29, -149), (102, -108), (219, -149), (-169, -219), (-276, -276),
                (-177, -333), (-43, -241), (-112, -285), (80, -214), (-67, -392), (287, -242), (315, -278), (96, -396), (-18, -444), (-136, -387), (-262, -325), (-184, -270), (-32, -149), (-32, -188),
                (99, -123), (246, -195), (350, -239), (210, -245), (-13, -356), (151, -281), (-212, -176), (-95, -176), (-158, -134), (-78, -297), (121, -214), (-208, -178), (-145, -121), (-185, -308),
                (-90, -355), (-12, -386), (42, -360), (113, -278), (104, -240), (61, -209), (-13, -229), (-121, -349), (-51, -358), (86, -109),
            ],
            Tasks =
            [
                new(0, false, 700, "@0,1,2 0>1w0*200:3 0>2w0*160:4 0>3w0*160:5 1>1v0*100:6,7 2>2v0*100:8,9 3>3v0*100:10,11 1>2w5*30:4 1>3w3*25:5 2>1w1*30:3 2>3w1*30:5 3>1w7*25:3 3>2w5*30:4"),
                new(1, false, 700, "@0,1,2 0>1w0*200:3 0>2w0*160:4 0>3w0*160:5 1>1v0*100:6,7 2>2v0*100:8,9 3>3v0*100:10,11 1>2w5*30:4 1>3w3*25:5 2>1w1*30:3 2>3w1*30:5 3>1w7*25:3 3>2w5*30:4"),
                new(2, true, 400, "0>59w0*200:1,2 59>59b6*25:1,2 59>59j6*25:1,2"),
                new(2, false, 700, "@0,1,2 0>1w0*200:3 0>2w0*160:4 0>3w0*160:5 1>1v0*100:6,7 2>2v0*100:8,9 3>3v0*100:10,11 1>2w5*30:4 1>3w3*25:5 2>1w1*30:3 2>3w1*30:5 3>1w7*25:3 3>2w5*30:4"),
                new(3, true, 400, "0>60w0*180:1,2 60>60b6*25:1,2 60>60j6*25:1,2"),
                new(3, false, 600, "0>4w0*150:7,8 5>4v0*30:7,8 5>4m0*30:7,8 5>5m0*30:1,2,4 5>5v0*30:1,2,3 4>5v0*30:3,4 4>5m0*30:3,4 4>4m0*30:5,6,8 4>4v0*30:5,6,7"),
                new(4, true, 400, "0>61w0*160:1,2 61>61b6*25:1,2 61>61j6*25:1,2"),
                new(4, false, 700, "0>6w0*160:1 6>7c0*30:2,3 7>8w5*30:4,6 7>9w6*30:5,7 8>9w7*25:7 9>8w3*25:6 8>8v3*50:6,4 9>9v7*50:5,7"),
                new(5, true, 300, "0>62w0*140:1,2 62>62b0*25:1,2 62>62j0*25:1,2"),
                new(5, false, 400, "@0,1 0>10w0*140:4 0>11w0*140:5 10>11w6*30:5 11>10w2*30:4 10>10v0*30:4,2 11>11v0*30:5,3"),
                new(6, true, 300, "0>62w0*140:1,2 62>62b0*25:1,2 62>62j0*25:1,2"),
                new(6, false, 725, "0>12w0*140:1 12>13c0*25:3 13>12c0*25:7 13>13v6*50:2 14>15c1*25:14 15>14c1*25:8 16>16v0*50:15 12>14w5*30:4 14>17w5*90:9 17>17v0*50:10 17>18w0*25:11 18>18v0*50:12 18>19w3*25:13 19>19v3*50:16 15>16w5*10:6 16>15w1*10:5 0>0x0*45:0"),
                new(7, false, 560, "0>20w0*200:1 20>20v0*50:2 20>21w2*80:3 21>21v0*50:4 21>22w2*80:5 22>22v0*50:6 0>0x0*45:0"),
                new(8, false, 600, "0>23w0*100:7 23>24w2*50:8 23>25w1*50:9 24>23w6*50:7 24>25w0*50:9 25>23w5*50:7 25>24w4*50:8 23>23v0*50:1,2 24>24v0*50:3,4 25>25v0*50:5,6"),
                new(9, false, 600, "0>26w7*100:7 26>27w6*30:8 26>28w7*40:9 27>26w2*30:7 27>28w0*30:9 28>26w3*40:7 28>27w4*30:8 26>26v0*50:1,2 27>27v0*50:3,4 28>28v0*50:5,6"),
                new(9, true, 400, "0>63w7*140:1,2 63>63b6*25:1,2 63>63j6*25:1,2"),
                new(10, false, 400, "0>29w0*100:1 29>30w6*50:2 30>32w0*50:3 32>32v0*100:3"),
                new(10, true, 400, "0>29w0*100:1 29>30w6*40:2 30>64w0*40:3,4 64>64b6*25:3,4 64>64j6*25:3,4"),
                new(11, false, 700, "0>29w0*100:1 29>30w6*50:2 30>20w0*50:3 20>20v0*50:4 20>21w2*50:5 21>21v2*50:6 21>22w2*50:7 22>22v2*50:8 22>25w4*50:9 25>25v4*50:10 25>24w4*50:11 24>24v4*50:11"),
                new(11, true, 400, "0>65w1*100:1,2 65>65b1*25:1,2 65>65j1*25:1,2"),
                new(12, false, 525, "0>29w0*100:1 29>55w6*55:2 55>55m6*50:3 55>56w0*40:4 56>56m6*50:5 56>57w0*40:6 57>57m0*50:7 57>58w2*40:8 58>58m0*50:8"),
                new(13, false, 600, "0>40w0*100:1 40>41c1*30:2 41>42w2*50:3 42>42v2*50:4 42>43w0*50:5 43>43v0*50:6 43>44w0*50:7 44>44v0*50:7"),
                new(14, false, 500, "0>29w0*110:1 29>30w6*50:2 30>30m5*50:3 30>31w2*110:4 31>45w0*50:5 45>45m1*50:5"),
                new(15, false, 600, "0>29w0*110:1 29>30w6*50:2 30>46w0*60:3 46>46m7*75:4 46>30w4*60:5 30>31w2*110:6 31>47w0*60:7 47>47m7*50:7"),
                new(16, false, 500, "0>48w7*35:7 48>49w1*60:8 48>50w2*40:9 49>48w5*60:7 49>50w4*40:9 50>48w6*40:7 50>49w0*40:8 48>48v0*50:1,2 49>49v0*50:3,4 50>50v0*50:5,6"),
                new(17, false, 500, "0>29w0*110:1 29>51w6*40:2 51>51v0*50:3 51>29w2*40:4 29>52w1*60:5 52>52v0*50:5"),
                new(18, false, 550, "0>53w7*30:1 53>53v6*50:2 53>53m6*50:3 53>53v6*50:4 53>53m6*50:5 53>54w2*40:6 54>54v2*50:7 54>54m2*50:8 54>54v2*50:9 54>54m2*50:9"),
            ],
        };

        public static IReadOnlyList<AlexandrianMonument> All { get; } = [Pharos, Library, Caesareum];
        public static AlexandrianMonument? OfType(int type) => All.FirstOrDefault(each => each.Type == type);
        public static AlexandrianMonument? Numbered(int number) => All.FirstOrDefault(each => each.Number == number);
    }
}
