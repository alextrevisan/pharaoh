using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>A part of a venue, by its north cell. The stages are buildings, and the rest is their floor.</summary>
    internal readonly record struct VenuePiece(int X, int Y, GameImage Image, Terrain Terrain, int Stage = 0, int Size = 1);

    /// <summary>
    /// What is built over a crossing, whose roads go on under it: the stages where shows happen, and the square for
    /// festivals. The stages take the best places that the roads leave free, and gardens take the others.
    /// </summary>
    internal static class Venues
    {
        internal const int FirstOfSquare = 2405;
        private const int BoothStage = 1094, UprightBand = 1096, LyingBand = 1097, DanceFloor = 1099, FirstGarden = 1086, Gardens = 4;
        private const string Archive = "Pharaoh_General";
        private const Terrain Floor = Terrain.Building | Terrain.Road;

        // The first image of the floor. There is one for each cell, row by row.
        private static readonly (int Type, int Size, int Floor)[] All =
        [
            (BuildingCatalog.Booth, 2, 2376), (BuildingCatalog.Bandstand, 3, 2380), (BuildingCatalog.Pavilion, 4, 2389), (BuildingCatalog.FestivalSquare, 5, FirstOfSquare),
        ];

        // Where the roads may cross, by column and then by row, as in the original.
        private static readonly Dictionary<int, string[]> Crossings = new()
        {
            [BuildingCatalog.Booth]          = ["11", "11"],
            [BuildingCatalog.Bandstand]      = ["010", "101", "010"],
            [BuildingCatalog.Pavilion]       = ["0110", "1111", "1111", "0010"],
            [BuildingCatalog.FestivalSquare] = ["00000", "00000", "00100", "00000", "00000"],
        };

        private static readonly (int X, int Y)[] Sides = [(0, -1), (1, 0), (0, 1), (-1, 0)];

        public static IEnumerable<GameImage> Images => All.SelectMany(venue => Enumerable.Range(venue.Floor, venue.Size * venue.Size))
            .Concat([BoothStage, UprightBand - 1, UprightBand, LyingBand, LyingBand + 1, DanceFloor]).Concat(Enumerable.Range(FirstGarden, Gardens)).Select(At);

        /// <summary>The building is one of the stages.</summary>
        public static bool Has(int type) => type is BuildingCatalog.Booth or BuildingCatalog.Bandstand or BuildingCatalog.Pavilion;

        /// <summary>
        /// The parts of a venue over these roads, from its north cell, with the stages in the order of their buildings.
        /// Null if the roads do not cross where they should.
        /// </summary>
        /// <param name="garden">Which of the gardens goes in a cell.</param>
        public static VenuePiece[]? Plan(int type, Func<int, int, bool> hasRoad, Func<int, int, int>? garden = null)
        {
            var (_, size, floor) = All.First(venue => venue.Type == type);
            var cells = CellsOf(type).ToArray();
            if (!cells.Any(at => Crossings[type][at.X][at.Y] == '1' && Cross(at, size, hasRoad))) return null;
            if (type == BuildingCatalog.FestivalSquare)
                return cells.Select((at, i) => new VenuePiece(at.X, at.Y, At(floor + i), hasRoad(at.X, at.Y) ? Floor : Terrain.Building)).ToArray();

            var free   = cells.Where(at => !hasRoad(at.X, at.Y)).ToHashSet();
            var pieces = new List<VenuePiece>();
            if (type == BuildingCatalog.Pavilion)
            {
                if (Take(2, 2) is not { } dance) return null;
                pieces.Add(Stage(dance, DanceFloor, BuildingCatalog.Pavilion, 2));
            }
            VenuePiece[] band = [];
            if (type != BuildingCatalog.Booth)
            {
                if (Take(1, 2) is { } upright)
                    band = [Stage(upright, UprightBand, BuildingCatalog.Bandstand), Stage((upright.X, upright.Y + 1), UprightBand - 1, BuildingCatalog.Bandstand)];
                else if (Take(2, 1) is { } lying)
                    band = [Stage(lying, LyingBand, BuildingCatalog.Bandstand), Stage((lying.X + 1, lying.Y), LyingBand + 1, BuildingCatalog.Bandstand)];
                else return null;
            }
            if (Take(1, 1) is not { } booth) return null;
            var jugglers = Stage(booth, BoothStage, BuildingCatalog.Booth);
            if (type == BuildingCatalog.Pavilion) pieces.AddRange([jugglers, .. band]);
            else pieces.AddRange([.. band, jugglers]);

            foreach (var (at, i) in cells.Select((at, i) => (at, i)))
                if (hasRoad(at.X, at.Y)) pieces.Add(new VenuePiece(at.X, at.Y, At(floor + i), Floor));
                else if (free.Contains(at))
                    pieces.Add(new VenuePiece(at.X, at.Y, At(FirstGarden + (garden?.Invoke(at.X, at.Y) ?? 0) % Gardens), Terrain.Building | Terrain.Garden));
            return pieces.ToArray();

            // The place closest to a corner and, of those, the first one.
            (int X, int Y)? Take(int width, int height)
            {
                var places = cells.Where(at => Block(at).All(free.Contains)).ToArray();
                if (places.Length == 0) return null;
                var best = places.MinBy(at => IsMiddle(at.X) + IsMiddle(at.Y));
                free.ExceptWith(Block(best));
                return best;

                IEnumerable<(int X, int Y)> Block((int X, int Y) at) =>
                    Enumerable.Range(0, width * height).Select(i => (at.X + i % width, at.Y + i / width));
            }

            int IsMiddle(int at) => at > 0 && at < size - 1 && size > 2 ? 1 : 0;
        }

        /// <summary>How the venue looks while there is no crossing for it: over the first one that would do.</summary>
        public static VenuePiece[] Usual(int type)
        {
            var (column, row) = type switch { BuildingCatalog.FestivalSquare => (2, 2), BuildingCatalog.Pavilion => (0, 1), BuildingCatalog.Bandstand => (1, 0), _ => (0, 0) };
            return Plan(type, (x, y) => x == column || y == row)!;
        }

        /// <summary>
        /// The roads of the cell go to every side, or to three if the other one is out of the venue. They have to go on
        /// until the end of it.
        /// </summary>
        private static bool Cross((int X, int Y) at, int size, Func<int, int, bool> hasRoad)
        {
            if (!hasRoad(at.X, at.Y)) return false;
            int[] lengths = [at.Y, size - 1 - at.X, size - 1 - at.Y, at.X];
            int sides = 0, inside = 0, missing = 0;
            for (int side = 0; side < Sides.Length; side++)
                if (Enumerable.Range(1, Math.Max(1, lengths[side])).All(i => hasRoad(at.X + Sides[side].X * i, at.Y + Sides[side].Y * i)))
                {
                    sides++;
                    if (lengths[side] > 0) inside++;
                }
                else missing = side;
            if (size == 2) return sides == 4 || sides == 3 && inside >= 2 && lengths[missing] == 0;
            if (sides == 4) return inside >= 3;
            // The square for festivals has a road out of three of its sides at least.
            return size < 5 && sides == 3 && inside == 3 && lengths[missing] == 0;
        }

        /// <summary>From the north, row by row.</summary>
        public static IEnumerable<(int X, int Y)> CellsOf(int type)
        {
            int size = All.First(venue => venue.Type == type).Size;
            return Enumerable.Range(0, size * size).Select(i => (i % size, i / size));
        }

        /// <summary>The whole venue the cell belongs to, or null. Its floor tells where it starts.</summary>
        public static (int Type, int X, int Y)? Find(CityMap map, int x, int y)
        {
            if (!map.Contains(x, y) || (map.TerrainAt(x, y) & Terrain.Building) == 0) return null;
            const int most = 5;
            for (int row = y - most + 1; row < y + most; row++)
                for (int column = x - most + 1; column < x + most; column++)
                {
                    if (!map.Contains(column, row) || map.ImageAt(column, row) is not { Archive: Archive } image) continue;
                    foreach (var (type, size, floor) in All)
                    {
                        int piece = image.Index - floor;
                        if (piece < 0 || piece >= size * size) continue;
                        var (left, top) = (column - piece % size, row - piece / size);
                        if (x >= left && x < left + size && y >= top && y < top + size) return (type, left, top);
                    }
                }
            return null;
        }

        private static VenuePiece Stage((int X, int Y) at, int image, int type, int size = 1) => new(at.X, at.Y, At(image), Terrain.Building, type, size);
        private static GameImage At(int image) => new(Archive, image);
    }
}
