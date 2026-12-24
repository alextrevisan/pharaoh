using System;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// The terrain of a map. Cells are addressed by x and y, from 0 to <see cref="Size"/> - 1; only those of a
    /// diamond in the middle are playable, which on the isometric screen makes a rectangle.
    /// </summary>
    public class CityMap
    {
        /// <summary>Side of the grid stored in the files, whatever the map size; the map sits in its center.</summary>
        public const int GridSize  = 228;
        public const int GridCells = GridSize * GridSize;

        private const byte DrawnFlag = 0x40;

        // Maps saved by old editor versions number the images from another starting point.
        private static readonly int[] KnownShifts = [0, 539, 51083];

        private readonly uint[] _images;
        private readonly uint[] _terrain;
        private readonly byte[] _edges;
        private readonly byte[] _random;
        private readonly int _border;
        private readonly int _imageShift;

        public int Size { get; }
        /// <summary>0 humid, 1 normal, 2 arid.</summary>
        public int Climate { get; }
        /// <summary>Top left corner of the view when the map opens, in half cells: x - y and x + y.</summary>
        public (int Column, int Row) ViewCorner { get; }

        private CityMap(int size, int climate, uint[] images, byte[] edges, uint[] terrain, byte[] random,
            int viewColumn, int viewRow)
        {
            Size        = size;
            Climate     = climate;
            _images     = images;
            _edges      = edges;
            _terrain    = terrain;
            _border     = (GridSize - size) / 2;
            _random     = random;
            ViewCorner  = (2 * viewColumn - (GridSize + 1), viewRow - 2 * _border);
            // The file does not say which point it is; this is the one that makes most cells show terrain.
            _imageShift = KnownShifts.MaxBy(shift => images.Count(number => GameImage.IsTerrain((long)number - shift)));
        }

        /// <summary>Null if any grid has the wrong size or the map does not fit in it.</summary>
        /// <param name="viewColumn">Corner of the initial view, in cell widths from the grid edge.</param>
        /// <param name="viewRow">Same, in half cell heights.</param>
        public static CityMap? Create(int size, int climate, byte[] images, byte[] edges, byte[] terrain, byte[] random,
            int viewColumn = 0, int viewRow = 0)
        {
            if (images.Length != GridCells * 4 || terrain.Length != GridCells * 4 || edges.Length != GridCells
                || random.Length != GridCells
                || size is < 1 or > GridSize) return null;
            return new CityMap(size, climate, ToInts(images), edges, ToInts(terrain), random, viewColumn, viewRow);
        }

        /// <summary>The cell is part of the playable map.</summary>
        public bool IsInside(int x, int y) => _images[Cell(x, y)] != 0;

        /// <summary>
        /// The image of a piece is drawn only by the cell at its left corner; for the others this is false.
        /// </summary>
        public bool IsDrawn(int x, int y) => IsInside(x, y) && (_edges[Cell(x, y)] & DrawnFlag) != 0;

        /// <summary>Null if the cell is outside the map or uses an unknown file.</summary>
        public GameImage? ImageAt(int x, int y) =>
            IsInside(x, y) ? GameImage.FromNumber((long)_images[Cell(x, y)] - _imageShift) : null;

        public Terrain TerrainAt(int x, int y) => (Terrain)_terrain[Cell(x, y)];

        /// <summary>Number drawn at random when the map was made, to vary how cells look.</summary>
        public byte RandomAt(int x, int y) => _random[Cell(x, y)];

        private int Cell(int x, int y)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(x);
            ArgumentOutOfRangeException.ThrowIfNegative(y);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Size);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Size);
            return (y + _border) * GridSize + x + _border;
        }

        private static uint[] ToInts(byte[] bytes)
        {
            var ints = new uint[bytes.Length / 4];
            Buffer.BlockCopy(bytes, 0, ints, 0, bytes.Length);
            return ints;
        }
    }

    /// <summary>What a cell contains. Only the flags already confirmed in the original files.</summary>
    [Flags]
    public enum Terrain : uint
    {
        Tree       = 0x1,
        Rock       = 0x2,
        Water      = 0x4,
        Building   = 0x8,
        Road       = 0x40,
        Meadow     = 0x800,
        Floodplain = 0x10000,
        Marsh      = 0x40000,
        /// <summary>Shows black on the minimap. The meaning is not known yet.</summary>
        Unmapped   = 0x80000,
        Dune       = 0x2000000,
    }
}
