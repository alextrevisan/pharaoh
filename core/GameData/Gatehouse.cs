using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// A passage through the walls between two towers, five cells long. It goes along one axis of the map or, turned,
    /// along the other.
    /// </summary>
    public static class Gatehouse
    {
        /// <summary>The towers are as large as this, and the passage is between them.</summary>
        internal const int TowerSize = 2;
        private const int Length = 5;

        private const string Archive = "Pharaoh_General";
        // The towers have a statue of the patron of the city. Those of each god, in the order of the gods, have one image for each way.
        private static readonly int[] Towers = [2332, 2324, 2330, 2326, 2328];
        private const int Front = 2334, Back = 2336, FrontOver = 2339;

        /// <summary>How far to the right the images of what goes over people start.</summary>
        private const int OverShift = 12;

        /// <summary>What a piece of the gatehouse covers, from its north corner.</summary>
        internal readonly record struct Piece(int X, int Y, int Size, GameImage Image, bool IsPassage);

        /// <summary>The pieces, from north to south.</summary>
        internal static Piece[] PiecesOf(bool isTurned, int patron)
        {
            int tower = Towers[Math.Clamp(patron, 0, Towers.Length - 1)];
            return [At(0, 0, TowerSize, tower, false), At(TowerSize, 0, 1, Back, true), At(TowerSize, 1, 1, Front, true), At(TowerSize + 1, 0, TowerSize, tower, false)];

            Piece At(int along, int across, int size, int image, bool isPassage) => isTurned
                ? new Piece(along, across, size, new GameImage(Archive, image), isPassage)
                : new Piece(across, along, size, new GameImage(Archive, image + 1), isPassage);
        }

        /// <summary>The cells from the north corner, by rows.</summary>
        public static IEnumerable<(int X, int Y)> CellsOf(bool isTurned)
        {
            var (columns, rows) = isTurned ? (Length, TowerSize) : (TowerSize, Length);
            return Enumerable.Range(0, columns * rows).Select(i => (i % columns, i / columns));
        }

        /// <summary>People walk through these cells.</summary>
        internal static bool IsPassage((int X, int Y) cell, bool isTurned) => (isTurned ? cell.X : cell.Y) == TowerSize;

        /// <summary>The gatehouse that has the cell, or null.</summary>
        internal static (int X, int Y, bool IsTurned)? Find(CityMap map, int x, int y)
        {
            if (!map.Contains(x, y) || (map.TerrainAt(x, y) & Terrain.Gate) == 0) return null;
            foreach (bool isTurned in new[] { false, true })
                foreach (var cell in CellsOf(isTurned))
                {
                    var (left, top) = (x - cell.X, y - cell.Y);
                    if (PiecesOf(isTurned, 0).Where(piece => piece.IsPassage).All(piece => map.Contains(left + piece.X, top + piece.Y) && map.ImageAt(left + piece.X, top + piece.Y) == piece.Image))
                        return (left, top, isTurned);
                }
            return null;
        }

        public static IEnumerable<GameImage> Images =>
            Towers.Concat([Front, Back, FrontOver]).SelectMany(image => new[] { image, image + 1 }).Select(image => new GameImage(Archive, image));

        /// <summary>The part of a passage that hides who walks under it, or null for any other image.</summary>
        public static GameImage? OverPeople(GameImage image) =>
            image is { Archive: Archive, Index: Front or Front + 1 } ? image with { Index = image.Index - Front + FrontOver } : null;

        /// <summary>How far to the right the image goes in its cell, in pixels.</summary>
        public static int ShiftOf(GameImage image) => image is { Archive: Archive, Index: FrontOver } ? OverShift : 0;
    }
}
