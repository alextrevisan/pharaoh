using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Pharaoh.Core.Vfs
{
    /// <summary>
    /// Image composed of pieces from an .sg3: vfs://File.sg3/714,715,716;721,0,717;720,719,718.png
    /// A semicolon separates rows, a comma separates pieces, 0 is an empty space and 501-512 is a sequence.
    /// With 526+ before them, that piece fills what is behind all the others.
    /// </summary>
    public record VfsAtlas(string Archive, int[][] Rows, int Ground = 0)
    {
        private const int MaxTiles = 1024;

        /// <summary>Null if it is not an atlas; a single piece is a <see cref="VfsPath"/>.</summary>
        public static VfsAtlas? Parse(string path)
        {
            const string archiveSuffix = ".sg3/";
            const string imageSuffix = ".png";

            if (!path.StartsWith(VfsPath.Scheme, StringComparison.Ordinal)
                || !path.EndsWith(imageSuffix, StringComparison.OrdinalIgnoreCase)) return null;

            string address = path[VfsPath.Scheme.Length..^imageSuffix.Length];
            int split = address.IndexOf(archiveSuffix, StringComparison.OrdinalIgnoreCase);
            if (split <= 0) return null;

            string archive = address[..split];
            string tiles = address[(split + archiveSuffix.Length)..];
            if (archive.Contains('/') || tiles.IndexOfAny([',', ';', '-']) < 0) return null;

            int ground = 0;
            if (tiles.IndexOf('+') is >= 0 and var plus)
            {
                if (!TryIndex(tiles[..plus], out ground)) return null;
                tiles = tiles[(plus + 1)..];
            }

            var rows = new List<int[]>();
            foreach (string text in tiles.Split(';'))
            {
                if (ParseRow(text) is not { } row) return null;
                rows.Add(row);
            }

            // Rows of different lengths are a typo.
            return rows.All(r => r.Length == rows[0].Length) ? new VfsAtlas(archive, rows.ToArray(), ground) : null;
        }

        private static int[]? ParseRow(string text)
        {
            var row = new List<int>();
            foreach (string part in text.Split(','))
            {
                string[] ends = part.Split('-');
                if (ends.Length > 2 || !TryIndex(ends[0], out int first) || !TryIndex(ends[^1], out int last)
                    || last < first || last - first >= MaxTiles) return null;
                row.AddRange(Enumerable.Range(first, last - first + 1));
            }
            return row.ToArray();
        }

        private static bool TryIndex(string text, out int index) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out index);
    }
}
