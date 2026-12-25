using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// A monument of Alexandria: the Pharos lighthouse or the Caesareum. Each stage of the works shows all of it from another
    /// file, and takes a mason with some sleds of stone and sometimes a carpenter, one of them at a time.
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
        /// <summary>The stage that takes granite and not marble, if any.</summary>
        private int GraniteStage { get; init; } = -1;
        private string File { get; init; } = "";
        private Task[] Tasks { get; init; } = [];
        private (int X, int Y) Corner { get; init; }
        private (int X, int Y)[] Places { get; init; } = [];

        private const int FirstImage = 200;

        /// <summary>The last stage, when nobody works there any more.</summary>
        public int Finished => Tasks[^1].Stage + 1;
        /// <summary>From 0 to 100.</summary>
        public int ProgressOf(int stage) => (stage + 1) * 100 / (Finished + 1);
        public int MaterialAt(int stage) => stage == GraniteStage ? BuildingCatalog.Granite : BuildingCatalog.Marble;
        public bool Takes(int material) => material == BuildingCatalog.Marble || material == BuildingCatalog.Granite && GraniteStage >= 0;
        internal Task? TaskFor(int stage, bool isForCarpenter) => Tasks.FirstOrDefault(task => task.Stage == stage && task.IsForCarpenter == isForCarpenter);

        // ---- Images.

        /// <summary>The number of an image is the same for all the stages, and the map knows the file.</summary>
        internal string FileAt(int stage) => $"{File}{stage + 1}";
        internal GameImage ImageAt(int part, int stage) => new(FileAt(stage), FirstImage + part);
        public GameImage Rough => ImageAt(0, 0);
        /// <summary>The name that its files share, if the file is of one of them.</summary>
        internal static string? SharedFile(string file) => All.FirstOrDefault(each => file.StartsWith(each.File))?.File;
        internal bool Has(GameImage image) => image.Archive.StartsWith(File);

        /// <summary>All that the works may show on the map.</summary>
        public static IEnumerable<GameImage> ImagesFor(IEnumerable<int> asked) => All.Where(each => asked.Contains(each.Number)).SelectMany(each =>
            Enumerable.Range(0, each.Finished + 1).SelectMany(stage => Enumerable.Range(0, each.Parts.Count).Select(part => each.ImageAt(part, stage))));

        // ---- Where the workers are.

        /// <summary>Where the one who does a task is after some steps, in pixels from the left corner of the first part, and what he does there.</summary>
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
            Type = BuildingCatalog.Pharos, Number = 28, Points = 8, Sleds = 3, Message = "lighthouse", File = "LtHouse", IsOnRock = true,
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

        public static AlexandrianMonument Caesareum { get; } = new()
        {
            Type = BuildingCatalog.Caesareum, Number = 30, Points = 10, Sleds = 2, Message = "caesareum", File = "caesareum", GraniteStage = 18,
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

        public static IReadOnlyList<AlexandrianMonument> All { get; } = [Pharos, Caesareum];
        public static AlexandrianMonument? OfType(int type) => All.FirstOrDefault(each => each.Type == type);
        public static AlexandrianMonument? Numbered(int number) => All.FirstOrDefault(each => each.Number == number);
    }
}
