using System;
using System.Buffers.Binary;

namespace Pharaoh.Core.Formats
{
    /// <summary>A Windows icon file (.ico), that has the same picture in several sizes.</summary>
    public static class IconFile
    {
        private const int HeaderSize = 6, EntrySize = 16;
        private static ReadOnlySpan<byte> PngSignature => [0x89, (byte)'P', (byte)'N', (byte)'G'];

        /// <summary>The large picture, that is a whole PNG file, or null if there is none.</summary>
        public static byte[]? PngOf(byte[] file)
        {
            if (file.Length < HeaderSize || BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(2)) != 1) return null;
            int count = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(4));
            for (int i = 0; i < count && HeaderSize + (i + 1) * EntrySize <= file.Length; i++)
            {
                var entry = file.AsSpan(HeaderSize + i * EntrySize, EntrySize);
                long size = BinaryPrimitives.ReadUInt32LittleEndian(entry[8..]), at = BinaryPrimitives.ReadUInt32LittleEndian(entry[12..]);
                if (at + size <= file.Length && file.AsSpan((int)at, (int)size).StartsWith(PngSignature)) return file.AsSpan((int)at, (int)size).ToArray();
            }
            return null;
        }
    }
}
