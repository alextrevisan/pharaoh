using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// The way of the largest pyramids to the water, in a straight line to the east from the middle of that side: a temple
    /// by the pyramid, stretches of covered road, and a temple half in the water. Each piece is a building of two by two
    /// cells, and until it is there only the mark of an open site tells its place, as in the original.
    /// </summary>
    public static class Causeway
    {
        /// <summary>The types of the pieces.</summary>
        public const int Temple = 218, Road = 219, Landing = 220;
        internal const int PieceSize = MonumentPlan.PartSize, LongestRoad = 20;

        private const Terrain Water  = Terrain.Water | (Terrain)0x4000000;
        private const Terrain Ground = Terrain.Groundwater | Terrain.Meadow | Terrain.Watered | Terrain.OpenSite;

        public static bool Has(int type) => type is Temple or Road or Landing;

        /// <summary>The pieces that would go from here to the water, or null if something is in the way or it is too far.</summary>
        internal static IReadOnlyList<((int X, int Y) At, int Type)>? Find(CityMap map, (int X, int Y) start)
        {
            var pieces = new List<((int X, int Y) At, int Type)>();
            for (var at = start; pieces.Count <= LongestRoad + 1; at.X += PieceSize)
            {
                if (!CellsOf(at).All(cell => map.Contains(cell.X, cell.Y))) return null;
                bool isDry = CellsOf(at).All(cell => (map.TerrainAt(cell.X, cell.Y) & ~Ground) == 0);
                if (!isDry)
                {
                    if (pieces.Count < 2 || !IsShore(map, at)) return null;
                    pieces.Add((at, Landing));
                    return pieces;
                }
                pieces.Add((at, pieces.Count == 0 ? Temple : Road));
            }
            return null;
        }

        /// <summary>The first piece that is marked on the ground and not there yet, or null.</summary>
        /// <param name="typeAt">The type of the building in a cell, or null if there is none.</param>
        internal static ((int X, int Y) At, int Type)? FirstMissing(CityMap map, (int X, int Y) start, Func<(int X, int Y), int?> typeAt)
        {
            for (var at = start; map.Contains(at.X, at.Y) && at.X < start.X + (LongestRoad + 2) * PieceSize; at.X += PieceSize)
            {
                var type = typeAt(at);
                if (type is { } piece && Has(piece)) continue;
                if (type != null || (map.TerrainAt(at.X, at.Y) & Terrain.OpenSite) == 0) return null;
                return (at, at == start ? Temple : IsShore(map, at) ? Landing : Road);
            }
            return null;
        }

        /// <summary>The west half is on the ground, and the other one in the water.</summary>
        private static bool IsShore(CityMap map, (int X, int Y) at) => CellsOf(at).All(cell => map.Contains(cell.X, cell.Y)
            && (cell.X == at.X ? (map.TerrainAt(cell.X, cell.Y) & ~Ground) == 0
                : (map.TerrainAt(cell.X, cell.Y) & Terrain.Water) != 0 && (map.TerrainAt(cell.X, cell.Y) & ~(Ground | Water)) == 0));

        internal static IEnumerable<(int X, int Y)> CellsOf((int X, int Y) at) =>
            [at, (at.X + 1, at.Y), (at.X, at.Y + 1), (at.X + 1, at.Y + 1)];
    }
}
