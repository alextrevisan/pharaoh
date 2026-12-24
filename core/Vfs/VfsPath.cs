using System;
using System.Globalization;

namespace Pharaoh.Core.Vfs
{
    /// <summary>
    /// Address of an image inside an .sg3: vfs://File.sg3/group/index.png
    /// The group is optional, since some files (e.g. SprMain) do not say which group an image belongs to.
    /// The index is that of the image in the whole .sg3, not within the group.
    /// </summary>
    public record VfsPath(string Archive, string? Folder, int Index)
    {
        public const string Scheme = "vfs://";

        public static VfsPath? Parse(string path)
        {
            if (!path.StartsWith(Scheme, StringComparison.Ordinal)) return null;

            var parts = path[Scheme.Length..].Split('/');
            if (parts.Length is < 2 or > 3) return null;
            if (Array.Exists(parts, p => p.Length == 0 || p == "." || p == "..")) return null;

            var number = TrimSuffix(parts[^1], ".png");
            if (!int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int index)) return null;

            return new VfsPath(TrimSuffix(parts[0], ".sg3"), parts.Length == 3 ? parts[1] : null, index);
        }

        public override string ToString() =>
            Folder == null ? $"{Scheme}{Archive}.sg3/{Index}.png" : $"{Scheme}{Archive}.sg3/{Folder}/{Index}.png";

        private static string TrimSuffix(string text, string suffix) =>
            text.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? text[..^suffix.Length] : text;
    }
}
