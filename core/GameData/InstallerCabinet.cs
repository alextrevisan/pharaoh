using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Pharaoh.Core.GameData
{
    /// <summary>Reads the files that the installer of the original keeps in data1.cab, listed in data1.hdr. The format is that of InstallShield 5.</summary>
    public sealed class InstallerCabinet
    {
        private const int Signature = 0x28635349, Version = 5;
        private const int Split = 1, Hidden = 2, Compressed = 4, Invalid = 8;

        private readonly byte[] _list, _data;
        private readonly int _descriptor, _table, _folders, _count;

        private InstallerCabinet(byte[] list, byte[] data)
        {
            (_list, _data) = (list, data);
            _descriptor = Int(12);
            _table      = _descriptor + Int(_descriptor + 12);
            _folders    = Int(_descriptor + 28);
            _count      = Int(_descriptor + 40);
        }

        /// <summary>The cabinet, or null if these are not its files.</summary>
        public static InstallerCabinet? Open(byte[] list, byte[] data)
        {
            foreach (var file in new[] { list, data })
                if (file.Length < 512 || BitConverter.ToInt32(file) != Signature || (BitConverter.ToInt32(file, 4) >> 12 & 15) != Version) return null;
            return new InstallerCabinet(list, data);
        }

        /// <summary>The contents of the first file with this name, or null if there is none that can be read.</summary>
        public byte[]? Find(string name)
        {
            for (int i = 0; i < _count; i++)
            {
                int file = _table + Int(_table + (_folders + i) * 4);
                if (!NameAt(_table + Int(file)).Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
                int flags = BitConverter.ToUInt16(_list, file + 8);
                if ((flags & (Split | Hidden | Invalid)) != 0) continue; // never in this game
                int size = Int(file + 10), start = Int(file + 38);
                return (flags & Compressed) == 0 ? _data.AsSpan(start, size).ToArray() : Expand(start, Int(file + 14), size);
            }
            return null;
        }

        /// <summary>Each piece has its length before it, and is compressed by itself.</summary>
        private byte[] Expand(int start, int length, int size)
        {
            using var whole = new MemoryStream(size);
            for (int at = start; at < start + length;)
            {
                int piece = BitConverter.ToUInt16(_data, at);
                using var expanded = new DeflateStream(new MemoryStream(_data, at + 2, piece), CompressionMode.Decompress);
                expanded.CopyTo(whole);
                at += 2 + piece;
            }
            if (whole.Length != size) throw new InvalidDataException("The cabinet is damaged");
            return whole.ToArray();
        }

        private int Int(int at) => BitConverter.ToInt32(_list, at);

        private string NameAt(int at) => Encoding.Latin1.GetString(_list, at, Array.IndexOf(_list, (byte)0, at) - at);
    }
}
