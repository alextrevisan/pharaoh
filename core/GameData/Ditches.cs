using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// Irrigation ditches. They are part of the ground, may go under a road, and are drawn full or dry according to the
    /// water that gets there.
    /// </summary>
    internal static class Ditches
    {
        private const string Archive = "Pharaoh_Terrain";
        // From the first image: the ditches by what they join, those under a road, all of them again over mud, and those
        // under a paved road. The dry ones follow, in the same order.
        private const int First = 1253, Shapes = 15, UnderRoad = 15, ToMud = 21, ToPaved = 27, ToDry = 48, Last = First + 2 * ToDry - 1;

        // By which sides are joined: north 1, east 2, south 4 and west 8.
        private static readonly int[] Joints = [1, 1, 0, 2, 1, 1, 3, 10, 0, 5, 0, 13, 4, 12, 11, 14];

        // North, east, south, west.
        private static readonly (int X, int Y)[] Sides = [(0, -1), (1, 0), (0, 1), (-1, 0)];

        /// <summary>One alone, without water.</summary>
        public static readonly GameImage Dry = new(Archive, First + ToDry);

        public static IEnumerable<GameImage> Images =>
            from water in new[] { 0, ToDry }
            from kind in Enumerable.Range(0, Shapes).Concat([UnderRoad, UnderRoad + 1]).SelectMany(shape => new[] { shape, shape + ToMud })
                .Concat([UnderRoad + ToPaved, UnderRoad + ToPaved + 1])
            select new GameImage(Archive, First + water + kind);

        private static bool IsDitch(GameImage? image) => image is { Archive: Archive, Index: >= First and <= Last };

        public static bool IsFull(GameImage? image) => IsDitch(image) && image!.Value.Index < First + ToDry;

        /// <summary>The crossing of a road and a ditch, before it is known how they run.</summary>
        public static GameImage Crossing(bool isFull, bool isPaved) => new(Archive, First + UnderRoad + (isFull ? 0 : ToDry) + (isPaved ? ToPaved : 0));

        public static bool IsCrossing(GameImage? image) => IsDitch(image) && Kind(image) is UnderRoad or UnderRoad + 1 or UnderRoad + ToMud or UnderRoad + ToMud + 1 || IsPaved(image);

        public static bool IsPaved(GameImage? image) => IsDitch(image) && Kind(image) is UnderRoad + ToPaved or UnderRoad + ToPaved + 1;

        private static int Kind(GameImage? image) => (image!.Value.Index - First) % ToDry;

        public static bool Has(CityMap map, (int X, int Y) at) => map.Contains(at.X, at.Y) && (map.TerrainAt(at.X, at.Y) & Terrain.Ditch) != 0;

        /// <summary>The ditch can be seen: there is no flood or roadblock over it.</summary>
        public static bool IsSeen(CityMap map, (int X, int Y) at) => Has(map, at) && (map.TerrainAt(at.X, at.Y) & (Terrain.Water | Terrain.Building)) == 0;

        /// <summary>The image of a ditch that joins what is around it.</summary>
        public static GameImage For(CityMap map, (int X, int Y) at, bool isFull, bool isPaved = false)
        {
            int joined = Enumerable.Range(0, Sides.Length).Where(side => Joins(map, at, side)).Sum(side => 1 << side);
            bool isMud = (map.TerrainAt(at.X, at.Y) & Terrain.Floodplain) != 0;
            int shape  = Joints[joined];
            if (HasRoad(map, at))
            {
                bool runsNorth = joined == 0 ? !HasRoad(map, Beside(at, 0)) : (joined & 5) != 0;
                shape = UnderRoad + (runsNorth ? 1 : 0);
            }
            else isPaved = false;
            return new GameImage(Archive, First + (isFull ? 0 : ToDry) + shape + (isMud ? ToMud : isPaved ? ToPaved : 0));
        }

        private static bool Joins(CityMap map, (int X, int Y) at, int side)
        {
            var other = Beside(at, side);
            if (!map.Contains(other.X, other.Y)) return false;
            var (here, there) = (map.TerrainAt(at.X, at.Y), map.TerrainAt(other.X, other.Y));
            if ((here & Terrain.Floodplain) != 0 && (there & Terrain.Water) != 0) return true;
            if ((there & Terrain.Ditch) != 0)
                return (HasRoad(map, at), HasRoad(map, other)) switch
                {
                    (false, false) => true,
                    (true, true)   => false,
                    (true, false)  => HasRoadAcross(at),
                    (false, true)  => HasRoadAcross(other),
                };
            return Lifts.Find(map.ImageAt(other.X, other.Y)) is { } lift && lift % 2 == side % 2 && !(HasRoad(map, other) && HasRoad(map, Beside(at, side + 2)));

            // Under a road, the ditch only goes from one side of it to the other.
            bool HasRoadAcross((int X, int Y) road) => HasRoad(map, Beside(road, side + 1)) || HasRoad(map, Beside(road, side + 3));
        }

        private static (int X, int Y) Beside((int X, int Y) at, int side) => (at.X + Sides[side % 4].X, at.Y + Sides[side % 4].Y);

        private static bool HasRoad(CityMap map, (int X, int Y) at) =>
            map.Contains(at.X, at.Y) && (map.TerrainAt(at.X, at.Y) & (Terrain.Road | Terrain.SunkenRoad)) != 0;

        /// <summary>
        /// A road may be taken across a ditch, or a ditch across a road, from one cell to the next: what is there does not
        /// go the same way.
        /// </summary>
        public static bool CanStep(CityMap map, (int X, int Y) from, (int X, int Y) to, Terrain crossed)
        {
            var (x, y) = (to.X - from.X, to.Y - from.Y);
            return new[] { from, to }.All(at => !Is(at) || !Is((at.X - x, at.Y - y)) && !Is((at.X + x, at.Y + y)));

            bool Is((int X, int Y) at) => map.Contains(at.X, at.Y) && (map.TerrainAt(at.X, at.Y) & crossed) != 0;
        }

        /// <summary>The seen ditches among these cells and beside them that should have another image.</summary>
        public static IEnumerable<((int X, int Y) At, GameImage Image)> Outdated(CityMap map, IEnumerable<(int X, int Y)> cells) =>
            from at in cells.SelectMany(cell => Enumerable.Range(0, Sides.Length).Select(side => Beside(cell, side)).Append(cell)).Distinct()
            where IsSeen(map, at)
            let now = map.ImageAt(at.X, at.Y)
            let image = For(map, at, IsFull(now), IsPaved(now))
            where now != image
            select (at, image);
    }

    /// <summary>
    /// Water lifts. They stand half in the river, or beside the floodplain and facing it, and raise the water to the
    /// ditches at the back. The side is the one with the water: north, east, south or west, from 0.
    /// </summary>
    internal static class Lifts
    {
        public const int Size = 2;
        private const string Archive = "Pharaoh_Terrain";
        // Four sides in the river, four beside the floodplain while they do not work and four while they do.
        private const int First = 850, Sides = 4, Kinds = 3;

        public static IEnumerable<GameImage> Images => Enumerable.Range(First, Sides * Kinds).Select(index => new GameImage(Archive, index));

        /// <summary>The side of the lift drawn with this image, or null if it is something else.</summary>
        public static int? Find(GameImage? image) =>
            image is { Archive: Archive, Index: >= First and < First + Sides * Kinds } lift ? (lift.Index - First) % Sides : null;

        public static GameImage ImageOf(int side, bool isByPlain = false, bool works = false) =>
            new(Archive, First + side + (isByPlain ? works ? 2 * Sides : Sides : 0));

        public static bool IsByPlain(CityMap map, int x, int y) => Cells(x, y).Any(at => IsEdge(map, at));

        /// <summary>The side the lift would have there, or null if there is no straight shore.</summary>
        public static int? SideAt(CityMap map, int x, int y)
        {
            for (int side = 0; side < Sides; side++)
            {
                var wet = Cells(x, y).Where(at => Shore.IsOnWater(at.X - x, at.Y - y, side, Size)).ToArray();
                var dry = Cells(x, y).Except(wet);
                if ((wet.All(at => IsRiver(map, at)) || wet.All(at => IsEdge(map, at)))
                    && dry.All(at => map.Contains(at.X, at.Y) && (map.TerrainAt(at.X, at.Y) & (Terrain.Water | Terrain.Floodplain)) == 0)
                    && Before(x, y, side).All(at => map.Contains(at.X, at.Y) && ((map.TerrainAt(at.X, at.Y) & (Terrain.Water | Terrain.Floodplain)) != 0 || IsEdge(map, at))))
                    return side;
            }
            return null;
        }

        /// <summary>The two cells in front of one of the sides.</summary>
        public static (int X, int Y)[] Mouth(int x, int y, int side) => side switch
        {
            0 => [(x, y - 1), (x + 1, y - 1)],
            1 => [(x + Size, y), (x + Size, y + 1)],
            2 => [(x, y + Size), (x + 1, y + Size)],
            _ => [(x - 1, y), (x - 1, y + 1)],
        };

        // The water must also go on past both ends of the lift.
        private static IEnumerable<(int X, int Y)> Before(int x, int y, int side)
        {
            var mouth = Mouth(x, y, side);
            var (alongX, alongY) = (mouth[1].X - mouth[0].X, mouth[1].Y - mouth[0].Y);
            var (backX, backY)   = side switch { 0 => (0, 1), 1 => (-1, 0), 2 => (0, -1), _ => (1, 0) };
            var ends = new[] { (X: mouth[0].X - alongX, Y: mouth[0].Y - alongY), (X: mouth[1].X + alongX, Y: mouth[1].Y + alongY) };
            return mouth.Concat(ends).Concat(ends.Select(end => (end.X + backX, end.Y + backY)));
        }

        private static IEnumerable<(int X, int Y)> Cells(int x, int y) => Enumerable.Range(0, Size * Size).Select(i => (x + i % Size, y + i / Size));

        private static bool IsRiver(CityMap map, (int X, int Y) at) => map.Contains(at.X, at.Y) && (map.TerrainAt(at.X, at.Y) & (Terrain.Water | Terrain.Floodplain)) == Terrain.Water;

        /// <summary>Dry land with the floodplain beside it.</summary>
        private static bool IsEdge(CityMap map, (int X, int Y) at)
        {
            if (!map.Contains(at.X, at.Y) || (map.TerrainAt(at.X, at.Y) & (Terrain.Water | Terrain.Floodplain)) != 0) return false;
            for (int y = at.Y - 1; y <= at.Y + 1; y++)
                for (int x = at.X - 1; x <= at.X + 1; x++)
                    if (map.Contains(x, y) && (map.TerrainAt(x, y) & Terrain.Floodplain) != 0) return true;
            return false;
        }
    }
}
