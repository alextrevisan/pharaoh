using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// How the city looks when the player turns the view. Nothing changes in the map: only where each cell goes and which image
    /// it shows. The turns are quarters to the right: after one of them, the east of the map is at the top right, where the
    /// north was.
    /// </summary>
    public static class Turning
    {
        public const int Turns = 4;

        private const string General = "Pharaoh_General", Land = "Pharaoh_Terrain", Expansion = "Expansion";

        /// <summary>Any number of turns, to either side, as one from 0 to 3.</summary>
        public static int Normal(int turn) => (turn % Turns + Turns) % Turns;

        /// <summary>Where a cell of a map of this size goes in the view.</summary>
        public static (int X, int Y) ToView(int x, int y, int size, int turn) => turn switch
        {
            1 => (y, size - 1 - x),
            2 => (size - 1 - x, size - 1 - y),
            3 => (size - 1 - y, x),
            _ => (x, y),
        };

        /// <summary>The same for a point, that may be between cells.</summary>
        public static (float X, float Y) ToView(float x, float y, int size, int turn) => turn switch
        {
            1 => (y, size - 1 - x),
            2 => (size - 1 - x, size - 1 - y),
            3 => (size - 1 - y, x),
            _ => (x, y),
        };

        /// <summary>The cell of the map that is in a cell of the view.</summary>
        public static (int X, int Y) FromView(int x, int y, int size, int turn) => ToView(x, y, size, Normal(-turn));
        public static (float X, float Y) FromView(float x, float y, int size, int turn) => ToView(x, y, size, Normal(-turn));

        /// <summary>One of the eight directions, clockwise from the north, as it is seen.</summary>
        public static int Direction(int direction, int turn) => (direction - 2 * turn) & 7;

        /// <summary>From the cell of a square piece that is on its left in the map to the one that is there in the view.</summary>
        public static (int X, int Y) LeftOf(int x, int y, int size, int turn) => turn switch
        {
            1 => (x, y - size + 1),
            2 => (x + size - 1, y - size + 1),
            3 => (x + size - 1, y),
            _ => (x, y),
        };

        /// <summary>The same for what a cell shows. A wall depends on those that are beside it.</summary>
        public static GameImage Of(CityMap map, int x, int y, GameImage image, int turn) =>
            turn != 0 && Walls.Is(image) ? Walls.ImageFor(map, (x, y), turn) : Of(image, turn);

        /// <summary>The cells beside these that may look different when these change.</summary>
        public static IEnumerable<(int X, int Y)> WallsBeside(CityMap map, IEnumerable<(int X, int Y)> cells) => Walls.Beside(map, cells);

        /// <summary>The image that stands for another one after some turns: itself, if it looks the same from every side.</summary>
        public static GameImage Of(GameImage image, int turn)
        {
            if (turn > 0 && Faces.TryGetValue(image, out var faces)) return faces[turn - 1];
            for (int i = 0; i < turn; i++)
                if (Next.TryGetValue(image, out var next)) image = next;
                else break;
            return image;
        }

        /// <summary>These images and all those that they turn into.</summary>
        public static IEnumerable<GameImage> WithTurned(IEnumerable<GameImage> images) =>
            images.SelectMany(image => Enumerable.Range(0, Turns).Select(turn => Of(image, turn))).Distinct();

        // What each image turns into after a quarter to the right.
        private static readonly Dictionary<GameImage, GameImage> Next = new();
        // For what does not go round: the images after one, two and three quarters.
        private static readonly Dictionary<GameImage, GameImage[]> Faces = new();

        static Turning()
        {
            OfLand();
            OfBuildings();
            OfComplexes();
            foreach (string file in MonumentPlan.All.Select(plan => plan.Archive).Distinct()) OfMonument(file);
            OfOtherMonuments();
            OfTombs();
            OfAbuSimbel();
        }

        private static void OfLand()
        {
            foreach (int first in new[] { DeepShore, FloodShore }) Shores(first);
            Cracks(459);
            foreach (int first in new[] { 822, 826, 830, 834, 838, 846, 850, 854, 858 }) Sides(Land, first); // what stands on a shore
            foreach (int first in new[] { 728, 744 }) Sides(Land, first, 4); // what the editor of maps puts on the ground
            foreach (int first in new[] { 764, 770, 774 }) Sides(Land, first);
            Sides(Land, 784, 3);
            Cycle(Land, 862, 865, 864, 867); // the ends of a bridge, and its middle
            Cycle(Land, 863, 866);
            Edges(916, 924); // the grass by the floodplain
            Sides(Land, 930, 6, 4);
            for (int i = 0; i < 6; i++) // these look like corners of it
                Next[new GameImage(Land, 934 + i / 2 * 6 + i % 2)] = new GameImage(Land, 924 + (2 + i / 2 + i % 2 - 1) % Turns);
            foreach (int first in new[] { 952, 1237, 1241 }) Sides(Land, first);
            Roads(956);
            foreach (int first in new[] { 974, 978, 990, 994, 998 }) Sides(Land, first); // the paved ones have more shapes
            Cycle(Land, 982, 989, 988, 987);
            Cycle(Land, 986, 985, 984, 983);
            Cycle(Land, 1002, 1003);
            Roads(1005);
            Sides(Land, 1018);
            Roads(1349);
            for (int frame = 0; frame < 6; frame++) Edges(1043 + 15 * frame, 1051 + 15 * frame, 1055 + 15 * frame);
            Edges(1133, 1141);
            Edges(1245);
            Channels();
        }

        // The shores of the deep water and those of the flood have the same shapes in the same order.
        private const int DeepShore = 379, FloodShore = 1157;
        private static void Shores(int first)
        {
            Sides(Land, first + 8, 4);
            Sides(Land, first + 24, 4);
            Pairs(first + 40, 2);
            Sides(Land, first + 44);
            Pairs(first + 48, 1);
            foreach (int shape in new[] { 50, 54, 58, 75 }) Sides(Land, first + shape);
            Sides(Land, first + 63, 3);
        }

        // By the sides where the crack goes on.
        private static void Cracks(int first)
        {
            Pairs(first, 4);
            Sides(Land, first + 8, 2);
            for (int look = 0; look < 2; look++) Cycle(Land, first + 16 + look, first + 22 + look, first + 18 + look, first + 20 + look);
            Sides(Land, first + 25);
        }

        // Straight, with one end, in a corner and with three ends.
        private static void Roads(int first)
        {
            Pairs(first, 1);
            foreach (int shape in new[] { 4, 8, 13 }) Sides(Land, first + shape);
        }

        // The eight that go round come first, and then the corners that face the other way.
        private static void Edges(int first, int corners = 0, int pair = 0)
        {
            Sides(Land, first, 2);
            if (corners != 0) Sides(Land, corners);
            if (pair != 0) Pairs(pair, 1);
        }

        // The ditches: full and dry, over the ground and over mud, and those under a road.
        private static void Channels()
        {
            foreach (int water in new[] { 1253, 1301 })
            {
                foreach (int ground in new[] { 0, 21 })
                {
                    Pairs(water + ground, 1);
                    foreach (int shape in new[] { 2, 6, 10 }) Sides(Land, water + ground + shape);
                    Pairs(water + ground + 15, 1);
                }
                Pairs(water + 42, 1);
            }
        }

        private static void OfBuildings()
        {
            for (int first = 2296; first < 2320; first += Turns) Sides(General, first); // statues
            for (int first = 818; first < 842; first += Turns) Sides(Expansion, first);
            for (int first = 2324; first < 2334; first += 2) Cycle(General, first, first + 1); // the towers of a gatehouse
            Cycle(General, 2334, 2335, 2336, 2337);
            Sides(General, 2370);
            foreach (var (first, side) in new[] { (2376, 2), (2380, 3), (2389, 4), (2405, 5) }) Square(General, first, side); // the floors of the venues
            Cycle(General, 1095, 1098, 1096, 1097); // the band
            Cycle(Expansion, 740, 743, 746, 749); // the walls of the cliffs, that have some looks each
            Cycle(Expansion, 741, 744, 747, 750);
            Cycle(Expansion, 742, 745, 748, 751);
            for (int look = 0; look < 3; look++)
            {
                Cycle(Expansion, 752 + look, 755 + look, 758 + look, 761 + look);
                Cycle(Expansion, 812 + look, 815 + look);
            }
            for (int look = 0; look < 6; look++) Cycle(Expansion, 764 + look, 770 + look, 776 + look, 782 + look);
        }

        private static void OfComplexes()
        {
            foreach (string file in GameImage.Complexes)
            {
                // The first hall, the last one and the one between them, along the map and across it.
                for (int part = 0; part < 3; part++)
                {
                    Cycle(file, 200 + part, 215 + part, 212 + part, 203 + part);
                    Cycle(file, 206 + part, 209 + part);
                }
                Cycle(file, 218, 219);
                Cycle(file, 220, 221);
                Sides(file, 226);
                Cycle(file, 230, 237, 235, 232);
                Cycle(file, 231, 236, 234, 233);
            }
        }

        // The blocks of a layer have first the four corners and then the four sides, all of them the other way round.
        private static void OfMonument(string file)
        {
            const int blocks = 192, afterBlocks = 296, flatBlocks = 311, afterFlat = 359, paving = 359, door = 309;
            int ground = file == "mudbrick_pyramid" ? -32 : 0;
            for (int first = blocks; first < afterBlocks; first += Turns) Cycle(file, first, first + 1, first + 2, first + 3);
            if (file == "bent_pyramid")
                for (int first = flatBlocks; first < afterFlat; first += Turns) Cycle(file, first, first + 1, first + 2, first + 3);
            if (file == "mastaba") Cycle(file, door, door + 1);
            Sides(file, paving + ground, 2);
            Sides(file, paving + ground + 8);
            foreach (int stage in new[] { 380, 389, 398, 407 }) // the trenches, with their water and without it
            {
                Sides(file, stage + ground);
                Sides(file, stage + ground + 4);
            }
            Cycle(file, 416 + ground, 418 + ground, 417 + ground, 419 + ground); // the tomb, in four pieces
            for (int first = 420; first < 424; first += 2) Cycle(file, first + ground, first + ground + 1); // the causeway
            Cycle(file, 424 + ground, 425 + ground, 426 + ground, 427 + ground); // and its temple by the water
        }

        // Those that are seen from two sides only have one image for each. From the others the pieces change places too.
        private static void OfOtherMonuments()
        {
            for (int stage = 1; stage <= Sphinx.Finished; stage++)
                for (int piece = 0; piece < Sphinx.Pieces; piece++) Cycle(Sphinx.FileAt(piece, stage), 200, 201);
            foreach (var mausoleum in Mausoleum.All)
            {
                for (int stage = 0; stage < 3; stage++)
                    for (int piece = 0; piece < Mausoleum.Pieces; piece++) Cycle(mausoleum.FileAt(piece, stage), 200, 201);
                foreach (var (first, step) in new[] { (204, 1), (206, 1), (208, 2), (209, 2), (212, 2), (213, 2) }) Cycle(mausoleum.Extra, first, first + step); // the statues and the lions
            }
            for (int piece = 0; piece < Mausoleum.Pieces; piece++) Cycle(Mausoleum.InheritedFile, 200 + 2 * piece, 201 + 2 * piece);

            foreach (int stage in new[] { 0, 9, 13 }) Cycle(SunTemple.FileAt(stage), 200, 201);
            Cycle("sun_temple_extra", 200, 201);
            Sides("sun_temple_extra", 202);
            Cycle("sun_temple_extra", 206, 207);

            foreach (string file in FilesOf(AlexandrianMonument.Caesareum)) Square(file, 200, 3, isByColumns: true);
            foreach (string file in FilesOf(AlexandrianMonument.Library))
                if (file.StartsWith("LibExtra")) for (int first = 207; first < 227; first += 2) Cycle(file, first, first + 1);
                else Cycle(file, 200, 201);

            static IEnumerable<string> FilesOf(AlexandrianMonument monument) => Enumerable.Range(0, monument.Finished + 1).SelectMany(monument.FilesAt).Select(each => each.File).Distinct();
        }

        private static void OfTombs()
        {
            foreach (var tomb in RoyalTomb.All)
                foreach (var image in tomb.ImagesWithSides) Sides(image.Archive, image.Index);
        }

        private static void OfAbuSimbel()
        {
            const string file = "AbuSimbel";
            Cycle(file, 258, 261, 260, 259); // the corners of the cliff around it, and its sides
            Cycle(file, 262, 264, 265, 263);
            // Three things change with the works, and from behind there is only the cliff.
            Work(204, 10, 200, 201);
            Work(224, 7, 202, 203);
            Work(238, 7, 253, 252);
            for (int first = 252; first < 258; first += 2) Cycle(file, first, first + 1);

            void Work(int first, int looks, int fromEast, int fromSouth)
            {
                for (int look = 0; look < looks; look++)
                    Faces[new GameImage(file, first + 2 * look)] = [new(file, fromEast), new(file, fromSouth), new(file, first + 2 * look + 1)];
            }
        }

        // ---- The kinds of groups.

        /// <summary>Each of these turns into the one after it, and the last one into the first.</summary>
        private static void Cycle(string file, params int[] images)
        {
            for (int i = 0; i < images.Length; i++) Next[new GameImage(file, images[i])] = new GameImage(file, images[(i + 1) % images.Length]);
        }

        /// <summary>One for each side, clockwise, with some looks each.</summary>
        /// <param name="taken">How many of the looks turn.</param>
        private static void Sides(string file, int first, int looks = 1, int? taken = null)
        {
            for (int look = 0; look < (taken ?? looks); look++) Cycle(file, [.. Enumerable.Range(0, Turns).Select(i => first + look + looks * Normal(-i))]);
        }

        /// <summary>Along the map and across it.</summary>
        private static void Pairs(int first, int looks)
        {
            for (int look = 0; look < looks; look++) Cycle(Land, first + look, first + look + looks);
        }

        /// <summary>The cells of a square, each with its image.</summary>
        private static void Square(string file, int first, int side, bool isByColumns = false)
        {
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                {
                    var (column, row) = ToView(x, y, side, 1);
                    Next[new GameImage(file, first + (isByColumns ? x * side + y : y * side + x))] = new GameImage(file, first + (isByColumns ? column * side + row : row * side + column));
                }
        }
    }
}
