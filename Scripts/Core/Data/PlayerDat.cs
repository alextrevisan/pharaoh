using System;

namespace pharaoh.Scripts.Core.Data;

/// <summary>
/// Builds the binary .dat file that mirrors the original Pharaoh save format.
/// The file is exactly 19,100 bytes with two sentinel values at fixed offsets:
///   offset 0x1900 (uint32) = 38  — number of Pharaoh campaign missions
///   offset 0x2C84 (uint32) = 35  — unk35 sentinel
/// </summary>
public static class PlayerDat
{
    public const int FileSize = 19_100;

    private const int Offset_Unk38 = 0x1900; // 6400
    private const int Offset_Unk35 = 0x2C84; // 11396

    public static byte[] CreateEmpty()
    {
        var buf = new byte[FileSize]; // zero-initialised by the CLR

        WriteUInt32(buf, Offset_Unk38, 38u);
        WriteUInt32(buf, Offset_Unk35, 35u);

        return buf;
    }

    private static void WriteUInt32(byte[] buf, int offset, uint value)
    {
        buf[offset + 0] = (byte)(value & 0xFF);
        buf[offset + 1] = (byte)((value >> 8) & 0xFF);
        buf[offset + 2] = (byte)((value >> 16) & 0xFF);
        buf[offset + 3] = (byte)((value >> 24) & 0xFF);
    }
}
