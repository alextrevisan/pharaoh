using System.Text;
using Pharaoh.Core.Formats;
using Pharaoh.Core.Formats.Util;
using Xunit;

public class SGFileFolderTests
{
    // Builds a minimal .sg3: header, 200 groups, a null record and the images.
    private static SGFile Build((string name, int count)[] bitmaps, byte[] bitmapIds)
    {
        var data = new byte[680 + 200 * 200 + 64 * (bitmapIds.Length + 1)];
        void Int(int at, int v) => BitConverter.GetBytes(v).CopyTo(data, at);
        Int(4, 0xD5);
        Int(16, bitmapIds.Length);
        Int(20, bitmaps.Length);
        for (int i = 0; i < bitmaps.Length; i++)
        {
            Encoding.ASCII.GetBytes(bitmaps[i].name).CopyTo(data, 680 + i * 200);
            Int(680 + i * 200 + 124, bitmaps[i].count);
        }
        for (int i = 0; i < bitmapIds.Length; i++)
            data[680 + 200 * 200 + 64 * (i + 1) + 56] = bitmapIds[i];
        return new SGFile("t.sg3", new DataBuffer(data));
    }

    [Fact]
    public void GetFolder_IsBitmapNameWithoutExtension()
    {
        var sg = Build([("system.bmp", 1), ("FE_History.BMP", 1)], [0, 1]);
        Assert.Equal("system", sg.GetFolder(0));
        Assert.Equal("FE_History", sg.GetFolder(1));
    }

    [Fact] // SprMain and the like: every image points to group 0, which declares 0 images
    public void GetFolder_IsNull_WhenGroupDeclaresNoImages()
    {
        var sg = Build([("hunter_arrow", 0), ("Fireman", 0)], [0, 0]);
        Assert.Null(sg.GetFolder(1));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void GetFolder_IsNull_OutOfRange(int index) =>
        Assert.Null(Build([("a.bmp", 1)], [0]).GetFolder(index));

    [Fact]
    public void GetFolder_IsNull_WhenBitmapIdIsInvalid() =>
        Assert.Null(Build([("a.bmp", 1)], [9]).GetFolder(0));
}
