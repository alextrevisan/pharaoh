using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>A cell of a venue, from its north corner. The stages are buildings, and the rest is their floor.</summary>
    internal readonly record struct VenueCell(int X, int Y, GameImage Image, Terrain Terrain, int Stage = 0)
    {
        public bool IsRoad => (Terrain & Terrain.Road) != 0;
    }

    /// <summary>
    /// What is built over a crossing, whose roads go on under it: the stages where shows happen, and the square for festivals.
    /// </summary>
    internal static class Venues
    {
        internal const int FirstOfSquare = 2405;
        private const int SquareSize = 5, MiddleOfSquare = SquareSize / 2;
        private const string Archive = "Pharaoh_General";
        private const Terrain Floor = Terrain.Building | Terrain.Road;

        private static readonly VenueCell[] Booth =
        [
            Cell(0, 0, 2376, Floor), Cell(1, 0, 2377, Floor),
            Cell(0, 1, 2378, Floor), Cell(1, 1, 1094, Terrain.Building, BuildingCatalog.Booth),
        ];

        // The stage of the musicians is in two pieces, each one a building.
        private static readonly VenueCell[] Bandstand =
        [
            Cell(0, 0, 2380, Floor), Cell(1, 0, 2381, Floor), Cell(2, 0, 2382, Floor),
            Cell(0, 1, 1096, Terrain.Building, BuildingCatalog.Bandstand), Cell(1, 1, 2384, Floor), Cell(2, 1, 1086, Terrain.Building | Terrain.Garden),
            Cell(0, 2, 1095, Terrain.Building, BuildingCatalog.Bandstand), Cell(1, 2, 2387, Floor), Cell(2, 2, 1094, Terrain.Building, BuildingCatalog.Booth),
        ];

        // One building. The roads cross in the middle.
        private static readonly VenueCell[] Square = Enumerable.Range(0, SquareSize * SquareSize)
            .Select(i => (X: i % SquareSize, Y: i / SquareSize, Image: FirstOfSquare + i))
            .Select(at => Cell(at.X, at.Y, at.Image, at.X == MiddleOfSquare || at.Y == MiddleOfSquare ? Floor : Terrain.Building)).ToArray();

        // The booth last: its stage is also a part of the bandstand.
        private static readonly (int Type, VenueCell[] Cells)[] All =
            [(BuildingCatalog.FestivalSquare, Square), (BuildingCatalog.Bandstand, Bandstand), (BuildingCatalog.Booth, Booth)];

        public static IEnumerable<GameImage> Images => All.SelectMany(venue => venue.Cells).Select(cell => cell.Image);

        /// <summary>The building is one of the stages.</summary>
        public static bool Has(int type) => type is BuildingCatalog.Booth or BuildingCatalog.Bandstand;

        /// <summary>From the north, row by row.</summary>
        public static VenueCell[] CellsOf(int type) => All.First(venue => venue.Type == type).Cells;

        /// <summary>The whole venue the cell belongs to, or null.</summary>
        public static (int Type, int X, int Y)? Find(CityMap map, int x, int y)
        {
            if (!map.Contains(x, y) || map.ImageAt(x, y) is not { } image) return null;
            foreach (var (type, cells) in All)
                foreach (var cell in cells.Where(cell => cell.Image == image))
                {
                    var (left, top) = (x - cell.X, y - cell.Y);
                    if (cells.All(other => map.Contains(left + other.X, top + other.Y) && map.ImageAt(left + other.X, top + other.Y) == other.Image))
                        return (type, left, top);
                }
            return null;
        }

        private static VenueCell Cell(int x, int y, int image, Terrain terrain, int stage = 0) => new(x, y, new GameImage(Archive, image), terrain, stage);
    }
}
