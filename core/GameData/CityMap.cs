using System;
using System.Collections.Generic;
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

        /// <summary>Corner of a single-cell piece, which is the one that draws it.</summary>
        internal const byte SingleCell = DrawnFlag;

        private const byte DrawnFlag = 0x40;

        // Maps saved by old editor versions number the images from another starting point.
        private static readonly int[] KnownShifts = [0, 539, 51083];

        private readonly uint[] _images;
        private readonly uint[] _terrain;
        private readonly byte[] _edges;
        private readonly byte[] _random;
        private readonly byte[] _bridges;
        private readonly int _border;
        private readonly int _imageShift;

        public int Size { get; }
        /// <summary>0 humid, 1 normal, 2 arid.</summary>
        public int Climate { get; }
        /// <summary>Top left corner of the view when the map opens, in half cells: x - y and x + y.</summary>
        public (int Column, int Row) ViewCorner { get; }

        /// <summary>How far the view goes, as in the original: the corners at the edge of the map are never seen.</summary>
        public (int Left, int Top, int Right, int Bottom) ViewLimits
        {
            get
            {
                int half = Size / 2, side = (half - 1) / 2 * 2 - 1;
                return (-side, half + half % 2, side, ((226 + half) & ~1) - 2 * _border);
            }
        }

        private CityMap(int size, int climate, uint[] images, byte[] edges, uint[] terrain, byte[] random, byte[] bridges,
            int viewColumn, int viewRow)
        {
            Size        = size;
            Climate     = climate;
            _images     = images;
            _edges      = edges;
            _terrain    = terrain;
            _border     = (GridSize - size) / 2;
            _random     = random;
            _bridges    = bridges;
            ViewCorner  = (2 * viewColumn - (GridSize + 1), viewRow - 2 * _border);
            _imageShift = ShiftOf(images);
        }

        private CityMap(CityMap other)
        {
            (Size, Climate, ViewCorner)  = (other.Size, other.Climate, other.ViewCorner);
            (_border, _imageShift, Complex, Monument, Site) = (other._border, other._imageShift, other.Complex, other.Monument, other.Site);
            (Groundwater, Fertility) = (other.Groundwater, other.Fertility);
            Mirror(other._mirrored);
            (_images, _terrain, _edges, _random, _bridges) = ((uint[])other._images.Clone(), (uint[])other._terrain.Clone(),
                (byte[])other._edges.Clone(), other._random, (byte[])other._bridges.Clone());
        }

        /// <summary>Null if any grid has the wrong size or the map does not fit in it.</summary>
        /// <param name="viewColumn">Corner of the initial view, in cell widths from the grid edge.</param>
        /// <param name="viewRow">Same, in half cell heights.</param>
        public static CityMap? Create(int size, int climate, byte[] images, byte[] edges, byte[] terrain, byte[] random,
            int viewColumn = 0, int viewRow = 0, byte[]? bridges = null)
        {
            if (images.Length != GridCells * 4 || terrain.Length != GridCells * 4 || edges.Length != GridCells
                || random.Length != GridCells || bridges != null && bridges.Length != GridCells
                || size is < 1 or > GridSize) return null;
            return new CityMap(size, climate, ToInts(images), edges, ToInts(terrain), random, (byte[]?)bridges?.Clone() ?? new byte[GridCells], viewColumn, viewRow);
        }

        /// <summary>
        /// Like <see cref="IsInside"/>, but accepts any position. The original keeps no image for the roads under a stage.
        /// </summary>
        public bool Contains(int x, int y) => x >= 0 && y >= 0 && x < Size && y < Size && (IsInside(x, y) || (TerrainAt(x, y) & Terrain.Road) != 0);

        /// <summary>A road where those who wander turn back, and those who know where they are going do not.</summary>
        public bool IsRoadblock(int x, int y) => Contains(x, y) && (TerrainAt(x, y) & Terrain.Road) != 0
            && ImageAt(x, y) is { Archive: "Pharaoh_General", Index: BuildingCatalog.RoadblockImage };

        /// <summary>The cell is part of the playable map.</summary>
        public bool IsInside(int x, int y) => _images[Cell(x, y)] != 0;

        /// <summary>
        /// The image of a piece is drawn only by the cell at its left corner; for the others this is false.
        /// </summary>
        public bool IsDrawn(int x, int y) => IsInside(x, y) && (_edges[Cell(x, y)] & DrawnFlag) != 0;

        /// <summary>How many cells wide is the piece that this cell, the one at its left corner, draws.</summary>
        internal int PieceSize(int x, int y) => (_edges[Cell(x, y)] >> 3 & 7) + 1;

        /// <summary>Null if the cell is outside the map or uses an unknown file.</summary>
        public GameImage? ImageAt(int x, int y) =>
            IsInside(x, y) ? Find(_images[Cell(x, y)]) : null;

        public Terrain TerrainAt(int x, int y) => (Terrain)_terrain[Cell(x, y)];

        /// <summary>Number drawn at random when the map was made, to vary how cells look.</summary>
        public byte RandomAt(int x, int y) => _random[Cell(x, y)];

        /// <summary>How much water there is under each cell of the grid, up to 100, or 128 and the shape of where it ends. Null if the file does not tell.</summary>
        internal byte[]? Groundwater { get; set; }
        /// <summary>How fertile each cell of the grid is, up to 100, if the file tells it.</summary>
        internal byte[]? Fertility { get; set; }
        internal int FertilityAt(int x, int y) => Fertility is { } levels ? levels[Cell(x, y)] : 0;
        internal bool KnowsGroundwater => Groundwater != null;
        internal int GroundwaterAt(int x, int y) => (TerrainAt(x, y) & Terrain.Groundwater) != 0 && Groundwater is { } levels ? levels[Cell(x, y)] : 0;

        /// <summary>The piece of a bridge over the water of the cell, or zero.</summary>
        internal byte BridgeAt(int x, int y) => Contains(x, y)
            && (TerrainAt(x, y) & (Terrain.Water | Terrain.Road | Terrain.Floodplain)) == (Terrain.Water | Terrain.Road) ? _bridges[Cell(x, y)] : (byte)0;

        /// <summary>Water where people cross by ferry. The files keep it as a road.</summary>
        public bool IsFerryLane(int x, int y) => Contains(x, y)
            && (TerrainAt(x, y) & (Terrain.Water | Terrain.Road | Terrain.Floodplain | Terrain.Building)) == (Terrain.Water | Terrain.Road) && _bridges[Cell(x, y)] == 0;

        /// <summary>The cells of the ferries that take everybody. The files do not have it.</summary>
        internal HashSet<(int X, int Y)> OpenLanes { get; } = new();

        internal bool IsLanding(int x, int y) => Contains(x, y) && (TerrainAt(x, y) & Terrain.Building) != 0
            && _images[Cell(x, y)] - NumberOf(FirstLanding) < Shore.Sides;
        private static readonly GameImage FirstLanding = Shore.ImageOf(BuildingCatalog.Ferry, 0);

        /// <summary>What is drawn over the water where a bridge passes, or null.</summary>
        public GameImage? BridgeImageAt(int x, int y) => Bridges.ImageOf(BridgeAt(x, y));

        public static bool IsBridge(GameImage image) => Bridges.Images.Contains(image);

        internal CityMap Copy() => new(this);

        /// <summary>The position, brought inside the grid of the map.</summary>
        internal (int X, int Y) ClosestInside(int x, int y) => (Math.Clamp(x, 0, Size - 1), Math.Clamp(y, 0, Size - 1));

        /// <summary>Writes the grids, in the format of the files.</summary>
        internal void CopyTo(byte[] images, byte[] edges, byte[] terrain, byte[] bridges)
        {
            Buffer.BlockCopy(_images, 0, images, 0, images.Length);
            Buffer.BlockCopy(_terrain, 0, terrain, 0, terrain.Length);
            _edges.CopyTo(edges, 0);
            _bridges.CopyTo(bridges, 0);
        }

        internal CityCell CellAt(int x, int y) => new(_images[Cell(x, y)], _edges[Cell(x, y)], TerrainAt(x, y), _bridges[Cell(x, y)], IsMirrored(x, y));

        // The files do not have it. The buildings do.
        private readonly HashSet<(int X, int Y)> _mirrored = new();

        /// <summary>The image of the building here is seen as in a mirror.</summary>
        public bool IsMirrored(int x, int y) => _mirrored.Contains((x, y));
        internal void Mirror(IEnumerable<(int X, int Y)> cells) => _mirrored.UnionWith(cells);

        internal void SetCell(int x, int y, CityCell cell)
        {
            int at = Cell(x, y);
            (_images[at], _edges[at], _terrain[at], _bridges[at]) = (cell.Image, cell.Edge, (uint)cell.Terrain, cell.Bridge);
            // A building goes on as it is whatever its image, until it leaves the ground.
            if (cell.IsMirrored) _mirrored.Add((x, y));
            else if ((cell.Terrain & Terrain.Building) == 0) _mirrored.Remove((x, y));
        }

        /// <summary>The sand is laid again when a city opens: the files may still have it as it was before the last changes.</summary>
        public void LaySand()
        {
            var bare = (from y in Enumerable.Range(0, Size) from x in Enumerable.Range(0, Size)
                where Contains(x, y) && TerrainAt(x, y) == 0 && IsInside(x, y) select (x, y)).ToHashSet();
            foreach (var (at, image) in Ground.Lay(this, bare, isCleared: true))
                if (bare.Contains(at)) SetCell(at.X, at.Y, CellAt(at.X, at.Y) with { Image = NumberOf(image), Edge = SingleCell });
        }

        internal GameImage? ImageOf(CityCell cell) => Find(cell.Image);

        /// <summary>The files with the images of the complex and the monument of the city.</summary>
        internal string Complex { get; set; } = GameImage.Complexes[0];
        public string Monument { get; internal set; } = "mastaba";
        internal string[] Site { get; set; } = GameImage.SiteOf([]);
        /// <summary>The place of an obelisk that is not carved yet among the monuments of the scenario, or -1.</summary>
        internal int SiteOf(Obelisk obelisk) => Array.IndexOf(Site, obelisk.FileAt(Obelisk.Unbuilt));
        internal void ShowSite(int place, string file) => Site[place] = file;
        // The files of the monuments of Alexandria, by the name that those of all the stages share.
        private readonly Dictionary<string, string> _stages = AlexandrianMonument.All.SelectMany(each => each.FilesAt(0)).ToDictionary(each => each.Name, each => each.File);
        internal void ShowStage(AlexandrianMonument monument, int stage)
        {
            foreach (var (name, file) in monument.FilesAt(stage)) _stages[name] = file;
        }

        private GameImage? Find(uint number) => GameImage.FromNumber((long)number - _imageShift) switch
        {
            { Archive: "mastaba" } monument                         => monument with { Archive = Monument },
            { } complex when complex.Archive == GameImage.Complexes[0] => complex with { Archive = Complex },
            { Archive: GameImage.Site } site                        => site.In(Site),
            { } monument when _stages.TryGetValue(monument.Archive, out string? file) => monument with { Archive = file },
            var other                                               => other,
        };

        /// <summary>Gives the images of an old file the numbers they have now.</summary>
        /// <param name="isOnlyExpansion">The others have the numbers of now.</param>
        internal static void Renumber(byte[] images, bool isOnlyExpansion = false)
        {
            var numbers = ToInts(images);
            int shift   = ShiftOf(numbers);
            for (int i = 0; i < numbers.Length; i++)
                if (numbers[i] > shift) numbers[i] = (uint)(isOnlyExpansion ? GameImage.RenumberedExpansion((long)numbers[i] - shift) : GameImage.Renumbered((long)numbers[i] - shift));
            Buffer.BlockCopy(numbers, 0, images, 0, images.Length);
        }

        // The file does not say which point it is; this is the one that makes most cells show terrain.
        private static int ShiftOf(uint[] images) => KnownShifts.MaxBy(shift => images.Count(number => GameImage.IsTerrain((long)number - shift)));

        /// <summary>Number this map uses for the image.</summary>
        internal uint NumberOf(GameImage image) =>
            (uint)((Array.IndexOf(Site, image.Archive) is >= 0 and var file ? GameImage.OfSite(file, image.Index) : image).ToNumber() + _imageShift);

        /// <summary>Number of the cell in the grid of the files.</summary>
        internal int GridCell(int x, int y) => Cell(x, y);

        /// <summary>The cell with a number in the grid of the files. Null if it is out of the map.</summary>
        internal (int X, int Y)? PlaceOf(int cell)
        {
            var at = (X: cell % GridSize - _border, Y: cell / GridSize - _border);
            return Contains(at.X, at.Y) ? at : null;
        }

        /// <summary>Corner of each cell of an NxN piece; the one that draws is at the left corner on screen.</summary>
        internal static byte EdgeOf(int x, int y, int size) =>
            (byte)(x | y << 3 | (x == 0 && y == size - 1 ? DrawnFlag : 0));

        /// <summary>The cell has a place in the grids, even if it is out of the diamond of the map.</summary>
        internal bool IsOnGrid(int x, int y) => x >= 0 && y >= 0 && x < Size && y < Size;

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

    /// <summary>What the map stores for a cell. The corner also tells its position in the piece it belongs to.</summary>
    internal readonly record struct CityCell(uint Image, byte Edge, Terrain Terrain, byte Bridge = 0, bool IsMirrored = false)
    {
        public int PieceX => Edge & 7;
        public int PieceY => (Edge >> 3) & 7;
    }

    /// <summary>What a cell contains. Only the flags already confirmed in the original files.</summary>
    [Flags]
    public enum Terrain : uint
    {
        Tree       = 0x1,
        Rock       = 0x2,
        Water      = 0x4,
        Building   = 0x8,
        Garden     = 0x20,
        Road       = 0x40,
        /// <summary>Does not prevent building. Almost all ground in the missions near the river has it.</summary>
        Groundwater = 0x80,
        /// <summary>An irrigation ditch, which may have a road over it.</summary>
        Ditch      = 0x100,
        Meadow     = 0x800,
        Rubble     = 0x1000,
        Wall       = 0x4000,
        /// <summary>Towers and gatehouses.</summary>
        Gate       = 0x8000,
        Floodplain = 0x10000,
        Marsh      = 0x40000,
        /// <summary>Shows black on the minimap. The meaning is not known yet.</summary>
        Unmapped   = 0x80000,
        /// <summary>What a wall is made of. There were mud ones too.</summary>
        Brick      = 0x800000,
        /// <summary>Within reach of the water of a ditch. It is found again every day.</summary>
        Watered    = 0x1000000,
        Dune       = 0x2000000,
        /// <summary>A road that comes back when the flood is over.</summary>
        SunkenRoad = 0x8000000,
        /// <summary>Of the rocks, those of a cliff.</summary>
        Cliff      = 0x20000000,
        /// <summary>The site of a monument until its ground is ready. The original draws nothing there without it.</summary>
        OpenSite   = 0x10000000,
    }
}
