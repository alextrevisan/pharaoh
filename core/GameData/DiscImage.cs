using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Pharaoh.Core.GameData
{
    /// <summary>Reads the files of the image of a CD: the ISO 9660 format, alone or inside the raw sectors of other kinds of images.</summary>
    public sealed class DiscImage : IDisposable
    {
        private const int Block = 2048, FirstDescriptor = 16, Gap = 150, MostFolders = 4096, Piece = Block * 512;
        // The size of each sector, where its data starts, and how many sectors come before the first one.
        private static readonly (int Size, int Start, int Before)[] Layouts =
            [(Block, 0, 0), (Block, 0, Gap), (2352, 16, 0), (2352, 24, 0), (2336, 8, 0), (2352, 16, Gap), (2352, 24, Gap), (2336, 8, Gap)];

        private readonly Stream _image;
        private readonly (int Size, int Start, int Before) _layout;
        private readonly List<(string Path, int Block, int Length)> _files = [];

        private DiscImage(Stream image, (int, int, int) layout) => (_image, _layout) = (image, layout);

        /// <summary>The image, or null if the file is something else.</summary>
        public static DiscImage? Open(string path)
        {
            var file = File.OpenRead(path);
            foreach (var layout in Layouts)
            {
                var disc = new DiscImage(file, layout);
                if (disc.Read(FirstDescriptor, Block) is not { } volume || Encoding.ASCII.GetString(volume, 1, 5) != "CD001") continue;
                disc.List(volume.AsSpan(156));
                return disc;
            }
            file.Dispose();
            return null;
        }

        /// <summary>The first file with this name, in any folder, or null.</summary>
        public byte[]? Find(string name) =>
            _files.Where(file => file.Path[(file.Path.LastIndexOf('/') + 1)..].Equals(name, StringComparison.OrdinalIgnoreCase)).Select(file => Read(file.Block, file.Length)).FirstOrDefault();

        /// <summary>Whether there is a file with this path from the root, with "/" between the folders.</summary>
        public bool Has(string path) => At(path) >= 0;

        /// <summary>Copies a file that may be large.</summary>
        /// <returns>Whether all of it is there.</returns>
        public bool CopyTo(string path, Stream to)
        {
            if (At(path) is not (>= 0 and var index)) return false;
            var (_, block, length) = _files[index];
            for (int done = 0; done < length; done += Piece)
            {
                if (Read(block + done / Block, Math.Min(Piece, length - done)) is not { } data) return false;
                to.Write(data);
            }
            return true;
        }

        private int At(string path) => _files.FindIndex(file => file.Path.Equals(path, StringComparison.OrdinalIgnoreCase));

        private void List(ReadOnlySpan<byte> root)
        {
            var folders = new Queue<(string Path, int Block, int Length)>();
            var seen    = new HashSet<int>();
            folders.Enqueue((string.Empty, BitConverter.ToInt32(root[2..]), BitConverter.ToInt32(root[10..])));
            while (folders.TryDequeue(out var folder) && seen.Count < MostFolders)
            {
                if (!seen.Add(folder.Block) || Read(folder.Block, folder.Length) is not { } records) continue;
                for (int at = 0; at + 33 < records.Length;)
                {
                    int length = records[at];
                    if (length == 0) // the rest of the block is empty
                    {
                        at = (at / Block + 1) * Block;
                        continue;
                    }
                    if (at + length > records.Length || length < 34) break;
                    int  block    = BitConverter.ToInt32(records, at + 2), size = BitConverter.ToInt32(records, at + 10), letters = Math.Min((int)records[at + 32], length - 33);
                    bool isFolder = (records[at + 25] & 2) != 0;
                    string name   = Encoding.Latin1.GetString(records, at + 33, letters).Split(';')[0];
                    if (!isFolder) _files.Add((folder.Path + name, block, size));
                    else if (letters > 1 || records[at + 33] > 1) folders.Enqueue(($"{folder.Path}{name}/", block, size)); // not itself nor the one above
                    at += length;
                }
            }
        }

        private byte[]? Read(int block, int length)
        {
            if (block < 0 || length < 0 || ((long)block + _layout.Before + (length + Block - 1L) / Block) * _layout.Size > _image.Length) return null;
            var data = new byte[length];
            for (int done = 0; done < length; done += Block)
            {
                _image.Position = ((long)block + _layout.Before + done / Block) * _layout.Size + _layout.Start;
                _image.ReadExactly(data, done, Math.Min(Block, length - done));
            }
            return data;
        }

        public void Dispose() => _image.Dispose();
    }
}
