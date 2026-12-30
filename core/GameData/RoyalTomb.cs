using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>How far a room of a royal tomb is, with the numbers of the original. The other parts stay closed.</summary>
    internal enum RoomStage { Closed, Digging, Plastering, Painting, Ready }

    /// <summary>A part of a royal tomb, from the cell that the mouse holds it by.</summary>
    /// <param name="Kind">What it is in the images. The rooms are all below the ground around them.</param>
    /// <param name="Side">Where it looks at.</param>
    /// <param name="Next">The rooms that can be dug when this one is being painted.</param>
    internal readonly record struct TombPart(int X, int Y, int Size, int Kind, int Side = 0, bool IsFurnished = false, params int[] Next)
    {
        internal const int Fill = 17, Entrance = 18, Border = 27, Corner = 28;
        public bool IsRoom => Kind is not (Fill or Entrance or Border or Corner);
        /// <summary>What each of its three works takes.</summary>
        public int Steps { get; init; }
        public bool Has(int x, int y) => x >= X && x < X + Size && y >= Y && y < Y + Size;
    }

    /// <summary>
    /// A tomb dug in a cliff: rooms that open one after the other, from the one by the entrance on. Masons dig each one, and
    /// artisans plaster and paint it by the light of lamps. In the end the cliff hides it all.
    /// </summary>
    public sealed class RoyalTomb
    {
        /// <summary>The lamps that a worker takes, and how many the tomb keeps before it asks for more.</summary>
        internal const int LampsPerWorker = 100, EnoughLamps = 400;
        internal const int Works = 3;
        private const int FirstImage = 200, Looks = 4, Grounds = 5;

        // The kinds that a file has, with an asterisk after those that are furnished in the end.
        private static readonly (int Kind, bool IsFurnished)[] SmallFile = [(0, false), (1, false), (2, false), (3, false), (6, true), (15, true), (16, true)],
            MediumFile = [(0, false), (1, false), (2, false), (9, true), (10, true), (19, true), (20, true), (21, true)],
            LargeFile  = [(0, false), (1, false), (2, false), (4, false), (5, false), (6, true), (7, false), (8, false), (12, false), (22, true), (23, true)],
            GrandFile  = [(0, false), (1, false), (2, false), (4, false), (6, true), (7, false), (8, false), (11, false), (12, false), (13, false), (14, false), (24, false), (25, true), (26, true)];

        internal static readonly RoyalTomb Small = new(33, BuildingCatalog.SmallTomb, "TombThut", 4, SmallFile, (-6, -10, 4, 9), (5, -6, 3), 0,
        [
            Room(3, -7, 2, 29, 3, 400, 1), Room(0, -8, 3, 2, 0, 600, 2), Room(-3, -7, 3, 3, 3, 700, 3), Room(-4, -4, 3, 2, 3, 600, 4), Room(-4, -1, 3, 2, 3, 600, 5, 6),
            Lavish(-3, 2, 3, 15, 2, 600), Lavish(-3, 5, 3, 16, 2, 600, 7), Room(0, 6, 1, 0, 1, 200, 8), Lavish(1, 6, 2, 6, 1, 400),
        ]);
        internal static readonly RoyalTomb Medium = new(34, BuildingCatalog.MediumTomb, "TombTut", 12, MediumFile, (-7, -8, 6, 7), (7, 3, 3), 1,
        [
            Room(5, 2, 2, 29, 3, 400, 1), Room(2, 1, 3, 2, 0, 600, 2, 5), Lavish(-1, 3, 3, 20, 3, 600, 3), Room(-2, 5, 1, 0, 1, 200, 4), Lavish(-5, 3, 3, 9, 3, 500),
            Lavish(-1, 0, 3, 21, 3, 600, 6), Room(0, -1, 1, 0, 0, 200, 7), Lavish(-3, -6, 5, 19, 3, 800, 8), Room(2, -4, 1, 0, 1, 200, 9), Lavish(3, -5, 3, 10, 1, 500),
        ]);
        internal static readonly RoyalTomb Large = new(35, BuildingCatalog.LargeTomb, "TombSeti", 26, LargeFile, (-8, -16, 8, 16), (-1, -17, 2), 2,
        [
            Room(-2, -16, 2, 29, 2, 400, 1), Room(-3, -14, 3, 2, 3, 600, 2), Room(-2, -11, 2, 8, 2, 400, 3), Room(-1, -9, 1, 0, 0, 200, 4), Room(-2, -8, 3, 4, 3, 700, 5, 7),
            Room(-3, -7, 1, 0, 1, 200, 6), Room(-6, -8, 3, 5, 3, 700), Room(-2, -5, 3, 2, 3, 600, 8), Room(-1, -2, 2, 1, 2, 400, 9), Room(-2, 0, 3, 2, 3, 600, 10),
            Lavish(-3, 3, 6, 23, 2, 1000, 11), Room(-4, 3, 1, 0, 1, 200, 12, 15), Room(-6, 3, 2, 7, 3, 400), Room(3, 3, 1, 0, 1, 200, 14, 17), Lavish(4, 3, 2, 6, 1, 400),
            Room(-4, 8, 1, 0, 1, 200, 16, 13), Lavish(-6, 7, 2, 6, 3, 400), Room(3, 7, 1, 0, 1, 200, 18, 19), Room(4, 6, 3, 12, 1, 500), Room(1, 9, 1, 0, 0, 200, 20),
            Lavish(-1, 10, 5, 22, 2, 500),
        ]);
        internal static readonly RoyalTomb Grand = new(36, BuildingCatalog.GrandTomb, "TombRam", 48, GrandFile, (-14, -11, 14, 11), (15, 8, 3), 1,
        [
            Room(13, 7, 2, 29, 3, 400, 1), Room(10, 6, 3, 2, 0, 600, 2), Room(8, 7, 2, 8, 3, 400, 3), Room(7, 8, 1, 0, 1, 200, 4), Room(5, 7, 2, 8, 3, 400, 5),
            Room(4, 8, 1, 0, 1, 200, 6), Room(1, 7, 3, 4, 0, 700, 7, 10), Room(2, 6, 1, 0, 0, 200, 8), Room(1, 3, 3, 24, 0, 700, 9), Room(2, 1, 2, 6, 0, 400),
            Room(-2, 7, 3, 2, 0, 600, 11), Room(-5, 7, 3, 2, 0, 600, 12), Lavish(-10, 5, 5, 26, 3, 800, 13), Room(-6, 4, 1, 0, 0, 200, 14), Lavish(-9, -2, 6, 25, 0, 1000, 15),
            Room(-10, 3, 1, 0, 1, 200, 16, 17), Lavish(-12, 2, 2, 6, 3, 400), Room(-3, 2, 1, 0, 1, 200, 18, 19), Lavish(-2, 2, 2, 6, 1, 400), Room(-3, 0, 1, 0, 1, 200, 20, 21),
            Room(-2, -1, 2, 7, 1, 400), Room(-10, -2, 1, 0, 1, 200, 22, 23), Room(-12, -2, 2, 7, 3, 400), Room(-8, -3, 1, 0, 0, 200, 24, 25), Room(-9, -6, 3, 13, 0, 500),
            Room(-4, -3, 1, 0, 0, 200, 26), Room(-5, -6, 3, 14, 0, 500, 27), Room(-2, -4, 1, 0, 1, 200, 28), Room(-1, -5, 3, 11, 1, 500, 29), Room(0, -6, 1, 0, 0, 200, 30),
            Room(-1, -9, 3, 12, 0, 500),
        ]);

        public static IReadOnlyList<RoyalTomb> All { get; } = [Small, Medium, Large, Grand];
        /// <summary>The one with this type of building, or null.</summary>
        public static RoyalTomb? OfType(int type) => All.FirstOrDefault(each => each.Type == type);
        /// <summary>The one a scenario asks for with this number, or null.</summary>
        public static RoyalTomb? Numbered(int number) => All.FirstOrDefault(each => each.Number == number);

        /// <summary>The start of the name of the messages about it.</summary>
        internal string Message => this == Small ? "smalltomb" : this == Medium ? "medtomb" : this == Large ? "largetomb" : "grandtomb";

        private static TombPart Room(int x, int y, int size, int kind, int side, int steps, params int[] next) => new(x, y, size, kind, side, false, next) { Steps = steps };
        private static TombPart Lavish(int x, int y, int size, int kind, int side, int steps, params int[] next) => new(x, y, size, kind, side, true, next) { Steps = steps };

        private readonly string _archive;
        private readonly Dictionary<int, int> _images = []; // the first one of each kind
        private readonly HashSet<int> _furnished;

        /// <param name="area">The ground around the rooms: its first and last cells.</param>
        /// <param name="order">Of the parts that are not rooms, as in the saved games.</param>
        private RoyalTomb(int number, int type, string archive, int points, (int Kind, bool IsFurnished)[] file, (int West, int North, int East, int South) area,
            (int X, int Y, int Side) entrance, int order, TombPart[] rooms)
        {
            (Number, Type, _archive, Points) = (number, type, archive, points);
            _furnished = file.Where(each => each.IsFurnished).Select(each => each.Kind).ToHashSet();
            int next = FirstImage;
            foreach (var (kind, isFurnished) in file) Take(kind, ImagesOf(isFurnished));
            Take(TombPart.Fill, Grounds + Looks); // four halves of a cell come after the ground
            Take(TombPart.Entrance, Looks);
            Take(TombPart.Border, Looks);
            Take(TombPart.Corner, Looks);
            Take(FirstRoom, ImagesOf(false));
            _last = next;

            Rooms = rooms.Length;
            var door = new TombPart(entrance.X, entrance.Y, 1, TombPart.Entrance, entrance.Side);
            var rest = order switch
            {
                0 => Around(Rows(area.West + 2, area.North + 2, area.East, area.South - 2).Where(at => at != (4, -5)).Append((4, -5)).Concat(Rows(area.West, area.North, area.East, area.South)).Distinct()).Append(door),
                1 => Around(Columns()).Prepend(door),
                _ => Around(Columns().Where(at => at != (6, 14)).Append((6, 14))).Append(door),
            };
            Parts = [.. rooms, .. rest];

            void Take(int kind, int count)
            {
                _images[kind] = next;
                next += count;
            }

            IEnumerable<(int X, int Y)> Columns() => from x in Enumerable.Range(area.West, area.East - area.West + 1)
                from y in Enumerable.Range(area.North, area.South - area.North + 1).Reverse() select (x, y);

            static IEnumerable<(int X, int Y)> Rows(int west, int north, int east, int south) => from y in Enumerable.Range(north, south - north + 1)
                from x in Enumerable.Range(west, east - west + 1) select (x, y);

            IEnumerable<TombPart> Around(IEnumerable<(int X, int Y)> cells) => cells.Where(at => !rooms.Any(room => room.Has(at.X, at.Y))).Select(at =>
            {
                bool west = at.X == area.West, east = at.X == area.East, north = at.Y == area.North, south = at.Y == area.South;
                return (west || east) && (north || south) ? new TombPart(at.X, at.Y, 1, TombPart.Corner, north ? west ? 2 : 3 : west ? 1 : 0)
                    : west || east || north || south ? new TombPart(at.X, at.Y, 1, TombPart.Border, west ? 1 : east ? 3 : north ? 2 : 0)
                    : new TombPart(at.X, at.Y, 1, TombPart.Fill);
            });
        }

        /// <summary>Its number in scenarios and texts.</summary>
        public int Number { get; }
        public int Type { get; }
        internal int Points { get; }
        /// <summary>The rooms come first, and the first one is that by the entrance.</summary>
        internal IReadOnlyList<TombPart> Parts { get; }
        internal int Rooms { get; }

        // ---- Images.

        private const int FirstRoom = 29;
        private readonly int _last;
        // Being dug, plastered, painted, with all its things if there are any, and in the dark.
        private static int ImagesOf(bool isFurnished) => (isFurnished ? 5 : 4) * Looks;

        /// <summary>A part as it is to be seen.</summary>
        /// <param name="isDark">Nobody works in the tomb, and there is no lamp.</param>
        /// <param name="isFinished">The dead may come.</param>
        /// <param name="look">Any number, for the parts that have several images.</param>
        internal GameImage ImageOf(int part, RoomStage stage, bool isDark, bool isFinished, int look)
        {
            var (kind, side) = (Parts[part].Kind, Parts[part].Side);
            if (!Parts[part].IsRoom) return new GameImage(_archive, _images[kind] + (kind == TombPart.Fill ? look % Grounds : side));
            if (stage == RoomStage.Closed) return Ground(look);
            bool isFurnished = _furnished.Contains(kind);
            int group = isFinished && isFurnished ? 3 : isDark ? isFurnished ? 4 : 3 : Math.Max(0, stage - RoomStage.Plastering);
            return new GameImage(_archive, _images[kind] + group * Looks + side);
        }

        /// <summary>The first one of each four that show the same from each side.</summary>
        internal IEnumerable<GameImage> ImagesWithSides =>
            from first in Enumerable.Range(FirstImage, _last - FirstImage)
            let ground = _images[TombPart.Fill]
            where first < ground && (first - FirstImage) % Looks == 0 || first >= ground + Grounds + Looks && (first - ground - Grounds) % Looks == 0
            select new GameImage(_archive, first);

        /// <summary>A cell where nothing can be done yet.</summary>
        internal GameImage Ground(int look) => new(_archive, _images[TombPart.Fill] + look % Grounds);
        /// <summary>The first room, for the menus.</summary>
        public GameImage Rough => new(_archive, _images[FirstRoom]);

        /// <summary>All that the works on it may show on the map.</summary>
        public static IEnumerable<GameImage> ImagesFor(IEnumerable<int> asked) => All.Where(each => asked.Contains(each.Number))
            .SelectMany(each => Enumerable.Range(FirstImage, each._last - FirstImage).Select(index => new GameImage(each._archive, index)).Concat(Cliffs.Images));
    }
}
