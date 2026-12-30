using static System.Buffers.Binary.BinaryPrimitives;

namespace Pharaoh.Core.State
{
    /// <summary>The numbers in a chunk of a saved game, by the place of their first byte.</summary>
    internal static class ChunkNumbers
    {
        public static int Int(this byte[] data, int at = 0) => ReadInt32LittleEndian(data.AsSpan(at));
        public static void SetInt(this byte[] data, int at, int value) => WriteInt32LittleEndian(data.AsSpan(at), value);

        /// <summary>The next number of a sequence, which goes on.</summary>
        public static int TakeNext(this byte[] sequence)
        {
            int value = sequence.Int();
            sequence.SetInt(0, value + 1);
            return value;
        }

        public static int Short(this byte[] data, int at) => ReadInt16LittleEndian(data.AsSpan(at));
        public static void SetShort(this byte[] data, int at, int value) => WriteInt16LittleEndian(data.AsSpan(at), (short)value);

        public static int UShort(this byte[] data, int at) => ReadUInt16LittleEndian(data.AsSpan(at));
        public static void SetUShort(this byte[] data, int at, int value) => WriteUInt16LittleEndian(data.AsSpan(at), (ushort)value);
    }
}
