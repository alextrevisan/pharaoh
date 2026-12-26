using Pharaoh.Core.GameData;
using Xunit;

public class CityMapTests
{
    private const int Size = 4;

    // A 4x4 map in the center of the grid; each item is a cell, in map coordinates.
    private static CityMap Map(params (int X, int Y, uint Image, byte Edge, uint Terrain)[] cells)
    {
        var images  = new byte[CityMap.GridCells * 4];
        var terrain = new byte[CityMap.GridCells * 4];
        var edges   = new byte[CityMap.GridCells];
        foreach (var c in cells)
        {
            int cell = (c.Y + 112) * CityMap.GridSize + c.X + 112;
            BitConverter.TryWriteBytes(images.AsSpan(cell * 4), c.Image);
            BitConverter.TryWriteBytes(terrain.AsSpan(cell * 4), c.Terrain);
            edges[cell] = c.Edge;
        }
        var random = new byte[CityMap.GridCells];
        random[113 * CityMap.GridSize + 114] = 77; // cell 2, 1
        return CityMap.Create(Size, 1, images, edges, terrain, random)!;
    }

    [Fact]
    public void ReadsCellsFromTheCenteredMap()
    {
        var map = Map((0, 0, 15310, 0x40, 4), (3, 2, 14470, 0x41, 1));

        Assert.Equal(new GameImage("Pharaoh_Terrain", 1057), map.ImageAt(0, 0));
        Assert.Equal(new GameImage("Pharaoh_Terrain", 217), map.ImageAt(3, 2));
        Assert.Equal((Terrain.Water, Terrain.Tree), (map.TerrainAt(0, 0), map.TerrainAt(3, 2)));
        Assert.Null(map.ImageAt(1, 1));
        Assert.False(map.IsInside(1, 1));
        Assert.Equal((77, 0), (map.RandomAt(2, 1), map.RandomAt(1, 2)));
    }

    [Fact]
    public void LargePiecesAreDrawnByOneCellOnly()
    {
        var map = Map((0, 0, 14818, 0, 0), (1, 0, 14818, 1, 0), (0, 1, 14818, 0x48, 0), (1, 1, 14818, 9, 0));

        Assert.True(map.IsDrawn(0, 1));
        Assert.False(map.IsDrawn(0, 0) || map.IsDrawn(1, 0) || map.IsDrawn(1, 1) || map.IsDrawn(2, 2));
        Assert.True(map.IsInside(0, 0));
    }

    [Theory]
    [InlineData(539)]
    [InlineData(51083)]
    public void OldEditorNumbersAreTranslated(int shift)
    {
        var map = Map((0, 0, (uint)(14470 + shift), 0x40, 0), (1, 0, (uint)(15767 + shift), 0x40, 4));

        Assert.Equal(new GameImage("Pharaoh_Terrain", 217), map.ImageAt(0, 0));
        Assert.Equal(new GameImage("Pharaoh_Terrain", 1514), map.ImageAt(1, 0));
    }

    [Fact]
    public void ImagesFromOtherArchives()
    {
        var map = Map((0, 0, 14470, 0x40, 0), (1, 0, 14049, 0x40, 0x40), (2, 0, 23776, 0x40, 2), (3, 0, 99, 0x40, 8));

        Assert.Equal(new GameImage("Pharaoh_General", 2342), map.ImageAt(1, 0));
        Assert.Equal(new GameImage("Expansion", 740), map.ImageAt(2, 0));
        Assert.Null(map.ImageAt(3, 0));
        Assert.True(map.IsInside(3, 0));
    }

    [Fact]
    public void WrongSizesAreNull()
    {
        var ints = new byte[CityMap.GridCells * 4];
        var bytes = new byte[CityMap.GridCells];
        Assert.NotNull(CityMap.Create(Size, 0, ints, bytes, ints, bytes));
        Assert.Null(CityMap.Create(Size, 0, bytes, bytes, ints, bytes));
        Assert.Null(CityMap.Create(Size, 0, ints, ints, ints, bytes));
        Assert.Null(CityMap.Create(Size, 0, ints, bytes, bytes, bytes));
        Assert.Null(CityMap.Create(Size, 0, ints, bytes, ints, ints));
        Assert.Null(CityMap.Create(0, 0, ints, bytes, ints, bytes));
        Assert.Null(CityMap.Create(CityMap.GridSize + 1, 0, ints, bytes, ints, bytes));
    }

    [Fact]
    public void OutsideTheMapThrows()
    {
        var map = Map();
        Assert.Throws<ArgumentOutOfRangeException>(() => map.IsInside(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.IsInside(0, Size));
    }

    // Initial views checked in the original: Bridges, NAFTA and mission 38.
    [Theory]
    [InlineData(140, 97, 158, -35, 70)]
    [InlineData(170, 119, 188, 9, 130)]
    [InlineData(226, 145, 246, 61, 244)]
    public void StartsWhereTheOriginalDoes(int size, int column, int row, int cornerColumn, int cornerRow)
    {
        var ints  = new byte[CityMap.GridCells * 4];
        var bytes = new byte[CityMap.GridCells];
        Assert.Equal((cornerColumn, cornerRow), CityMap.Create(size, 0, ints, bytes, ints, bytes, column, row)!.ViewCorner);
    }

    // The limits of the original for maps of these sizes, in its memory.
    [Theory]
    [InlineData(226, 59, 116, 170, 338)]
    [InlineData(140, 81, 158, 148, 296)]
    public void TheViewStopsWhereTheOriginalDoes(int size, int left, int top, int right, int bottom)
    {
        var ints  = new byte[CityMap.GridCells * 4];
        var bytes = new byte[CityMap.GridCells];
        (int, int) Corner(int column, int row) => CityMap.Create(size, 0, ints, bytes, ints, bytes, column, row)!.ViewCorner;
        var limits = CityMap.Create(size, 0, ints, bytes, ints, bytes, left, top)!.ViewLimits;
        Assert.Equal((Corner(left, top), Corner(right, bottom)), ((limits.Left, limits.Top), (limits.Right, limits.Bottom)));
    }

    [Fact]
    public void OpenWaterCyclesFromItsOwnFrame()
    {
        Assert.Equal([1087, 1102, 1117, 1132, 1057, 1072], new GameImage("Pharaoh_Terrain", 1087).Frames().Select(f => f.Index));
        Assert.Single(new GameImage("Pharaoh_Terrain", 1058).Frames());
        Assert.Single(new GameImage("Pharaoh_Terrain", 1147).Frames());
        Assert.Single(new GameImage("Pharaoh_Terrain", 1042).Frames());
        Assert.Single(new GameImage("Expansion", 1057).Frames());
    }

    [Fact]
    public void ImagesOfOldFilesGetTheirNewNumbers()
    {
        const int water = 15500;
        var images = new byte[CityMap.GridCells * 4];
        void Set(int cell, int number) => BitConverter.TryWriteBytes(images.AsSpan(cell * 4), number);
        int Get(int cell) => BitConverter.ToInt32(images, cell * 4);
        for (int cell = 10; cell < 50; cell++) Set(cell, water + 539); // most of it, from an old editor
        Set(1, 16395);       // the pavement of a pyramid
        Set(2, 16020 + 539); // the first piece of a complex
        Set(3, 23928 + 539); // rocks of the expansion
        CityMap.Renumber(images);
        Assert.Equal((0, 24024, 15792, 23776, water), (Get(0), Get(1), Get(2), Get(3), Get(10)));
    }

    [Fact]
    public void TheLastMissionsHaveOldNumbersOnlyForTheExpansion()
    {
        const int bank = 16395; // the same number means something else in the older files
        var images = new byte[CityMap.GridCells * 4];
        void Set(int cell, int number) => BitConverter.TryWriteBytes(images.AsSpan(cell * 4), number);
        Set(1, bank);
        Set(2, 23928); // the first image of the cliffs
        Set(3, 14576);
        CityMap.Renumber(images, isOnlyExpansion: true);
        Assert.Equal((bank, new GameImage("Expansion", 740).ToNumber(), 14576), (BitConverter.ToInt32(images, 4), BitConverter.ToInt32(images, 8), BitConverter.ToInt32(images, 12)));
    }

    [Fact]
    public void MonumentsAndComplexesHaveTheirOwnFiles()
    {
        Assert.Equal(["mudbrick_pyramid", "bent_pyramid", "stepped_pyramid", "Pyramid", "mastaba", "Pyramid"],
            new[] { new[] { 22, 22, 3 }, [2], [9, 18], [15], [19], [] }.Select(GameImage.MonumentsOf));
        Assert.Equal(15792, new GameImage("Temple_bast", 200).ToNumber());
        Assert.Equal(24024, new GameImage("mudbrick_pyramid", 288).ToNumber());
    }

    [Fact]
    public void TheMausoleumsTakeThePlaceOfTheSphinxes()
    {
        var map = Map((0, 0, 14470, 0x40, 0), (0, 1, 14470, 0x40, 0), (0, 2, 14470, 0x40, 0), (0, 3, 14470, 0x40, 0),
            (1, 0, 15769, 0x40, 8), (2, 0, 15775, 0x40, 8), (3, 0, 15778, 0x40, 8));
        Assert.Equal((new("sphinx1a", 201), new("sphinx1d", 201), new GameImage("sphinx_extra", 202)), (map.ImageAt(1, 0), map.ImageAt(2, 0), map.ImageAt(3, 0)));

        map.Site = GameImage.SiteOf([34, 27]);
        Assert.Equal((new("maus2_1a", 201), new("maus2_1d", 201), new GameImage("mausoleum2_extra", 202)), (map.ImageAt(1, 0), map.ImageAt(2, 0), map.ImageAt(3, 0)));
        map.ShowSite(3, Mausoleum.Numbered(27)!.FileAt(3, 2)); // each piece goes on by itself
        Assert.Equal((new("maus2_1a", 201), new GameImage("maus2_3d", 201)), (map.ImageAt(1, 0), map.ImageAt(2, 0)));
        Assert.Equal(["obelisk_extra", "sun_temple_extra"], new[] { 22, 24 }.Select(monument => GameImage.SiteOf([monument])[4]));
    }
}
