using System;
using System.IO;
using System.Linq;
using Pharaoh.Core.Formats.Util;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// A saved game of the original: numbered chunks, in sequence, described by a table. The campaign missions
    /// have the same format. Nothing is interpreted here, so what is not known goes back to the file as it
    /// came.
    /// </summary>
    public class SaveFile
    {
        private const int TableChunk  = 6;
        private const int TableAt     = 12; // chunks 0 to 5
        private const int TableLength = 300;
        private const int EntrySize   = 20;
        private const int FirstChunk  = TableChunk + 1;
        private const int DataAt      = TableAt + TableLength * EntrySize;

        private readonly byte[] _start; // chunks 0 to 5 and the table
        private readonly byte[][] _chunks = new byte[TableLength][];

        private SaveFile(byte[] start) => _start = start;

        /// <summary>Campaign mission the game belongs to.</summary>
        public int Mission { get => _start[0]; set => _start[0] = (byte)value; }

        public int Version => BitConverter.ToInt32(_start, 4);

        /// <summary>How many chunks there are; the content starts at 7.</summary>
        public int Count => BitConverter.ToInt32(_start, 8);

        /// <summary>Contents of a chunk, to read and change in place. Empty if the file does not have it.</summary>
        public byte[] this[int chunk] => _chunks[chunk] ?? [];

        /// <summary>Size of each item of a chunk, such as building or people records.</summary>
        public int ItemSize(int chunk) => Entry(chunk, 8);

        /// <summary>Null if the data is not a saved game, or is truncated or corrupted.</summary>
        public static SaveFile? Read(Stream stream, long at = 0)
        {
            if (ReadBytes(stream, at, DataAt) is not { } start) return null;
            var save = new SaveFile(start);
            if (save.Count is <= FirstChunk or > TableLength) return null;

            at += DataAt;
            for (int i = FirstChunk; i < save.Count; i++)
            {
                long size = (long)save.Entry(i, 8) * save.Entry(i, 12);
                if (size is < 0 or > int.MaxValue) return null;

                long stored = size;
                if (save.IsCompressed(i))
                {
                    if (ReadBytes(stream, at, 4) is not { } length) return null;
                    at += 4;
                    stored = BitConverter.ToUInt32(length);
                }
                if (ReadBytes(stream, at, stored) is not { } data) return null;
                if ((save.IsCompressed(i) ? Implode.Decompress(data, (int)size) : data) is not { } content) return null;
                save._chunks[i] = content;
                at += stored;
            }
            return save;
        }

        public void Write(Stream stream)
        {
            stream.Write(_start);
            for (int i = FirstChunk; i < Count; i++)
            {
                var data = _chunks[i];
                if (IsCompressed(i))
                {
                    data = Implode.Compress(data);
                    stream.Write(BitConverter.GetBytes(data.Length));
                }
                stream.Write(data);
            }
        }

        private bool IsCompressed(int chunk) => Entry(chunk, 0) != 0;

        private int Entry(int chunk, int field) => BitConverter.ToInt32(_start, TableAt + chunk * EntrySize + field);

        private static byte[]? ReadBytes(Stream stream, long at, long size)
        {
            if (at < 0 || size > stream.Length - at) return null;
            var data = new byte[size];
            stream.Position = at;
            stream.ReadExactly(data);
            return data;
        }
    }
}
