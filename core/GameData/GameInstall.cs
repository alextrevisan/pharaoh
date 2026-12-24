using System;
using System.IO;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// Install folder of the original Pharaoh. Ignores case, since the game was made for Windows.
    /// </summary>
    public static class GameInstall
    {
        // Without these files no screen opens. Texts (.txt) are not included: their users tolerate their absence.
        private static readonly string[] RequiredFiles =
        [
            "Data/Pharaoh_General.sg3", "Data/Pharaoh_General.555",
            "Data/Pharaoh_Unloaded.sg3", "Data/Pharaoh_Unloaded.555",
            "Data/Pharaoh_Fonts.sg3", "Data/Pharaoh_Fonts.555",
        ];

        /// <summary>
        /// Install folder for the chosen one: itself or, if Data was chosen, the one above.
        /// Null if it is not a complete install.
        /// </summary>
        public static string? FindRoot(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory)) return null;

            string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
            if (MissingFiles(root).Length == 0) return root;

            string? parent = Path.GetDirectoryName(root);
            return parent != null && MissingFiles(parent).Length == 0 ? parent : null;
        }

        public static string[] MissingFiles(string root) =>
            RequiredFiles.Where(f => Resolve(root, f) == null).ToArray();

        /// <summary>Real path of an install file or folder, or null if it does not exist.</summary>
        public static string? Resolve(string root, string relativePath)
        {
            string current = root;
            foreach (string segment in relativePath.Split('/'))
            {
                if (segment is "" or "." or ".." || !Directory.Exists(current)) return null;

                string exact = Path.Combine(current, segment);
                string? next = Path.Exists(exact)
                    ? exact
                    : Directory.EnumerateFileSystemEntries(current)
                        .FirstOrDefault(p => string.Equals(Path.GetFileName(p), segment, StringComparison.OrdinalIgnoreCase));
                if (next == null) return null;
                current = next;
            }
            return current;
        }
    }
}
