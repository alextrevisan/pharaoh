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

        private const int CurrentVersion = 160;
        private const int DifficultyChunk = 174, NormalDifficulty = 2;

        /// <summary>The mission of the maps that are not in the campaign.</summary>
        public const int NoMission = -1;
        private const int MissionBefore = 2, MissionAt = 3;
        private const byte None = 0xff;

        // Chunks of the current version, in order: item size x items, and "c" on the compressed ones.
        private const string CurrentTable =
            "1x1 1x1 1x1 1x1 4x1 4x1 20x300 c4x51984 c1x51984 c2x51984 c4x51984 c1x51984 c2x51984 c1x51984 c1x51984 1x51984 "
            + "c1x51984 c1x51984 c2x51984 c1x51984 c1x51984 c388x2000 c2x1000 c1x500000 c144x50 4x1 4x1 4x1 c18904x2 2x2 32x2 "
            + "4x1 c264x4000 4x1*17 c106x61 4x36 4x36 8x36 4x1*21 1592x1 4x1 c48x1000 4x1*3 1x10 4x20 4x20 4x1*6 c32x101 4x1 "
            + "128x70 4x1 88x100 4x1 c2x500 c2x500 c2x4000 4x1*14 196x200 c144x20 c144x20 4x1*10 2x1 4x1*2 65x1 8x4 4x1*3 4x99 "
            + "1x51984 18628x1 224x50 44x50 4x4 820x10 c32x40 c98x200 c324x50 1x51984 20x1 24x22 c36x1 c4x51984 24x13 4x1*16 "
            + "1x26 1x15 c1x51984 1x1 c1x51984 24x10 24x18 4x1*2 12x1 24x27 24x27 24x15 24x56 24x75";

        private readonly byte[] _start; // chunks 0 to 5 and the table
        private readonly byte[][] _chunks = new byte[TableLength][];

        private SaveFile(byte[] start) => _start = start;

        /// <summary>A file of the current version, with every chunk zeroed.</summary>
        public static SaveFile Create()
        {
            var save    = new SaveFile(new byte[DataAt]);
            var entries = CurrentTable.Split(' ').SelectMany(entry =>
            {
                var parts = entry.Split('*');
                return Enumerable.Repeat(parts[0], parts.Length > 1 ? int.Parse(parts[1]) : 1);
            }).ToArray();
            for (int i = 0; i < entries.Length; i++)
            {
                var size = entries[i].TrimStart('c').Split('x').Select(int.Parse).ToArray();
                save.SetEntry(i, 0, entries[i][0] == 'c' ? 1 : 0);
                save.SetEntry(i, 8, size[0]);
                save.SetEntry(i, 12, size[1]);
                if (i >= FirstChunk) save._chunks[i] = new byte[size[0] * size[1]];
            }
            save.Mission = NoMission;
            BitConverter.TryWriteBytes(save[DifficultyChunk], NormalDifficulty);
            BitConverter.TryWriteBytes(save._start.AsSpan(4), CurrentVersion);
            BitConverter.TryWriteBytes(save._start.AsSpan(8), entries.Length);
            return save;
        }

        /// <summary>
        /// Copies a chunk from another file. Old versions have smaller items: what they lack stays as it is.
        /// </summary>
        public void CopyChunk(SaveFile from, int chunk)
        {
            if (from[chunk].Length > 0) CopyItems(from[chunk], from.ItemSize(chunk), chunk);
        }

        public void CopyItems(byte[] items, int itemSize, int chunk)
        {
            int size = ItemSize(chunk), copied = Math.Min(size, itemSize);
            int count = Math.Min(items.Length / itemSize, this[chunk].Length / size);
            for (int i = 0; i < count; i++) Array.Copy(items, i * itemSize, this[chunk], i * size, copied);
        }

        /// <summary>Campaign mission the game belongs to, or <see cref="NoMission"/>.</summary>
        public int Mission
        {
            get => _start[MissionAt] == None ? NoMission : _start[MissionAt];
            set
            {
                bool any = value >= 0;
                _start[0]             = (byte)(any ? value : 0);
                _start[MissionBefore] = (byte)(value > 0 ? value - 1 : None);
                _start[MissionAt]     = (byte)(any ? value : None);
            }
        }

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

        /// <summary>Another file with the same contents.</summary>
        public SaveFile Copy()
        {
            var copy = new SaveFile([.. _start]);
            for (int i = 0; i < TableLength; i++) copy._chunks[i] = _chunks[i] is { } chunk ? [.. chunk] : null!;
            return copy;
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

        private void SetEntry(int chunk, int field, int value) =>
            BitConverter.TryWriteBytes(_start.AsSpan(TableAt + chunk * EntrySize + field), value);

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
