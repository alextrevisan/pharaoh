using System.Buffers.Binary;
using System.Text;
using Pharaoh.Core.Formats;
using Xunit;

public class ExeCursorsTests
{
    /// <summary>A program with only one pointer, 8x2 with two colours, in the group 130.</summary>
    private static byte[] Program()
    {
        const int start = 512, address = 0x1000;
        var exe = new byte[1024];
        void Short(int at, int value) => BinaryPrimitives.WriteInt16LittleEndian(exe.AsSpan(at), (short)value);
        void Int(int at, uint value)  => BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(at), value);
        void Folder(int at, params (uint Number, uint Offset)[] things)
        {
            Short(start + at + 14, things.Length);
            for (int i = 0; i < things.Length; i++)
            {
                Int(start + at + 16 + i * 8, things[i].Number);
                Int(start + at + 20 + i * 8, things[i].Offset);
            }
        }
        const uint folder = 0x80000000;

        "MZ"u8.CopyTo(exe);
        Int(60, 64);
        Int(64, 0x4550);
        Short(70, 1);
        Encoding.ASCII.GetBytes(".rsrc").CopyTo(exe, 88);
        Int(88 + 12, address);
        Int(88 + 20, start);

        Folder(0, (1, folder | 32), (12, folder | 56));
        Folder(32, (7, folder | 80));
        Folder(56, (130, folder | 104));
        Folder(80, (1033, 128));
        Folder(104, (1033, 144));
        Int(start + 128, address + 200); // the image
        Int(start + 132, 68);
        Int(start + 144, address + 300); // the group
        Int(start + 148, 20);

        int image = start + 200, group = start + 300;
        Short(image, 3);
        Short(image + 2, 1);
        Int(image + 4, 40);
        Int(image + 8, 8);
        Int(image + 12, 4); // twice as high
        Short(image + 18, 1);
        Int(image + 48, 0x00112233);
        exe[image + 52] = 0b0111_1111; // lower line
        exe[image + 56] = 0b1111_1111;
        exe[image + 60] = 0b0000_0001;
        exe[image + 64] = 0b1111_1111; // the upper one is clear
        Short(group + 4, 1);
        Short(group + 18, 7);
        return exe;
    }

    [Fact]
    public void Read_FindsThePointer()
    {
        var (number, cursor) = Assert.Single(ExeCursors.Read(Program()));
        Assert.Equal(130, number);
        Assert.Equal((8, 2, 3, 1), (cursor.Width, cursor.Height, cursor.HotX, cursor.HotY));
        Assert.All(Enumerable.Range(0, 8), x => Assert.Equal(0, cursor.Pixels[x * 4 + 3]));
        Assert.Equal([0, 0, 0, 255], cursor.Pixels[32..36]);
        Assert.Equal([0x11, 0x22, 0x33, 255], cursor.Pixels[36..40]);
        Assert.Equal(0, cursor.Pixels[63]);
    }

    [Fact]
    public void Read_SomethingElse_FindsNothing()
    {
        Assert.Empty(ExeCursors.Read([]));
        Assert.Empty(ExeCursors.Read(new byte[200]));
        Assert.Empty(ExeCursors.Read(Program()[..700]));
    }
}
