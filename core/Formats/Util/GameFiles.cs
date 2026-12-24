using System;
using System.IO;
using System.Linq;

namespace Pharaoh.Core.Formats.Util
{
    /// <summary>
    /// Locates files of the original game. They were made for Windows, so the case of referenced names
    /// does not always match the one on disk (e.g. C3title.BMP -> C3Title.555).
    /// </summary>
    public static class GameFiles
    {
        /// <summary>Real path of the file, ignoring case, or null if it does not exist.</summary>
        public static string? FindIgnoreCase(string directory, string filename)
        {
            string exact = Path.Combine(directory, filename);
            if (File.Exists(exact)) return exact;
            if (!Directory.Exists(directory)) return null;

            return Directory.EnumerateFiles(directory)
                .FirstOrDefault(p => string.Equals(Path.GetFileName(p), filename, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Files with the extension, in alphabetical order, without the macOS "._*" metadata.</summary>
        public static string[] List(string directory, string extension)
        {
            if (!Directory.Exists(directory)) return [];

            return Directory.EnumerateFiles(directory)
                .Where(p => string.Equals(Path.GetExtension(p), extension, StringComparison.OrdinalIgnoreCase)
                            && !Path.GetFileName(p).StartsWith("._"))
                .OrderBy(Path.GetFileNameWithoutExtension, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
    }
}
