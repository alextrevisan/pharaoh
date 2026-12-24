using Pharaoh.Core.GameData;
using Xunit;

public class SaveFileTests
{
    // Chunks 7 (4 items of 2 bytes, compressed) and 8 (3 bytes, raw).
    private static byte[] Sample(int count = 9)
    {
        var file = new MemoryStream();
        file.Write([5, 0, 4, 5]);
        file.Write(BitConverter.GetBytes(160));
        file.Write(BitConverter.GetBytes(count));
        var table = new byte[300 * 20];
        void Entry(int chunk, int compressed, int size, int items)
        {
            BitConverter.TryWriteBytes(table.AsSpan(chunk * 20), compressed);
            BitConverter.TryWriteBytes(table.AsSpan(chunk * 20 + 8), size);
            BitConverter.TryWriteBytes(table.AsSpan(chunk * 20 + 12), items);
        }
        Entry(7, 1, 2, 4);
        Entry(8, 0, 1, 3);
        file.Write(table);
        var packed = Pharaoh.Core.Formats.Util.Implode.Compress([1, 2, 3, 4, 5, 6, 7, 8]);
        file.Write(BitConverter.GetBytes(packed.Length));
        file.Write(packed);
        file.Write([9, 8, 7]);
        return file.ToArray();
    }

    [Fact]
    public void ReadsChangesAndWritesChunks()
    {
        var save = SaveFile.Read(new MemoryStream(Sample()))!;
        Assert.Equal((5, 160, 9, 2), (save.Mission, save.Version, save.Count, save.ItemSize(7)));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], save[7]);
        Assert.Equal([9, 8, 7], save[8]);
        Assert.Empty(save[9]);

        save[7][0]   = 77;
        save.Mission = SaveFile.NoMission;
        Assert.Equal(SaveFile.NoMission, save.Mission);
        save.Mission = 6;
        var written = new MemoryStream();
        save.Write(written);
        var again = SaveFile.Read(written)!;
        Assert.Equal((6, 77, 7), (again.Mission, again[7][0], again[8][2]));
        Assert.Equal([6, 0, 5, 6], written.ToArray()[..4]); // where the original looks for it
    }

    [Fact]
    public void UnchangedFileComesBackIdentical()
    {
        var written = new MemoryStream();
        SaveFile.Read(new MemoryStream(Sample()))!.Write(written);
        Assert.Equal(Sample(), written.ToArray());
    }

    [Fact]
    public void ReadsFromTheMiddleOfAnotherFile() =>
        Assert.Equal(5, SaveFile.Read(new MemoryStream([1, 2, 3, .. Sample()]), 3)!.Mission);

    [Fact]
    public void BrokenFilesAreNull()
    {
        var good = Sample();
        Assert.Null(SaveFile.Read(new MemoryStream()));
        Assert.Null(SaveFile.Read(new MemoryStream(good[..^1])));
        Assert.Null(SaveFile.Read(new MemoryStream(Sample(count: 0))));
        Assert.Null(SaveFile.Read(new MemoryStream(Sample(count: 9999))));
        good[6012 + 4] = 9; // start of the compressed chunk
        Assert.Null(SaveFile.Read(new MemoryStream(good)));
    }
}
