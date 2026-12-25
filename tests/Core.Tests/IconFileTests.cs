using Pharaoh.Core.Formats;
using Xunit;

public class IconFileTests
{
    private static readonly byte[] Png = [0x89, (byte)'P', (byte)'N', (byte)'G', 1, 2];

    private static byte[] Icon(params byte[][] pictures)
    {
        var file = new List<byte> { 0, 0, 1, 0, (byte)pictures.Length, 0 };
        int at = 6 + pictures.Length * 16;
        foreach (var picture in pictures)
        {
            file.AddRange(new byte[8]);
            file.AddRange(BitConverter.GetBytes(picture.Length));
            file.AddRange(BitConverter.GetBytes(at));
            at += picture.Length;
        }
        foreach (var picture in pictures) file.AddRange(picture);
        return [.. file];
    }

    [Fact]
    public void FindsTheLargePictureAmongTheOthers() => Assert.Equal(Png, IconFile.PngOf(Icon([40, 0, 0, 0], Png)));

    [Fact]
    public void LeavesOutWhatIsNotAnIconWithALargePicture()
    {
        Assert.Null(IconFile.PngOf(Icon([40, 0, 0, 0])));
        Assert.Null(IconFile.PngOf(Icon(Png)[..^1])); // cut short
        Assert.Null(IconFile.PngOf([]));
        Assert.Null(IconFile.PngOf(new byte[64]));
    }
}
