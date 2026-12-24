using System;
using System.IO;

namespace Pharaoh.Core.Formats.Util
{
    /// <summary>
    /// The PKWARE "implode" format (Data Compression Library), used in the map grids.
    /// The data alternates single bytes and copies of a stretch already decompressed, with fixed Huffman codes.
    /// </summary>
    public static class Implode
    {
        private const int MaxBits   = 13;
        private const int EndLength = 519;

        // How many bits each symbol's code has, in pairs (repetitions - 1) << 4 | bits.
        private static readonly Huffman Literals = new(
        [
            11, 124, 8, 7, 28, 7, 188, 13, 76, 4, 10, 8, 12, 10, 12, 10, 8, 23, 8, 9, 7, 6, 7, 8, 7, 6, 55, 8, 23, 24, 12, 11,
            7, 9, 11, 12, 6, 7, 22, 5, 7, 24, 6, 11, 9, 6, 7, 22, 7, 11, 38, 7, 9, 8, 25, 11, 8, 11, 9, 12, 8, 12, 5, 38, 5,
            38, 5, 11, 7, 5, 6, 21, 6, 10, 53, 8, 7, 24, 10, 27, 44, 253, 253, 253, 252, 252, 252, 13, 12, 45, 12, 45, 12, 61,
            12, 45, 44, 173,
        ]);
        private static readonly Huffman Lengths   = new([2, 35, 36, 53, 38, 23]);
        private static readonly Huffman Distances = new([2, 20, 53, 230, 247, 151, 248]);

        private static readonly int[] LengthBase  = [3, 2, 4, 5, 6, 7, 8, 9, 10, 12, 16, 24, 40, 72, 136, 264];
        private static readonly int[] LengthExtra = [0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8];

        /// <summary>Exactly <paramref name="size"/> bytes, or null if the data is corrupted.</summary>
        public static byte[]? Decompress(byte[] data, int size)
        {
            try
            {
                var bits = new BitReader(data);
                int codedLiterals  = bits.Read(8);
                int dictionaryBits = bits.Read(8);
                if (codedLiterals > 1 || dictionaryBits is < 4 or > 6) return null;

                var output = new byte[size];
                int at = 0;
                while (true)
                {
                    if (bits.Read(1) == 0)
                    {
                        if (at == size) return null;
                        output[at++] = (byte)(codedLiterals == 1 ? Literals.Read(bits) : bits.Read(8));
                        continue;
                    }

                    int symbol = Lengths.Read(bits);
                    int length = LengthBase[symbol] + bits.Read(LengthExtra[symbol]);
                    if (length == EndLength) return at == size ? output : null;

                    int lowBits  = length == 2 ? 2 : dictionaryBits;
                    int distance = (Distances.Read(bits) << lowBits) + bits.Read(lowBits) + 1;
                    if (distance > at || length > size - at) return null;
                    // Byte by byte: the source may include what is being written now.
                    for (int i = 0; i < length; i++, at++) output[at] = output[at - distance];
                }
            }
            catch (InvalidDataException)
            {
                return null;
            }
        }

        private const int WindowBits = 6; // copies reach 4096 bytes back
        private const int MaxCopy    = 518;
        private const int MaxTries   = 32;

        public static byte[] Compress(byte[] data)
        {
            var bits = new BitWriter();
            bits.Write(0, 8);
            bits.Write(WindowBits, 8);

            // For every 3 consecutive bytes, where they last appeared, and before that, and before...
            var last     = new System.Collections.Generic.Dictionary<int, int>();
            var previous = new int[data.Length];
            void Remember(int at)
            {
                if (at + 2 >= data.Length) return;
                int key = data[at] | data[at + 1] << 8 | data[at + 2] << 16;
                previous[at] = last.TryGetValue(key, out int before) ? before : -1;
                last[key] = at;
            }

            for (int at = 0; at < data.Length;)
            {
                int length = 0, distance = 0;
                if (at + 2 < data.Length && last.TryGetValue(data[at] | data[at + 1] << 8 | data[at + 2] << 16, out int from))
                    for (int tries = 0; tries < MaxTries && from >= 0 && at - from <= 64 << WindowBits; tries++, from = previous[from])
                    {
                        int same = 3;
                        while (same < MaxCopy && at + same < data.Length && data[from + same] == data[at + same]) same++;
                        if (same > length) (length, distance) = (same, at - from);
                    }

                if (length == 0)
                {
                    bits.Write(0, 1);
                    bits.Write(data[at], 8);
                    Remember(at++);
                    continue;
                }
                WriteLength(bits, length);
                Distances.Write(bits, (distance - 1) >> WindowBits);
                bits.Write((distance - 1) & ((1 << WindowBits) - 1), WindowBits);
                for (int end = at + length; at < end; at++) Remember(at);
            }
            WriteLength(bits, EndLength);
            return bits.ToArray();
        }

        private static void WriteLength(BitWriter bits, int length)
        {
            int symbol = 0;
            while (length < LengthBase[symbol] || length >= LengthBase[symbol] + (1 << LengthExtra[symbol])) symbol++;
            bits.Write(1, 1);
            Lengths.Write(bits, symbol);
            bits.Write(length - LengthBase[symbol], LengthExtra[symbol]);
        }

        private class BitWriter
        {
            private readonly System.Collections.Generic.List<byte> _data = [];
            private int _buffer;
            private int _count;

            public void Write(int value, int count)
            {
                _buffer |= value << _count;
                for (_count += count; _count >= 8; _count -= 8, _buffer >>= 8) _data.Add((byte)_buffer);
            }

            public byte[] ToArray() => _count == 0 ? _data.ToArray() : [.. _data, (byte)_buffer];
        }

        private class BitReader(byte[] data)
        {
            private int _at;
            private int _buffer;
            private int _count;

            public int Read(int count)
            {
                while (_count < count)
                {
                    if (_at == data.Length) throw new InvalidDataException();
                    _buffer |= data[_at++] << _count;
                    _count += 8;
                }
                int value = _buffer & ((1 << count) - 1);
                _buffer >>= count;
                _count -= count;
                return value;
            }
        }

        /// <summary>Canonical code: within each length, symbols come in order.</summary>
        private class Huffman
        {
            private readonly int[] _counts = new int[MaxBits + 1];
            private readonly int[] _symbols;

            public Huffman(byte[] packedLengths)
            {
                var lengths = new System.Collections.Generic.List<int>();
                foreach (byte pair in packedLengths)
                    for (int i = 0; i <= pair >> 4; i++) lengths.Add(pair & 15);

                _symbols = new int[lengths.Count];
                int next = 0;
                for (int bits = 1; bits <= MaxBits; bits++)
                    for (int symbol = 0; symbol < lengths.Count; symbol++)
                        if (lengths[symbol] == bits)
                        {
                            _symbols[next++] = symbol;
                            _counts[bits]++;
                        }
            }

            public void Write(BitWriter bits, int symbol)
            {
                int place = Array.IndexOf(_symbols, symbol), first = 0, length = 1;
                for (; place >= _counts[length]; length++)
                {
                    place -= _counts[length];
                    first  = (first + _counts[length]) << 1;
                }
                for (int bit = length - 1; bit >= 0; bit--) bits.Write((first + place) >> bit & 1 ^ 1, 1);
            }

            public int Read(BitReader bits)
            {
                int code = 0, first = 0, index = 0;
                for (int length = 1; length <= MaxBits; length++)
                {
                    code |= bits.Read(1) ^ 1; // codes come with their bits reversed
                    int count = _counts[length];
                    if (code - first < count) return _symbols[index + code - first];
                    index += count;
                    first = (first + count) << 1;
                    code <<= 1;
                }
                throw new InvalidDataException();
            }
        }
    }
}
