using System.Collections.Generic;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.State
{
    /// <summary>A drawing of the minimap and how far its corner is, in pixels, from the dot of its cell.</summary>
    public readonly record struct MinimapDot(int Image, int X = 0, int Y = 0);

    /// <summary>What the minimap marks over the land.</summary>
    public enum MinimapMark { Own, Enemy, Beast }

    /// <summary>
    /// The drawings of the minimap, from Pharaoh_General: a 2x1 pixel dot for each cell of land, with variations
    /// picked by the random grid that comes in the map, and a diamond for each building, colored by what it is for.
    /// </summary>
    public static class Minimap
    {
        private const int Desert     = 1759; // 8 variations
        private const int Water      = 1767; // 4, like the following ones
        private const int Tree       = 1771;
        private const int MarshWater = 1775;
        private const int Rock       = 1777;
        private const int Grass      = 1781;
        private const int Road       = 1785;
        private const int House      = 1786;
        private const int Buildings  = 1945; // one color after the other, each with a drawing per size
        private const int Garden     = Buildings + 50;
        private const int Monument   = Buildings + 55;
        private const int Wall       = Buildings + 60;
        private const int Black      = 2021;
        private const int Dune       = 2013;
        private const int Ditch      = 2011;
        private const int SizesPerColor = 5;
        private const int FirstHouse = 10, LastHouse = 29;

        // The color of each type of building, counting from 1; none for 0. The type that starts each line is at its end.
        private static readonly byte[] Colors =
        {
            0, 0, 0, 0, 0, 1, 13, 2, 2, 0, 14, 14, 14, 14, 14, 14, 14, 14, 14, 14, // 0
            14, 14, 14, 14, 14, 14, 14, 14, 14, 14, 4, 4, 4, 4, 4, 4, 4, 0, 11, 11, // 20
            10, 11, 11, 11, 10, 10, 7, 7, 0, 7, 0, 6, 0, 6, 10, 8, 0, 10, 10, 10, // 40
            5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 2, 2, 3, 3, 3, 3, 2, 9, 9, 9, // 60
            0, 8, 1, 1, 9, 9, 9, 9, 0, 0, 2, 0, 11, 0, 10, 10, 0, 0, 0, 0, // 80
            3, 3, 2, 2, 2, 2, 3, 3, 3, 3, 3, 3, 10, 3, 3, 2, 0, 0, 0, 0, // 100
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 8, 1, 0, 0, // 120
            5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, // 140
            5, 3, 3, 0, 0, 0, 0, 8, 13, 13, 13, 13, 10, 10, 0, 0, 0, 3, 3, 3, // 160
            7, 10, 10, 12, 9, 10, 10, 9, 9, 9, 2, 2, 2, 2, 2, 3, 2, 0, 0, 2, // 180
            10, 10, 10, 3, 3, 10, 7, 12, 12, 5, 9, 5, 5, 12, 0, 12, 3, 3, 12, 12, // 200
            12, 3, 12, 0, 3, 12, 4, 12, 12, 12, 12, 3, 3, 3, 12, 12, 12,
        };

        /// <summary>What to draw for a cell. A building is drawn whole by the cell at its left corner.</summary>
        public static IEnumerable<MinimapDot> DotsAt(SavedCity city, int x, int y)
        {
            var map = city.Map;
            var terrain = map.TerrainAt(x, y);
            if (map.IsFerryLane(x, y)) terrain &= ~Terrain.Road;
            int id = (terrain & (Terrain.Building | Terrain.Unmapped)) == Terrain.Building ? city.BuildingAt(x, y) : 0;
            if (id == 0) return [new(ImageOf(terrain, map.RandomAt(x, y)))];
            return map.IsDrawn(x, y) ? DotsOf(city.Building(id).Type, terrain, map.PieceSize(x, y)) : [];
        }

        /// <summary>The cell where the drawings of this one go when the view is turned: a building goes from the corner that is now at its left.</summary>
        public static (int X, int Y) PlaceOf(SavedCity city, int x, int y, int turn) =>
            (city.Map.TerrainAt(x, y) & (Terrain.Building | Terrain.Unmapped)) == Terrain.Building && city.BuildingAt(x, y) != 0 && city.Map.IsDrawn(x, y)
                ? Turning.LeftOf(x, y, city.Map.PieceSize(x, y), turn) : (x, y);

        internal static MinimapDot[] DotsOf(int type, Terrain terrain, int size)
        {
            int color = type < Colors.Length ? Colors[type] : 0;
            bool isHouse = type is >= FirstHouse and <= LastHouse;
            if (!isHouse && color == 0) return [new((terrain & Terrain.OpenSite) != 0 ? Monument : Wall)];
            int image = IsVenue(type) && (terrain & Terrain.Road) != 0 ? Road
                : isHouse ? House
                : Buildings + (color - 1) * SizesPerColor;
            return size switch
            {
                // There is no drawing this large: four of the 3x3 ones.
                6 => [new(image + 2, 3, -5), new(image + 2, 3, 1), new(image + 2, 0, -2), new(image + 2, 6, -2)],
                _ => [new(image + size - 1, 0, 1 - size)],
            };
        }

        private static bool IsVenue(int type) => type is BuildingCatalog.Booth or BuildingCatalog.Bandstand
            or BuildingCatalog.Pavilion or BuildingCatalog.FestivalSquare;

        /// <summary>Number of the image for a cell without buildings.</summary>
        internal static int ImageOf(Terrain terrain, byte random)
        {
            int four = random & 3;
            bool Has(Terrain any) => (terrain & any) != 0;

            if (Has(Terrain.Unmapped)) return Black;
            if (Has(Terrain.Road)) return Road;
            if (Has(Terrain.Ditch) && !Has(Terrain.Water)) return Ditch;
            if (Has(Terrain.OpenSite)) return Monument;
            if (Has(Terrain.Garden)) return Garden;
            if (Has(Terrain.Water)) return Water + four;
            if (Has(Terrain.Tree)) return Tree + four;
            if (Has(Terrain.Rock)) return Rock + four;
            if (Has(Terrain.Dune)) return Dune + four;
            if (Has(Terrain.Wall)) return Wall;
            if (Has(Terrain.Meadow | Terrain.Floodplain)) return Grass + four;
            // Half plant, half water, always with the same drawing.
            if (Has(Terrain.Marsh)) return (random & 4) == 0 ? Tree : MarshWater;
            return Desert + (random & 7);
        }
    }
}
