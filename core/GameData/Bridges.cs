using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// Bridges go straight over the river, from one bank to the other. They are no buildings: the map keeps a piece in
    /// each cell, over the water that stays as it is, and the cell counts as a road.
    /// </summary>
    internal static class Bridges
    {
        /// <summary>In cells, from bank to bank.</summary>
        public const int Longest = 5;

        private const string Archive = "Pharaoh_Terrain";
        private const int FirstImage = 862, LowPieces = 6, HighMiddle = 13;
        // Seen from the first cell of each side: the piece there, those in the middle and the last one.
        private static readonly ((int X, int Y) Step, byte First, byte Middle, byte Last)[] Ways =
            [((0, 1), 6, 5, 4), ((-1, 0), 3, 2, 1), ((0, -1), 4, 5, 6), ((1, 0), 1, 2, 3)];
        // How high people walk, in pixels, on each piece from the first one.
        private static readonly byte[] Heights = [0, 15, 27, 14, 15, 30, 14, 14, 14, 14, 14, 36, 36, 30, 36, 36];

        public static IEnumerable<GameImage> Images => Enumerable.Range(1, LowPieces).Select(piece => ImageOf((byte)piece)!.Value);

        /// <summary>Null for the pieces of the high bridge, which no city can build.</summary>
        public static GameImage? ImageOf(byte piece) => piece is >= 1 and <= LowPieces ? new GameImage(Archive, FirstImage + piece - 1) : null;

        public static byte HeightOf(byte piece) => piece < Heights.Length ? Heights[piece] : Heights[^1];

        /// <summary>No ship fits under the middle of a low bridge.</summary>
        public static bool StopsShips(byte piece) => piece is 2 or 5 or HighMiddle;

        /// <summary>The pieces of a bridge that starts in this cell, up to the other bank. Empty if there can be none.</summary>
        public static (int X, int Y, byte Piece)[] From(CityMap map, int x, int y)
        {
            const Terrain taken = Terrain.Road | Terrain.Building;
            if (!IsBank(x, y) || Has(x, y, taken)) return [];

            // The cell has land on one side only, and the bridge goes the other way.
            var (step, first, middle, last) = Ways.First(way => !Has(x - way.Step.X, y - way.Step.Y, Terrain.Water));
            var cells = new List<(int X, int Y)> { (x, y) };
            while (cells.Count < Longest)
            {
                var at   = (X: cells[^1].X + step.X, Y: cells[^1].Y + step.Y);
                var next = (X: at.X + step.X, Y: at.Y + step.Y);
                cells.Add(at);
                if (Has(next.X, next.Y, Terrain.Tree) || Has(at.X, at.Y, taken)) return [];
                if (!Has(next.X, next.Y, Terrain.Water))
                    return !IsBank(at.X, at.Y) ? []
                        : cells.Select((cell, i) => (cell.X, cell.Y, i == 0 ? first : i == cells.Count - 1 ? last : middle)).ToArray();
                if (Has(next.X, next.Y, taken) || !new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }.All(((int X, int Y) corner) => Has(at.X + corner.X, at.Y + corner.Y, Terrain.Water)))
                    return [];
            }
            return [];

            bool Has(int column, int row, Terrain what) => map.Contains(column, row) && (map.TerrainAt(column, row) & what) != 0;
            bool IsBank(int column, int row) => Has(column, row, Terrain.Water)
                && Ways.Count(way => Has(column + way.Step.X, row + way.Step.Y, Terrain.Water)) == 3
                && !Ways.Any(way => Has(column + way.Step.X, row + way.Step.Y, Terrain.Floodplain));
        }

        /// <summary>Every cell of the bridge that passes there.</summary>
        public static (int X, int Y)[] Whole(CityMap map, (int X, int Y) at)
        {
            var alongX = Along(1, 0);
            var alongY = Along(0, 1);
            return alongX.Length > alongY.Length ? alongX : alongY;

            (int X, int Y)[] Along(int x, int y)
            {
                var start = at;
                while (map.BridgeAt(start.X - x, start.Y - y) != 0) start = (start.X - x, start.Y - y);
                var cells = new List<(int X, int Y)>();
                for (; map.BridgeAt(start.X, start.Y) != 0; start = (start.X + x, start.Y + y)) cells.Add(start);
                return cells.ToArray();
            }
        }
    }
}
